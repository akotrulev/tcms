# Releases: issues that ship together

Say that one issue needs an issue of another stack, and cut both releases together so nothing goes to testing without what it needs.

> [!IMPORTANT]
> A cut that would send an issue to testing without what it needs happens only after the Manager says to cut without it.

## In short

- A need links two issues of different stacks: the needed one may go ahead, the needing one may not.
- Both issues and their board cards show the need, and a need that is behind carries the word “behind”.
- The cut page lists what would be left behind and offers to cut the other stack's release in the same confirmation.
- Several releases confirmed together are all cut, or none of them is.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Add and remove needs, and read them on issues, cards and cut releases. Their AI assistant can do the same. Managers can do all of it. |
| Managers | See what a cut would leave behind, cut several stacks at once, or cut without what is needed. Company Admins can do the same. |
| Build pipelines | Add and remove needs with a CI credential. They cannot cut. |

## How it fits together

- **Needs** and **Needed by** — the two ends of one link. A needs B when A cannot work on an environment without B.
- **Behind** — the needed issue has not got as far as the issue that needs it.
- **Joint cut** — one confirmation that cuts the open releases of several stacks, all or none.

```mermaid
flowchart LR
  member["Member says one issue needs another"] --> both["Both issues and cards show it"]
  both --> cut["Manager opens the cut page"]
  cut -->|"Cut the other release too"| joint["Both releases cut together"]
  cut -->|"Cut without them"| alone["One cut, the gap recorded"]
```

## For Members

### Say that an issue needs another

**Where:** **Work** › the issue › **Needs** or **Needed by** › **Add**

1. Choose **Add** under **Needs**. To say that another issue needs this one, choose **Add** under **Needed by**.
2. Type a key or a title.
3. Choose the issue from the list, which shows up to 20 issues of other stacks.

**What happens next**

- Both issues show the link, one under **Needs** and the other under **Needed by**.
- Each row shows the key, title, stack, status and place.
- The place reads “Not in a release”, “In Backend 2.5.0”, “In testing in…”, “In production in…” or “Released in Backend 2.3.0”.
- A row whose needed issue is behind reads “behind” — see *How it is calculated*.
- The project's audit trail records the change; the issue's page shows no history.

**Example**

ACME-20 is in Frontend's open release and needs ACME-7.

| Where ACME-7 is | Behind |
|---|---|
| In no release, a release it only targets included | yes |
| In Backend's open release | no |
| In a cut or closed release | no |

Once Frontend's release is cut, an ACME-7 still in an open release is behind. One that failed testing is behind wherever it is.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The issue has no stack | **Add** is greyed out, with “Give this issue a stack first” | Give it a stack |
| No issue fits what you typed | “No issue of another stack matches.” | Type something else, or check the other issue's stack |
| The issues did not load | “The issues did not load, so there is nothing to pick from.” | Choose **Retry** |

### Remove a need

**Where:** **Work** › the issue › **Needs** or **Needed by**

1. Choose **Remove** on the row.

**What happens next**

- The link goes from both issues at once. Nothing is asked first.
- Neither issue changes otherwise.

### See needs on the board

**Where:** **Work** › **Board** › a card

1. Read the lines on the card.

**What happens next**

- A card reads, for example, “Needs ACME-7” or “Needed by ACME-20”. With several it reads “Needs 2”, and pointing at the line shows every key.
- “behind” appears on the **Needs** line when a needed issue is behind. The **Needed by** line carries no such mark.

### See what a cut release needs

**Where:** **Releases** › a cut release

1. Read the line under an issue, such as “Needs ACME-7”.
2. For a story's tasks, choose “2 tasks” and read their lines.

**What happens next**

- The line says where the needed issue stands, “behind” when it is, and “failed testing” when it failed.
- The mark goes when the other release catches up. A closed release reads the same way.
- An open release's page shows no needs.
- A row shows what the issue needs, not what needs it.

### Work with needs from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Name the issue first and the issue it needs second.
2. Read an issue to see both lists.
3. Remove a need the same way. You are asked before it is removed.

```text
tcms issue need ACME-20 ACME-7
tcms issue show ACME-20
tcms issue unneed ACME-20 ACME-7
```

**What happens next**

- On the command line's **Needed by** list, a behind need reads “this issue is behind”.
- Needs also show on a cut release, and in what you or your assistant read before working a task.
- Your assistant removes a need only where its app can ask you to confirm.
- The assistant inside the product adds needs and cannot remove them.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Both keys are one issue | “An issue cannot need itself.” | Name another issue |
| One issue has no stack | “ACME-7 has no stack. Give it one first; an epic never has one.” | Give it a stack |
| Both are of one stack | “Both issues are of one stack. An issue needs an issue of another stack.” | Name an issue of another stack |
| Your assistant's app cannot ask you | “Refused: this client cannot ask for confirmation, and deletions on this server require it. Nothing was removed. …” | Remove it on the issue's page |

## For Managers

### Check what a cut would leave behind

**Where:** **Releases** › the open release › **Cut release**

1. Read **Needs something not in this cut** above the list: the issue, what it needs, and why.
2. Take the offer beside a line, if there is one — see *How it is calculated*.
3. Read **Waiting on this cut in another release**.

**What happens next**

- Both lists follow your *Hold back* ticks and the releases you add.
- **Add to release** puts a finished needed issue in its stack's open release, and marks a merged, waiting one done.
- The second list names issues of other releases that need something in this one. It asks for nothing.

**Example**

ACME-20, in Frontend 3.1.0, needs ACME-7, in Backend 2.5.0.

| You cut | You hold back | The page shows |
|---|---|---|
| Frontend | nothing | “in Backend 2.5.0, not in this cut” |
| Frontend and Backend | nothing | no need |
| Frontend and Backend | ACME-7 | “held back: untick its Hold back to send it” |
| Frontend and Backend | ACME-20 | no need |
| Backend | nothing | “ACME-20 needs ACME-7 and is in Frontend 3.1.0”, with **Cut Frontend 3.1.0 too** |

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| **Add to release** is refused | The issue's key and the reason, above the list | Fix what it names, on the issue |

### Cut another stack's release with it

**Where:** the cut page › **Cut Backend 2.5.0 too**

1. Choose **Cut Backend 2.5.0 too** beside the line that offers it.
2. Read the new section, which has its own list, waiting work, *Hold back* ticks, *Next version* and *Target date*.
3. Add further releases the same way. **Remove from this cut** takes an added one out.
4. Choose **Cut releases**.

**What happens next**

- Every release listed is cut and gets its next open release, or none of them is.
- The foot of the page has one line per release, such as “Frontend 3.1.0: 2 go to testing · 0 held back · 0 move to the next release”.
- You see “Frontend 3.1.0 and Backend 2.5.0 cut” and return to the release you started from.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A list changed while you were looking | “Frontend 3.1.0: Issues joined or left the release since you read it, so nothing was cut. Read the list again, then cut. Check the lists, then cut again.” Added releases and ticks stay. | Check the lists, then cut again |
| Everything in one section is held back | “Backend 2.5.0: Everything is held back, so there is nothing to cut.” | Untick one, or remove that release |

A cut's other refusals also name the release.

### Cut without what is needed

**Where:** the cut page

1. Read the needs still listed.
2. Tick **Cut without them** beside the confirm button.
3. Choose **Cut release**, or **Cut releases**.

**What happens next**

- The cut happens. The needed issues stay where they are.
- The audit record of each cut names the needs that release went without. The audit screen shows the cut, not those names.
- A need that joins the list unticks the box.

> [!WARNING]
> A cut is not undone.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The box is not ticked | “Something needed is not in this cut. Change the cut, or tick “Cut without them”.” The button is greyed out. | Change the cut, or tick the box |
| A need was added since you read the page | “Something needed is not in this cut. Check the list, then cut again.” Nothing is cut. | Check the list, then tick again |

### Cut several stacks from the command line

**Where:** the product's command-line tool

1. Name the first stack, and each further one with the option for another stack. Hold back any issue of any of them.
2. Read each release, then the needs.
3. To cut despite them, add the option that accepts them, and agree to the question.

```text
tcms release cut Frontend --with Backend
tcms release cut Frontend --with Backend --hold ACME-21 --accept-unmet
```

**What happens next**

- All named releases are cut, or none of them is.
- The next version and date you can give apply to the first stack. Each further one takes its proposed version and no target date.
- With a needed issue left behind and not accepted, nothing is cut, even if you answered the question in advance.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A needed issue would be left behind | “Nothing was cut: these would go to testers without what they need — ACME-20 needs ACME-7. Cut the other stack too (--with STACK), hold the needing issue back (--hold KEY), or pass --accept-unmet to cut without them.” | Do one of the three |
| A need was added after the list was read | “Nothing was cut. These needs are unmet and not acknowledged: ACME-20 needs ACME-7. Cut the needed issue's release too, hold the other issue back, or acknowledge the need.” | Run the command again |
| A stack is named twice | “Stack 'Backend' is named twice. Name each stack once.” | Name it once |

## For build pipelines

### Add or remove a need from a pipeline

**Where:** the pipeline's own steps, with the command-line tool

1. Run the command that adds the need, or the one that removes it with the option that says yes.

**What happens next**

- The same rules apply as for a Member.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Which issues can be linked | Two different issues of one project, each with a stack, the stacks differing; never an epic | *Say that an issue needs another* | no — fixed in the system |
| How many needs | Any number each way; two issues can need each other | *Say that an issue needs another* | no — fixed in the system |
| Adding a need twice, or removing one that is not there | Changes nothing | everywhere | no — fixed in the system |
| Who adds and removes | A Member, Manager or Company Admin, their assistant, or a CI credential; from either issue | everywhere | no — fixed in the system |
| The search | Up to 20 matching issues of other stacks | *Say that an issue needs another* | no — fixed in the system |
| What a need stops | No move, merge or move into a release, and it does not mark an issue Blocked | everywhere | no — fixed in the system |
| A stack changed later | The need stays, even if both issues are then of one stack or one has none | everywhere | no — fixed in the system |
| A deleted issue, or one that became an epic | Its needs are not shown and never warn | everywhere | no — fixed in the system |
| After a cut | A need can still be added or removed | *See what a cut release needs* | no — fixed in the system |
| Cutting while a needed issue is left behind | Only after **Cut without them**, or the command line's option | *Cut without what is needed* | no — fixed in the system |
| Several releases at once | All cut or none; open releases of one project, each named once | *Cut another stack's release with it* | no — fixed in the system |
| Who cuts | A Manager or Company Admin; never an assistant or a CI credential | *Cut another stack's release with it* | no — fixed in the system |
| Next version and date of a further stack from the command line | The proposed version, no date | *Cut several stacks from the command line* | no — fixed in the system |

## How it is calculated

### When a need is behind

```text
Behind = the needed issue failed testing, or is in no release,
         or its release is at an earlier stage than the needing issue's
```

Where: the stages in order are in no release, open, cut, in production and closed. An issue that only targets a release, or is merged and waiting, is in no release.

### What a cut would leave behind

```text
Left behind = the needing issue goes to testing in this cut
              and the needed issue does not
              and (the needed issue failed testing, or its release is not cut or closed)
```

Where: an issue goes when it is in one of the releases being cut and is not held back. A story's tasks go with it.

| What the page says | What it offers |
|---|---|
| “failed testing in Backend 2.4.0” | Nothing: hold the needing issue back, or cut without |
| “in Backend 2.5.0, not in this cut” | **Cut Backend 2.5.0 too** |
| “held back: untick its Hold back to send it” | Untick it |
| “done, not in a release” | **Add to release**, after which the first line applies |
| “not merged yet” | Nothing: hold the needing issue back, or cut without |
| “has no stack” | Nothing, even when the needed issue is done |

## See also

- [Releases: cut a release and share out its testing](release-testing.md) — holding back and waiting work.
- [Releases: put a release into production and close it](release-shipping.md) — the same warning at those steps.
- [Releases: planning work into each stack's open release](releases.md) — how work gets in.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A done needed issue with no stack gets no button. Should the page offer to give it a stack? | It means leaving the page |  |
| Q2 | A needing issue held back in an added release gets no note. Should it? | The needed work goes ahead unremarked |  |
| Q3 | **Cut without them** stays ticked until a new need appears. Is that enough? | It was ticked for an earlier choice |  |
| Q4 | A card shows “behind” on **Needs** only, while the issue page marks both lists. Should the needed card show it too? | The people who can clear it may not see it |  |
| Q5 | Should the command line let a further stack's version and date be chosen? | The web page does |  |
| Q6 | Should the audit screen show the needs a cut went without? | It shows only the cut |  |

## About this document

**Created:** 2026-12-22
**Last updated:** 2026-12-22
**Describes:** the product as it was on 2026-12-22
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-017 · owner: product:doc-business-model · source: documenter @ 1dc1f4e7 · spec: 2026-12-20-issues-that-ship-together-design, 2026-12-20-test-and-close-a-release-design · audience: shareable -->
