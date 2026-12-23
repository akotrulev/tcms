# Work: descriptions, comments and files

Write what an issue is about and talk about it, with screenshots, recordings and other files where you put them.

This guide covers an issue's description, its comments and its files. Boards, statuses and Blocked are in [Boards](boards.md); the backlog and time are not covered.

## In short

- You paste, drop or pick a file of up to 100 MB into a description or a comment, and it shows where you put it.
- Descriptions and comments are written in Markdown; you can edit and delete your own comments.
- You can remove a file you attached; a Manager can remove any file and delete any comment.
- An upload that no saved text or attach step takes is deleted after 24 hours.
- Uploads are refused when they would leave less than 5% of the server's disk free.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Write descriptions and comments, attach files, edit and delete their own comments, remove their own files. Their AI assistant can do the same for them. |
| Managers | Everything a Member does, plus remove anybody's file and delete anybody's comment. A Company Admin does the same on every project. |
| Build pipelines | Attach files and write comments with a CI credential. They never remove a file or delete a comment. |

## How it fits together

A file goes up to the server when you paste, drop or pick it. It belongs to an issue once the description or comment that shows it is saved. Cutting a file's line from the text does not delete the file: it stays listed under **Files**.

- **File** — anything you attach: a screenshot, a screen recording, a document or another kind.
- **Unsaved upload** — a file that has gone up but that no saved text or attach step has taken.
- **Upload link** — a one-time address that an assistant on the hosted connection sends one file to.
- **Edited** — the mark on a comment its author changed after posting.

```mermaid
flowchart LR
  members["Members"] -->|"Paste, drop or pick a file"| sent["File uploaded"]
  sent -->|"Save the text"| held["File on the issue"]
  sent -->|"Nothing saves it for 24 hours"| swept["Unsaved upload deleted"]
  pipelines["Build pipelines"] -->|"Attach a file"| held
  members -->|"Remove your own file"| removed["File removed"]
  managers["Managers"] -->|"Remove any file"| removed
```

## For Members

Managers can do these too.

### Put a file into a description

Use it to show a screenshot or a recording where the text talks about it.

**Where:** **Work** › the issue › **Edit**

1. Open the issue and choose **Edit** on its **Description**. On an epic the panel is called **Goal**.
2. Paste a file into the text, drop it where you want it, or choose **Attach a file**.
3. Wait for each upload to finish. You can cancel one that is still running.
4. Write the rest in Markdown, leaving an empty line between paragraphs.
5. Choose **Save**.

**What happens next**

- Everyone on the project sees pictures and players where you placed them, and other files as cards with name and size.
- A pasted screenshot is named after the date and time you pasted it. Older text is read as Markdown too.
- **Save** is unavailable while an upload is running or has not gone through.
- If you choose **Cancel**, the text stays as it was and what you uploaded is deleted after 24 hours.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The file is larger than the limit | A message such as “recording.mp4 is 120 MB. Files can be up to 100 MB.” | Choose **Remove** beside it and attach a smaller file |
| The file is empty | “shot.png is empty. Pick a file with something in it.” | Choose a file that has content |
| The server's disk is nearly full | “The server's disk is nearly full — ask your administrator.” | Ask the Instance Admin to free space, then choose **Retry** |

### Start an issue with a file

You can paste a screenshot while you write a new issue.

**Where:** **Create** › **Issue**

1. In the full form, fill in the summary and the other fields you need.
2. Paste, drop or pick the file into **Description**.
3. Choose **Create**.

**What happens next**

- The issue is created with the file in its description.
- If you leave the form without creating the issue, the file is deleted after 24 hours.

> [!NOTE]
> **Quick add** takes a summary only. Add files afterwards on the issue itself.

### Comment on an issue

A comment takes text and files the same way a description does.

**Where:** **Work** › the issue › **Comments**

1. Write in the comment box, and paste, drop or pick files into it.
2. Choose **Comment**.

**What happens next**

- The comment appears with its files, and you start watching the issue.

### Change your own comment

Only the person who wrote a comment can change it.

**Where:** **Work** › the issue › **Comments**

1. Choose **Edit** on your comment.
2. Change the text, and add files or cut their lines.
3. Choose **Save**.

**What happens next**

- The comment shows “edited” with the time. No earlier version is kept, and nobody is sent a notice.
- A file whose line you cut stays listed under the comment's **Files**.
- A file line copied from another comment or the description reads “File removed” here.
- If you save without changing anything, the comment is not marked.

### Delete your own comment

**Where:** **Work** › the issue › **Comments**

1. Choose **Delete** on your comment.
2. Choose **Delete comment** to confirm.

**What happens next**

- The comment and its files are deleted, and the project's audit trail records it.

> [!WARNING]
> A deleted comment and its files cannot be brought back.

### Open, play or download a file

Anyone who can see the project can open its files.

**Where:** **Work** › the issue

1. To see a PNG, JPEG, GIF or WEBP picture full size, choose the picture.
2. To watch an MP4 or WEBM recording, choose **Play**. It downloads first, then plays, and you can skip forward.
3. To save any file, choose its name.

**What happens next**

- Other files, MOV recordings included, show as a card you download from.
- HTML, SVG and XML files are downloaded and never shown in the page, so that a file cannot run anything there.
- A recording your browser cannot play shows as a card.

### Remove a file you attached

**Where:** **Work** › the issue

1. Choose **Remove** beside the file, in the text or under **Files**.
2. Choose **Remove file** to confirm.

**What happens next**

- The file is deleted for everyone.
- Text that showed it reads “File removed”, and the project's audit trail names the file.

> [!WARNING]
> A removed file cannot be brought back.

### Attach and read files from the command line

**Where:** the product's command-line tool

1. To put files on an issue, run the attach command with the issue's key and each file's path.
2. To post a comment with a file, run the comment command and name the file.
3. To list an issue's files and see their identifiers, run the files command.
4. To download a file or remove it, use its identifier.
5. To change or delete a comment, look up its identifier first.

```text
tcms issue attach ACME-1 shot.png
tcms issue comment ACME-1 --body "Steps to see it" --file rec.mp4
tcms issue files ACME-1
tcms issue file-get ACME-1 FILE_ID --out saved.png
tcms issue file-remove ACME-1 FILE_ID
tcms issue show ACME-1 --json
tcms comment edit ACME-1 COMMENT_ID --body "New text"
tcms comment delete ACME-1 COMMENT_ID
```

**What happens next**

- One attach command takes 1 to 20 files.
- Removing a file or deleting a comment asks you to confirm.

### Have your assistant attach and read files

Your connected assistant acts as you, with no more reach than a Member.

**Where:** your own AI assistant, connected to the product

1. Ask the assistant to attach a file to an issue.
2. On your own computer, it attaches the file you name by its path.
3. Over the hosted connection, it gets an upload link and the command that sends the file.
4. After the file is sent, the assistant attaches it to the issue.
5. Ask it to look at a file, to remove one, or to edit or delete a comment.

**What happens next**

- It sees PNG, JPEG, GIF and WEBP pictures of 5 MB or less.
- For anything else it gets the name, the size and a way to download.
- An upload link takes one file, for 15 minutes.
- A file sent to a link and not attached is deleted after 24 hours.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The link was used or is older than 15 minutes | “An upload link takes one file, for 15 minutes. Ask for a new one.” | Ask the assistant for a new link |
| The file is larger than 100 MB or the disk is nearly full | A refusal, or only a closed connection | Check the size, then ask your administrator about the disk |

> [!NOTE]
> [Identity & Access](identity-access.md) describes how to connect an assistant.

## For Managers

A Company Admin can do these on every project.

### Remove anybody's file

**Where:** **Work** › the issue

1. Choose **Remove** beside the file, then **Remove file**.

**What happens next**

- The same as when a Member removes their own file, see *Remove a file you attached*.

### Delete anybody's comment

**Where:** **Work** › the issue › **Comments**

1. Choose **Delete** on the comment, then **Delete comment**.

**What happens next**

- The comment and its files are deleted, and the project's audit trail records it. You cannot edit somebody else's comment.

## For build pipelines

### Attach a file from a pipeline

A pipeline signs in with a CI credential, for example to attach a log or a recording to an issue.

**Where:** the pipeline's own steps, with the command-line tool

1. Attach the file to the issue by its key, or post a comment that names it.

**What happens next**

- The file is on the issue, and counts as attached by the person who created the credential.
- The pipeline is refused if it removes a file or deletes a comment.

## What happens automatically

### Unsaved uploads are deleted

**When:** at 7 minutes past every hour, for every company.

**What people notice**

- An upload that nothing has saved or attached for 24 hours is deleted from the disk.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Largest file | 100 MB, on issues, comments, test cases, run results and pages | everywhere | by a deployment setting |
| How a size is shown | A megabyte is shown as a million bytes, so the largest accepted file reads “105 MB” | *Open, play or download a file* | no — fixed in the system |
| Empty file | Refused | *Put a file into a description* | no — fixed in the system |
| Longest transfer in the web app | 10 minutes for one upload or download; the server in front of the product may stop it sooner | everywhere | by a deployment setting |
| Disk reserve | An upload that would leave less than 5% of the disk free is refused, and nothing of it is stored | *Put a file into a description* | by a deployment setting |
| Who can attach | Members, Managers, Company Admins, build pipelines and assistants | everywhere | no — fixed in the system |
| Who can open a file | Anyone who can see the project; nobody of another company or without a grant on it | *Open, play or download a file* | no — fixed in the system |
| Who can remove a file | The person who attached it; a Manager or Company Admin, any file; never a build pipeline | *Remove a file you attached* | no — fixed in the system |
| Who can edit a comment | Its author | *Change your own comment* | no — fixed in the system |
| Who can delete a comment | Its author; a Manager or Company Admin, any comment; never a build pipeline | *Delete your own comment* | no — fixed in the system |
| Pipelines and assistants | Count as the person who created the access, including as author of their comments | *Attach a file from a pipeline* | no — fixed in the system |
| Pictures and players | PNG, JPEG, GIF and WEBP show as pictures; MP4 and WEBM play; other files are cards | *Open, play or download a file* | no — fixed in the system |
| Files that only download | HTML, SVG and XML, by type or by name, on issues and comments | *Open, play or download a file* | no — fixed in the system |
| Writing in Markdown | Headings, lists, links, code and tables; typed HTML shows as text | *Put a file into a description* | no — fixed in the system |
| Outside pictures | A picture from another web address shows as a link and is not loaded, so reading an issue tells that site nothing | *Put a file into a description* | no — fixed in the system |
| A file cut from the text | Stays listed under **Files** until removed on purpose | *Change your own comment* | no — fixed in the system |
| Unsaved uploads | Deleted after 24 hours, at the next hourly clean-up | *Unsaved uploads are deleted* | no — fixed in the system |
| Files per command or assistant call | 1 to 20 | *Attach and read files from the command line* | no — fixed in the system |
| Upload link | One file, 15 minutes, for the person who asked | *Have your assistant attach and read files* | no — fixed in the system |
| Pictures an assistant sees | 5 MB or less | *Have your assistant attach and read files* | no — fixed in the system |
| Deleting an issue | Removes its files and its comments' files; no screen or command deletes an issue | everywhere | no — fixed in the system |

## See also

- [Story refinement](story-refinement.md) — proposed criteria and tasks for an epic or story.
- [Disk space used by files](storage.md) — what administrators see, and how an upload is judged against the disk.
- [Identity & Access](identity-access.md) — who is a Member or a Manager, assistants and CI credentials.
- [Boards](boards.md) — the two boards, the six statuses, moving a card into a release, and Blocked.
- [Review & Collaboration](review-collaboration.md) — comments on test cases, suites and plans, which work differently.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | The largest accepted file reads “105 MB” beside the sentence “Files can be up to 100 MB”. Which figure should people see? | A person may think a file that was accepted is over the limit | |
| Q2 | A removed file and a file that belongs to another comment both read “File removed”. Should they read differently? | The second file still exists | |
| Q3 | Should older plain text keep its single line breaks? | Its lines are now joined into paragraphs | |
| Q4 | Should HTML, SVG and XML files on test cases, run results and pages also be sent as downloads only? | The rule covers issue and comment files | |
| Q5 | A file sent to an upload link can be attached to any issue of the project. Is that intended? | The link was asked for one issue | |
| Q6 | A pipeline or assistant can edit comments written by the person who created its access. Is that intended? | The words shown under a person's name can change | |
| Q7 | The comment box says watchers are notified, and no notice is sent for a comment. Should one be? | Writers may expect watchers to be told | |
| Q8 | An upload link keeps working after the access that asked for it is revoked, or its issue is deleted. Is that acceptable? | It works for up to 15 minutes | |
| Q9 | No screen or command deletes an issue. Is that intended? | Its files can otherwise be removed one by one | |
| Q10 | A recording downloads in full before it plays or skips. Is that enough? | A large recording takes time to start | |

## About this document

**Created:** 2026-12-20
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-20
**Screenshots:** pending — the lab runs the main line, which does not yet hold these screens

<!-- guide · id: AREA-007 · owner: product:doc-business-model · source: documenter @ 8de907bc · spec: 2026-12-12-media-on-issues-and-comments · audience: shareable -->
