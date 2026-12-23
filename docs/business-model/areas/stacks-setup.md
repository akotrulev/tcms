# Stacks: set up and retire

Set up the stacks of a project, such as Backend, Frontend and Mobile, and retire the ones you no longer release.

> [!IMPORTANT]
> Only a Manager changes the stacks. Everyone else on the project only picks one from an issue's *Stack* field.

## In short

- A new project starts with one stack, Main, with an open release 1.0.0, and a Manager can rename, archive or delete it.
- A Manager adds a stack with a name of up to 40 characters, and the stack brings its first open release.
- A stack can be renamed, reordered and given its own test procedure for testers' AI assistants.
- A stack is archived when it is no longer released, and deleted only if no issue ever carried it.
- Released versions imported from Jira arrive as Closed releases in an archived stack named Imported.

## Who uses it

| Who | What they do here |
|---|---|
| Managers | Add, rename, reorder, archive, unarchive and delete stacks, set each stack's test procedure and the stack of a code repository. A Company Admin does the same on every project. |

## How it fits together

- **Stack** — one separately released part of a project's product. It has a name, a place in the order and one open release.
- **Archived stack** — a stack that takes no new issues. Its releases and the issues that carry it stay readable.
- **Imported** — the archived stack that holds the releases an import brought in.

```mermaid
flowchart LR
  manager["Manager adds a stack"] -->|"Its open release opens with it"| active["Active stack"]
  active -->|"Archive"| archived["Archived stack"]
  archived -->|"Unarchive"| active
  active -->|"Delete, if no issue ever carried it"| gone["Stack removed"]
```

## For Managers

A Member who opens the page sees “Only a Manager can change the stacks.”

### Add a stack

**Where:** **Settings** › **Stacks** › **Add stack**

1. Choose **Add stack**.
2. Type a *Name* of up to 40 characters.
3. Leave *First version* at 1.0.0 or type another, for example 4.2.0.
4. Choose **Add stack**.

**What happens next**

- The stack is added after the active ones, with an open release of that version.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| *Name* is empty | “Give the stack a name.” | Type a name |
| Another stack has the name, in any capitals, archived ones included | “This project already has a stack called Backend. Names are matched without regard to case, so two that differ only in capitals would be one stack twice.” | Choose another name |

### Rename or reorder stacks

**Where:** **Settings** › **Stacks**

1. To rename, open the stack's actions, choose **Rename**, type the new name and choose **Rename**.
2. To reorder, drag a stack by its handle, or choose its up and down arrows.

**What happens next**

- The stack keeps its releases, issues and repositories under the new name.
- The release list, the timeline and the issue pickers follow the new order.
- The dialog warns that CI results naming the old name stop matching until CI sends the new one.

### Set a stack's test procedure

For a team with its own way of testing a stack.

**Where:** **Settings** › **Stacks** › *Test procedure*

1. Under, for example, *Test procedure for Backend*, write what a tester's assistant is to do.
2. Choose **Save**.
3. To remove your text later, choose **Use the default**.

**What happens next**

- You see “Procedure saved”, or “The default procedure is back”.
- Every [prompt](release-packs.md#give-your-assistant-the-area) copied for that stack from then on carries the procedure.
- With none set, the page shows the default under “Default procedure, in use now”.
- A team that keeps its procedure in a repository can write one line that points to it.

> [!NOTE]
> Only a signed-in person sets a procedure, because other people's assistants follow it. An assistant or a pipeline cannot.

### Archive a stack

Use it to retire a stack whose product is no longer released.

**Where:** **Settings** › **Stacks** › the stack's actions › **Archive**

1. Choose **Archive**.
2. Choose **Archive stack** to confirm.

**What happens next**

- The stack leaves the issue pickers and the release list's main groups, and its empty open release is deleted.
- Its old releases stay under **Archived stacks** on the release list.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The open release holds issues | “The open release of Backend holds 3 issues. Move them to another release or take them out, then archive.” | Move the issues, then archive |
| A release of the stack is Cut | “Release 2.4.0 of Backend is cut and not closed yet. Archive the stack once it is.” | Close that release, then archive |

### Unarchive a stack

**Where:** **Settings** › **Stacks** › **Archived** › **Unarchive**

1. Choose **Unarchive** beside the stack.

**What happens next**

- The stack returns after the active ones, with a new open release whose version follows its last one; see *The next version proposed*.

**Example**

Backend is archived, and its releases 2.4.0 and 2.5.0 are Closed. Unarchiving proposes 2.6.0.

- The last version is 2.5.0, so the proposal is 2.6.0.
- 2.6.0 is free in Backend, so it opens as the open release.

### Delete a stack

**Where:** **Settings** › **Stacks** › the stack's actions › **Delete**

1. Choose **Delete**, shown only for a stack with no issues, then **Delete stack**.

**What happens next**

- The stack and its empty open release are removed.
- A stack an issue has ever carried cannot be deleted.
- The refusal reads: “Backend has carried an issue or has a release past its first open one, so deleting it would lose that history. Archive it instead: nothing is lost and it leaves the pickers.”

### Set a code repository's stack

**Where:** **Settings** › **Code repositories**

1. Find the repository and choose a stack in *Stack*, or “— none —”.

**What happens next**

- The repository shows its stack. The stack on an issue is what counts. The repository's is used only when a merged pull request finishes an issue with no stack, and only while it is active. See [Pull requests](pull-requests.md).

### Manage stacks from the command line

**Where:** the product's command-line tool

1. Add, rename, archive, unarchive or delete a stack by its name.
2. List the stacks, with the archived ones if you ask.

```text
tcms stack list --archived
tcms stack add Backend --first-version 4.2.0
tcms stack rename Backend Platform
tcms stack archive Platform
tcms stack unarchive Platform
tcms stack delete Platform --yes
```

**What happens next**

- The same rules apply as on the screen. Reordering is on the screen only.
- A pipeline or an assistant that manages a stack is refused: “You do not have permission to manage this project's stacks.”

## What happens automatically

### A new project gets a stack

**When:** a project is created, for that project.

**What people notice**

- The project has one stack, Main, with an open release 1.0.0.

### An import files released versions

**When:** a project imports from Jira. An import from Azure DevOps brings no versions, so it makes no release.

**What people notice**

- Each released version becomes a Closed release, with its issues, in an archived stack named Imported, made the first time one is needed.
- An unreleased version makes no release. Its issues arrive with no stack, and the import's report lists the version names.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who manages stacks | A Manager or Company Admin | everywhere | no — fixed in the system |
| Stack name | 1 to 40 characters, unique in the project without regard to capitals, archived stacks included | *Add a stack* | no — fixed in the system |
| First version | 1.0.0 unless another is typed | *Add a stack* | on the **Stacks** screen |
| Default stack | Main, with an open release 1.0.0, in every project | *A new project gets a stack* | yes — rename, archive or delete it |
| Archiving | Refused while the open release holds an issue or a release is Cut | *Archive a stack* | no — fixed in the system |
| Deleting | Refused once any issue, deleted ones included, has carried the stack | *Delete a stack* | no — fixed in the system |
| Order | Set by dragging or arrows; a stack that returns from the archive goes last | *Rename or reorder stacks* | on the **Stacks** screen |
| Test procedure | Up to 10,000 characters; the default while none is set; archived stacks are not listed | *Set a stack's test procedure* | on **Settings** › **Stacks** |
| Imported releases | Closed, in the archived stack Imported | *An import files released versions* | no — fixed in the system |

## How it is calculated

### The next version proposed

```text
Next version = MAJOR.(MINOR + 1).0… with the same prefix and number of parts; any pre-release or build suffix is dropped
A single number N = N + 1
Anything else = the previous version followed by -next
```

Where: while the result is already taken in the stack, it is advanced again. The proposal is met when a stack is unarchived.

| Last version | Proposed |
|---|---|
| 2.4.0 | 2.5.0 |
| v3.0 | v3.1 |
| 2.4.1-rc.1 | 2.5.0 |
| 7 | 8 |
| nightly | nightly-next |

## See also

- [Releases: planning work into each stack's open release](releases.md) — tagging issues and editing the open release.
- [Releases: what to check in each area](release-packs.md) — the prompt that carries the procedure.
- [Cut a release](release-testing.md) — cutting, and the *Large areas* limit on the Stacks screen.
- [Releases: put a release into production and close it](release-shipping.md) — closing a cut release.
- [Company & Project Administration](company-project-administration.md) — project settings and creation.
- [Identity & Access](identity-access.md) — who is a Manager, and CI credentials.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A renamed stack no longer matches CI results that carry its old name. Should the old name keep working for a while? | Those results count for no release until CI is changed |  |
| Q2 | ~~A repository's stack is a hint nothing reads yet.~~ A repository's stack now sets the stack of an issue with none when a merged pull request finishes it, and does nothing else. Should it also set the stack of new issues? | Managers may expect it to do more |  |
| Q3 | Stacks cannot be reordered from the command line or by an assistant. Is that intended? | A Manager scripting a set-up cannot set the order |  |

## About this document

**Created:** 2026-12-20
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — the lab runs the main line, which does not yet hold these screens

<!-- guide · id: AREA-010 · owner: product:doc-business-model · source: documenter @ 643e40f7 · spec: 2026-12-20-stacks-and-open-releases-design, 2026-12-20-area-packs-design · audience: shareable -->
