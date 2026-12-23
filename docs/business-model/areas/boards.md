# Boards: follow the work from To do to In release

See all the building work on one board, move cards as work moves, mark what is stuck, and refine rough stories on a second board.

> [!IMPORTANT]
> A card's column is the issue's status, so moving a card into **In release** puts the issue in its stack's open release, and moving it out takes it out.

## In short

- Each project has two boards: **Board**, with To do, Working, In review and In release, and **Refinement**, with New, Refining and Ready.
- The six statuses are New, Refining, To do, Working, In review and Done; Done is the column called In release.
- In release has a group for each stack's open release, and No release for finished work in none; finished work in none stays 14 days.
- Blocked is a mark with a reason on a card; the card stays in its column until it is unblocked or finished.
- Members move cards by dragging, by keyboard, from the card's menu, from the command line and through an assistant.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Read both boards, create issues from a column, move cards, block and unblock, and refine stories. Their AI assistant can do the same for them. |
| Managers | Everything a Member does, plus shape the boards and the workflow. A Company Admin can do this on every project. |
| Build pipelines | Move and block cards from the command line with a CI credential. They cannot change boards or the workflow. |

## How it fits together

- **Board** — the building board: To do, Working, In review and In release, with Working and In review under one **In progress** heading. It lists no epics.
- **Refinement** — the second board, for epics and stories only: New, Refining and Ready. Ready is the same status as To do, so a story moved to Ready appears in To do on **Board**.
- **Release group** — one group in In release for each active stack, headed with its name and version, such as Backend 1.1.0. An empty group reads “Nothing yet”.
- **No release** — the group for finished work that is in no release.
- **Blocked** — a mark on a card, with a reason, that is not a status and not a column.

```mermaid
flowchart LR
  rough["Epic or story starts in New"] -->|"Refine"| ready["Ready on Refinement"]
  ready -->|"Is To do on Board"| todo["To do"]
  todo --> working["Working"]
  working <--> review["In review"]
  review -->|"Move into In release"| rel["In a stack's open release"]
  rel -->|"Move out"| working
```

## For Members

Managers can do these too.

### Read the board

**Where:** **Work** › **Board**

1. Open **Work** and choose **Board** in the board picker.
2. Read the columns from left to right. **Working** and **In review** sit under **In progress**.
3. Read **In release** by group: each active stack's open release, then **No release**.
4. To see only blocked cards, choose **Blocked** in the filter menu.

**What happens next**

- A card shows its type, key, title, assignee, priority when critical or high, the Blocked mark and reason, epic, labels, sub-task progress, due date, AI eligibility and needs.
- With two or more stacks it also shows the stack, and “→ version” while the issue only targets a release.
- Finished work in no release shows under **No release** for 14 days, counted in whole days from the day it was finished.

### Create an issue from a column

**Where:** **Work** › **Board** or **Refinement** › **+** on a column

1. Choose **+** on a column.
2. In the new issue form, read the line “Starts in To do, the column you pressed + on.”
3. Fill in the form and choose **Create**.

**What happens next**

- An epic or story created without a column starts in New; any other type starts in To do.
- **In release** has no **+**, because nothing is created as finished.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You ask for a finished status | “A new issue cannot be created already finished. Create it in an earlier status and move it on.” | Create it in an earlier column and move it |

### Move a card

**Where:** **Work** › **Board** › a card

1. Drag the card to a column. Or lift it with the keyboard and move it. Or choose **⋮** on the card, then **Move to**, and a column.
2. When the card is dropped on **In release**, drop it on a group to choose the release.

**What happens next**

- The card takes the column's status, and the issue's history records it.
- Moving into **In release** puts the issue in its stack's open release. Moving it out takes it out and leaves it in the column you chose; a target stays.
- Moving into **In release** removes the Blocked mark.
- A column over its work-in-progress limit shows a warning; the move still lands.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The workflow has no such step | “This project's workflow does not allow an issue to go from Working to Done. Someone who can edit the workflow can add that step.” | Ask a Manager to add the step |
| You are the assignee and a second person must close | “Closing an issue you are the assignee of takes a second person while "Require review to close issues" is on for this project. Move it to In Review instead, and ask somebody to close it.” | Move it to **In review** and ask someone else |

### Put work in a release

Use it when a stack's work is merged and ready to ship.

**Where:** **Work** › **Board** › a card

1. Drag the card onto a stack's group in **In release**, or choose **Move to** and an entry such as In release — Backend 1.1.0.
2. If the card has no stack and the project has several active stacks, **Put WEB-7 in a release** opens: choose a stack, or **Done without a release**.
3. Choose **Put in release**.

**What happens next**

- A card with no stack dropped on a group takes that stack.
- A card with another stack goes to its own group and a notice says so: “WEB-7 belongs to Main, so it went to Main 1.0.0.”
- With one active stack, a card with no stack takes it. With no active stack, the card is done without a release.
- A card done without a release shows under **No release**.

> [!NOTE]
> **Add to release** on an issue or a release page moves its card to **In release**, and taking the issue out moves it to **Working**. See [Releases](releases.md).

### Block a card and unblock it

Use it when work cannot go on and the reason should be seen by everyone.

**Where:** **Work** › **Board** › **⋮** on a card, or the issue page

1. Choose **⋮** on the card, then **Block…**.
2. Write why it is blocked, in up to 500 characters.
3. Choose **Block**.
4. To clear it, choose **Unblock** in the same menu, or on the banner of the issue page.

**What happens next**

- The card stays in its column and shows **Blocked** with the reason; the issue page shows a banner with the reason, who blocked it and when.
- Blocking an issue that is already blocked replaces the reason.
- The issue's history records every block and unblock.
- [Home](home.md) lists a blocked issue under **Needs you** for its assignee.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The reason is empty | “Say why this is blocked, so somebody else can clear it.” | Write a reason |
| The reason is longer than 500 characters | “Keep the reason to 500 characters or fewer.” | Shorten it |
| The issue is finished | “This issue is done, and finished work is not blocked. Reopen it first if it cannot go on.” | Move it back, then block it |

### Refine a story

**Where:** **Work** › **Refinement**

1. Choose **+** on **New** to add an epic or story, or open one already there.
2. Drag it to **Refining** while you work on it, then to **Ready** when it can be built.

**What happens next**

- **Refinement** lists epics and stories only; **Board** lists everything but epics.
- A story in Ready is in To do on **Board**.
- On **Refinement**, **⋮** on a card holds **Ask for a proposal**, with AI on. The card then reads “Proposing”, “Waiting for a key” or “3 to review”.

### Use boards from the command line

**Where:** the product's command-line tool

1. List the boards, and show one with its cards.
2. Move a card by naming its column; for **In release**, add the stack's name, as in the example.
3. Block with a reason, and unblock.
4. Move an issue to a status by name without a board.

```text
tcms board list
tcms board show Board --blocked
tcms board move ACME-124 --column Working
tcms board move ACME-124 --column "In release" --stack Backend
tcms issue block ACME-124 --reason "Waiting on the sandbox keys"
tcms issue unblock ACME-124
tcms issue list --blocked
tcms issue move ACME-124 --status "In review"
```

**What happens next**

- A block without a reason is refused before anything is sent.
- A move over a limit prints “Over the limit” and still succeeds.
- A card with no stack, moved with no stack named, is done in no release when the project has none or several active stacks; the command says so.
- Naming a stack on any other column is refused before a request.

### Have your assistant move cards

Your connected assistant acts as you, with no more reach than a Member.

**Where:** your own AI assistant, connected to the product

1. Ask it to move a card to a column or a status, naming a stack for **In release**.
2. Ask it to block a card with a reason, or to unblock one.
3. Ask it to read a board, with only the blocked cards if you want.

**What happens next**

- It follows your rules, the close guard included.
- With several active stacks and none named, the card is done in no release and the assistant says so.

## For Managers

### Change the statuses

**Where:** **Settings** › **Workflow**

1. Rename a status, or choose **+ Add status**.
2. Add or remove the steps a card may take between statuses.
3. Choose **Save workflow**.

**What happens next**

- A status that holds a role shows a badge: New work, Working, Review or In release. It can be renamed; its **Remove** is disabled.
- The column that holds the Done status shows the release groups whatever you call it.
- A new project starts with all 30 steps between its six statuses.

### Shape a board

**Where:** **Settings** › **Boards**

1. Change a column's name or its *WIP limit*; leave the limit empty for none.
2. Add or remove a column, and choose which statuses it holds.
3. Choose **Save** for that board.
4. To group by epic, assignee, label, priority or release, use **Group** on the board itself.

**What happens next**

- A column over its limit is only marked; moves still land.
- A project keeps at least one board.

## For build pipelines

### Move and block a card from a pipeline

**Where:** the pipeline's own steps, with the command-line tool

1. Move a card by column or status, or block it with a reason, as a Member does.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Boards of a new project | Board and Refinement | everywhere | on the Boards screen |
| Statuses of a new project | New, Refining, To do, Working, In review, Done | everywhere | on the Workflow screen |
| Steps between statuses | All 30, any status to any other | *Move a card* | on the Workflow screen |
| Statuses that cannot be removed | The four that hold a role | *Change the statuses* | no — fixed in the system |
| Board lists | Board: everything but epics; Refinement: epics and stories | *Read the board* | no — fixed in the system |
| A new epic or story | Starts in New | *Create an issue from a column* | no — fixed in the system |
| Any other new issue | Starts in To do | *Create an issue from a column* | no — fixed in the system |
| Finished work in no release | Shown for 14 whole days | *Read the board* | no — fixed in the system |
| Entering In release | Puts the issue in its stack's open release; leaving takes it out | *Move a card* | no — fixed in the system |
| A card with no stack and one active stack | Takes that stack | *Put work in a release* | no — fixed in the system |
| A card with no stack and several | A person is asked; an assistant or the command line finishes it in no release | *Put work in a release* | no — fixed in the system |
| A card with another stack | Goes to its own group, with a notice | *Put work in a release* | no — fixed in the system |
| Blocked reason | Required, up to 500 characters | *Block a card and unblock it* | no — fixed in the system |
| Finished work | Cannot be blocked; finishing it clears a mark | *Block a card and unblock it* | no — fixed in the system |
| Who shapes boards and the workflow | Managers and Company Admins | *Shape a board* | no — fixed in the system |
| Work-in-progress limit | Reported, never refused | *Move a card* | on the Boards screen |
| Review to close | The assignee cannot move their own issue into In release when it is on | *Move a card* | on the review settings screen |

## Good to know

### Can I drag a finished card from No release onto a stack?
No. A card already in the Done status is not changed by a drop on the same column; give the issue a stack and a release on the issue.

### Is there still a Blocked column, or a testing board?
No. An issue that was blocked is in Working with the mark and the reason “Blocked before the upgrade”.

## See also

- [Releases](releases.md) — each stack's open release and how an issue is planned into it.
- [Cut a release](release-testing.md) — what **Cut** on a stack's group does.
- [Test a cut release](release-verdicts.md) — the failed mark.
- [Story refinement](story-refinement.md) — proposed criteria and tasks.
- [Stacks: set up and retire](stacks-setup.md) — the stacks whose releases are the groups.
- [Pull requests](pull-requests.md) — how a pull request moves a card.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A move by the command line, an assistant or a script that names another stack than the issue's is refused; the web app moves the card to its own group instead. Should they agree? | The same drop gives two outcomes |  |
| Q2 | A person on the web is asked for a stack; a move without one by the command line or an assistant finishes the issue in no release and says so. Is that the intended difference? | The issue is finished without anyone choosing |  |
| Q3 | The Blocked reason is trimmed, and spaces alone count as empty. Is that right? | A reason of spaces is refused |  |
| Q4 | A Manager's own statuses were converted by what they meant: not started became To do, in progress became Working, finished became Done. Is that right for every project? | An issue may have landed in a column its team did not expect |  |
| Q5 | Can a pipeline block a card? It holds the permission to edit issues. | The reason is recorded under the person who made the credential |  |
| Q6 | A cut release hides its finished cards, and an issue moved back to Working stays in it. Is that right? | The list testers read and the board differ |  |
| Q7 | The disabled **Remove** of a status with a role explains itself in a tooltip a mouse never shows. Should the reason be written on the screen? | Managers see a disabled button with no reason |  |

## About this document

**Created:** 2026-12-21
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — the lab runs the main line, which does not yet hold these screens

<!-- guide · id: AREA-011 · owner: product:doc-business-model · source: documenter @ 81092f46 · spec: 2026-12-20-three-column-board-design · audience: shareable -->
