# Story refinement: proposals for epics and stories

Ask for acceptance criteria and a breakdown of a rough epic or story, then accept, edit or reject what is proposed.

> [!IMPORTANT]
> Nothing proposed reaches the issue or the board until a signed-in person accepts it.

## In short

- A proposal for an epic or story holds acceptance criteria, child issues and questions that nothing written answers.
- You accept one item, several or all; if one cannot be added or created, none is.
- One proposal holds at most 15 criteria, 12 issues and 10 questions.
- Asking again replaces what still waits, and what you rejected is not proposed again in the same words.
- Your own assistant can read and file a proposal, but never accepts, rejects or asks for one.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Ask for a proposal, review it, and file one through their AI assistant. |
| Managers | Everything a Member does, plus read the record of it in **Project audit**. A Company Admin can do this on every project. |
| Build pipelines | Read and file proposals with a CI credential. They never ask, accept or reject. |

## How it fits together

- **Proposal** — one filing for one epic or story: a summary, proposed criteria, proposed issues and questions.
- **Round** — the number of a filing, such as Round 2. A later round replaces what still waits.
- **Waiting item** — a proposed criterion or issue that nobody has accepted or rejected.
- **Need** — one proposed task that cannot work without another of a different stack.

```mermaid
flowchart LR
  ask["Member asks for a proposal"] --> wait["Items wait for review"]
  helper["An assistant files one"] --> wait
  wait -->|"Accept"| made["Criteria added and issues created"]
  wait -->|"Reject"| gone["Not proposed again"]
  wait -->|"Ask again"| round["A new round replaces what waits"]
  round --> wait
```

## For Members

Managers can do these too.

### Ask for a proposal

Use it when an epic or story is too rough to build.

**Where:** **Work** › the epic or story › **Refinement** › **Ask for a proposal**

1. Open the epic or story and find the **Refinement** panel.
2. If you have a preference, write it in *Note (optional)*, up to 1,000 characters.
3. Choose **Ask for a proposal**.

**What happens next**

- The panel says “The refinement is being written.” while it runs on your model key.
- With no key saved it says “Waiting for a key.” with an **Add your AI key** link.
- While a request waits, any Member with a key sees **Run on my key**. Whoever runs it pays for it.
- Asking while one is queued, running or waiting adds no second request, and the new note is dropped.
- The same request is listed on the project's AI work.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Your key is refused | “Your key was refused.” | Choose **Check your key** |
| The run fails | “The last run failed.” with its reason | Ask again |
| It finds nothing to add | The run's one-line summary, or “The last run found nothing to add.” | Nothing |
| The list of AI work cannot be read | “The AI work list could not be read.” | Choose **Try again** |

> [!TIP]
> You can also ask from the **Refinement** board: **⋮** on a card, then **Ask for a proposal**. See [Boards](boards.md).

### Read what was proposed

**Where:** **Work** › the epic or story › **Refinement**

1. Read the line naming the round, who filed it and when, then the summary.
2. Read **Questions**, which nothing written answers yet.
3. Read the items under **Criteria**, **Stories** and **Tasks**.
4. Open **Description and criteria** on a proposed issue to see the rest of it.

**What happens next**

- A proposed issue shows its type, its stack and what it needs.
- A filing made by an assistant, or by a run, reads as that person's assistant.
- On an epic, proposals with no stack are listed under **Stories** and those with a stack under **Tasks**.
- A line counts decisions so far, such as “6 accepted, 1 rejected so far”.

### Accept what is right

**Where:** **Work** › the epic or story › **Refinement** › **Accept all**

1. Choose **Accept** on one item.
2. Or tick several and choose **Accept selected**.
3. Or choose **Accept all** for everything that waits.

**What happens next**

- An accepted criterion is added at the end of the issue's acceptance criteria, unticked. Existing criteria stay as they are.
- An accepted issue is created under the epic or story, unassigned, with priority Medium and in no release.
- Two created tasks that need each other are linked, whichever you accepted first.
- The epic or story keeps its status, stack, assignee and release.
- Epics now list their acceptance criteria on their page, as stories do.

**Example**

A story gets 4 criteria and 3 sub-tasks; the Frontend one needs a Backend one. You reject the third sub-task and choose **Accept all**.

Items proposed = 4 + 3 = 7
Items accepted = 4 + 2 = 6

The story gains 4 criteria and 2 sub-tasks, the two sub-tasks are linked, and the line reads “6 accepted, 1 rejected so far”.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A newer round replaced an item | “Something newer was proposed for this issue, so nothing was changed. Read the proposal again.” | Review the new round |
| Somebody rejected an item first | “An item was accepted or rejected the other way, so nothing was changed. Read the proposal again.” | Review what waits |
| The issue was saved while you were accepting | “Reload the issue to see the newer version, then reapply your change.” | Reload and accept again |
| The chosen stack is archived | “Choose one of this project's active stacks, or none.” | Edit the item's stack |

> [!NOTE]
> A refused item is marked in its row, and nothing from that press is added or created.

### Edit an item before you accept it

**Where:** **Work** › the epic or story › **Refinement** › **Edit**

1. Choose **Edit** on the item.
2. For a criterion, change its text.
3. For an issue, change its *Title*, *Type*, *Stack*, *Description* or *Acceptance criteria*, one per line.
4. To drop a need, choose **Remove** beside it.
5. Choose **Accept**.

**What happens next**

- What is added or created is what was on screen.
- **Discard edits** puts the proposed text back.
- *Type* is offered when more than one type fits. Changing to a type that takes no stack drops the stack.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The title is empty | “Give it a title.” | Write one |
| A title or criterion is over 500 characters | “Keep it to 500 characters or fewer.” or “Keep each criterion to 500 characters or fewer.” | Shorten it |
| More than 8 criteria on an issue | “An issue takes at most 8 acceptance criteria here.” | Remove some |

### Reject an item

**Where:** **Work** › the epic or story › **Refinement** › **Reject**

1. Choose **Reject** on the item.

**What happens next**

- It leaves the list and is not proposed again for this issue in the same words.
- You can still add the criterion or the issue by hand.
- Rejecting still works after the issue is done or its release is cut.

### Ask again

Use it in a later session, when you know more.

**Where:** **Work** › the epic or story › **Refinement** › **Ask again**

1. Answer a question in a comment, or write it in *Note (optional)*.
2. Choose **Ask again**.

**What happens next**

- The new round reads the issue as it now is, its comments and the earlier decisions.
- If it adds anything, every item still waiting is replaced. What it still finds needed is filed again.
- If it only asks questions, the waiting items stay. The panel shows the latest round's questions.
- It repeats nothing the issue already has, and nothing you rejected in the same words.

**Example**

After round 1, you accept 6 items and reject 1. You answer the question in a comment and ask again. Round 2 proposes one more sub-task.

Items waiting after round 2 = 1

The card reads “1 to review”.

### Have your assistant propose a breakdown

Your connected assistant, and the assistant in the product, act as you.

**Where:** your own AI assistant, connected to the product

1. Ask it to propose criteria or a breakdown for an epic or story.
2. Ask it to read what waits, or what was accepted and rejected.
3. Review what it filed in the **Refinement** panel.

**What happens next**

- It is told to file a proposal rather than create the issues.
- Each item comes back as added or skipped, with the reason.
- It cannot accept, reject or ask for a proposal.
- If you ask it to create sub-tasks directly, it still can.

### Read a proposal from the command line

**Where:** the product's command-line tool

1. Name the epic or story.

```text
tcms issue refinement ACME-124
tcms issue refinement ACME-124 --json
```

**What happens next**

- It prints the round, what waits, the questions, the counts of accepted and rejected, and the rejected titles.
- If nothing can be asked or accepted, it says why.
- It only reads: nothing is filed or decided from the command line.

## For build pipelines

### Read or file a proposal from a pipeline

**Where:** the pipeline's own steps, with a CI credential

1. Read a proposal with the command-line tool, as a Member does.
2. File one through the assistant tools.

**What happens next**

- A filing waits for a person, like any other.
- Asking, accepting and rejecting are refused: “A person has to do this”.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| What can be refined | Epics and stories that are not done and in no cut or closed release | *Ask for a proposal* | no — fixed in the system |
| Who asks | A signed-in Member or Manager, with AI on | *Ask for a proposal* | by a deployment setting |
| Note | Up to 1,000 characters | *Ask for a proposal* | no — fixed in the system |
| Requests per issue | One queued, running or waiting at a time | *Ask for a proposal* | no — fixed in the system |
| Size of one proposal | 15 criteria, 12 issues, 10 questions; more is skipped | everywhere | no — fixed in the system |
| Size of one item | Criterion or title 500, description 4,000, 8 criteria on an issue | *Edit an item before you accept it* | no — fixed in the system |
| What a story breaks into | Sub-tasks, each of one stack | *Read what was proposed* | no — fixed in the system |
| What an epic breaks into | Stories with no stack, and **Task**, **Bug** or **Spike** items of one stack | *Read what was proposed* | no — fixed in the system |
| One active stack | It is filled in | *Read what was proposed* | on the stacks settings screen |
| Several active stacks | A task filed with none is skipped | *Have your assistant propose a breakdown* | no — fixed in the system |
| No active stack | No stack is asked for | *Read what was proposed* | on the stacks settings screen |
| Already there | A criterion of the issue, or a child's title, is skipped | *Ask again* | no — fixed in the system |
| Rejected before | Skipped; capitals and extra spaces are ignored | *Ask again* | no — fixed in the system |
| Replacing | A round that adds an item replaces all that waits | *Ask again* | no — fixed in the system |
| A round that adds and asks nothing | Nothing is stored | *Have your assistant propose a breakdown* | no — fixed in the system |
| What the writer reads | The description up to 8,000 characters and the newest 30 comments up to 2,000 each | *Ask for a proposal* | no — fixed in the system |
| Accept in one press | All of them or none | *Accept what is right* | no — fixed in the system |
| A created issue | Starts where its type starts; a story in New, a sub-task in To do | *Accept what is right* | on the workflow screen |
| Stack of a created issue | Counts as confirmed; area, audience and summary are sorted as usual | *Accept what is right* | no — fixed in the system |
| Needs | Linked only between two stacks; otherwise dropped without stopping anything | *Accept what is right* | no — fixed in the system |
| Done or cut | Nothing can be asked, filed or accepted; what waits can be rejected | *Reject an item* | no — fixed in the system |
| The panel | Hidden when nothing can be asked and nothing waits | *Read what was proposed* | no — fixed in the system |
| The card count | Waiting items, on the **Refinement** board | *Ask for a proposal* | no — fixed in the system |
| AI off | No asking; filing and reviewing still work | everywhere | by a deployment setting |

## Good to know

### Will I be told when a proposal arrives?
No. The card on the **Refinement** board counts what waits.

### Who can see what was proposed and decided?
A Manager, in **Project audit**. The issue's page shows the latest round and the counts.

## See also

- [Boards](boards.md) — asking from a card and what the card shows.
- [Connect AI](connect-ai.md) — your model key and the list of AI work.
- [Issue sorting](issue-sorting.md) — how a created issue gets its area, audience and summary.
- [Issues that ship together](release-needs.md) — what a need does at a release.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Only the project audit keeps each proposal and decision, and only a Manager reads it. Should a Member see an issue's own history? | A Member cannot see who accepted or rejected an item |  |
| Q2 | Any Member with a key can run another person's waiting request, pays for it, and it reads as their assistant. Is that right? | The person who asked is not the one who pays or is named |  |
| Q3 | An item edited and then accepted no longer matches its proposed wording, so only the writer's instructions stop the old wording coming back. Is that enough? | The same work could be proposed twice |  |
| Q4 | Once an issue is done or its release cut and nothing waits, the panel is gone, with its questions and counts. Is that wanted? | The earlier decisions can no longer be read on screen |  |
| Q5 | Accepting a criterion sorts the story again, which may suggest a stack on a story that has none. Is that wanted? | A story split across stacks is meant to stay without one |  |
| Q6 | A need that cannot be linked when filed is dropped, so changing a stack while accepting does not bring it back. Is that right? | Two tasks may end up unlinked |  |

## About this document

**Created:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation was given, and no screen was looked at in a browser

<!-- guide · id: AREA-021 · owner: product:doc-business-model · source: documenter @ 32caa305 · models: ENT-008, DEC-005 · spec: 2026-12-20-story-refinement-design · audience: shareable -->