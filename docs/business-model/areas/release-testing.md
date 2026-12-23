# Releases: cut a release and share out its testing

Cut a stack's open release, then let testers work through it by audience and area, each area with an owner.

> [!IMPORTANT]
> A cut is not undone. A cut release's list is fixed: no issue joins it, leaves it or can be deleted.

## In short

- A Manager cuts a stack's open release, and the stack's next open release starts at the same moment.
- Before cutting, the Manager sees what goes, holds single issues back and sees what needs a look; nothing missing blocks a cut.
- An area with more than 9 issues is split into parts, unless a Manager changed the limit or turned splitting off.
- Any Member sets who tests each area or part, moves an issue to another part and names a part.

## Who uses it

| Who | What they do here |
|---|---|
| Managers | Cut a release, hold issues back, add merged work that waits, and set how large a part may be. Company Admins can do the same. |
| Members | Read a cut release, filter it, take or give an area, and arrange its parts. Their AI assistant can read it, set owners and move issues for them. Managers can do all of it. |

A build pipeline cannot cut a release or read its grouped list.

## How it fits together

- **Cut** — the moment a release's list of issues is fixed and handed to testing.
- **Held back** — an issue a Manager moves from this cut to the stack's next release before confirming.
- **Release area** — one area's share of one cut release, “No area” included, with its owner.
- **Part** — one share of a release area with more issues than the limit. Each has its own owner and may have a name.
- **Area owner** — the person who tests an area, or one part of it.

```mermaid
flowchart LR
  open["Open release"] -->|"Manager cuts"| cut["Cut release"]
  open -->|"Held back and targeting issues"| next["Next open release"]
  cut -->|"Large areas split"| parts["Areas and parts with owners"]
  parts -->|"Members test by area"| member["Member"]
```

## For Managers

### Cut a release

For a release ready to test.

**Where:** **Work** › **Board** › *In release* › **Cut** on the stack's group, or **Releases** › the open release › **Cut release**

1. Check the proposed *Next version*. If you like, change it, and give the next release a *Target date*.
2. Read the list, grouped by audience and then by area. Tick *Hold back* on any issue that should wait.
3. Under **Needs a look**, choose a count to show only those issues. For **Needs something not in this cut**, see *Issues that ship together*.
4. Choose **Cut release**.

**What happens next**

- The release reads **Cut**, with “cut by” your name and the date, and a new open release starts for the stack.
- Held-back issues are in the new release, still done. Holding back a story takes its tasks with it.
- Issues only targeting the release move to the new one, still targeting.
- Large areas are split into parts, and owners are carried over — see *How it is calculated*.
- No one is told. Finished cards leave *In release*; one moved back to Working stays in the cut release.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The release's issues changed while you were looking | “The release changed while you were looking. Check the list, then cut again.” Your ticks stay. | Check the list, then cut again |
| The stack already has the next version | “Backend 2.5.0: This stack already has a release called 2.6.0. Versions are matched without regard to case, so two that differ only in capitals would be one version twice. The same version in another stack is a separate release and is not affected.” | Type another version |
| Somebody else cut it first | “Backend 2.5.0: Only a stack's open release can be cut, and this one is cut or closed already. Open the stack's open release to cut it.” | Open the stack's open release |
| The release holds nothing | “Nothing to cut.” | Move work in first |
| You held back every issue | “Everything is held back, so there is nothing to cut.” | Untick at least one |
| You are not a Manager | “Only a Manager can cut a release.” | Ask a Manager |

**Example**

Backend 2.5.0 holds story A with its task A1, both done; a done task B; and a task D that is only targeting. You tick *Hold back* on B.

- The foot of the page reads “This cut: 1 goes to testing · 1 held back · 1 moves to the next release”.
- After the cut, 2.5.0 holds A with A1 under it. Backend 2.6.0 holds B, still done, and D, still targeting.

> [!WARNING]
> There is no way back from a cut.

### Add merged work that is waiting

For merged work not yet in the release.

**Where:** **Releases** › the open release › **Cut release** › *Waiting outside this release*

1. Read why each issue waits: *needs a stack*, *needs a second person* or *needs a move*.
2. For an issue with no stack, choose its stack.
3. Choose **Add to release**.

**What happens next**

- The issue joins its stack's open release, and the list on the page is read again.
- The list shows merged issues of this stack, or with no stack.
- A refusal shows the issue's key and reason above the list.

### Set how large a part may be

**Where:** **Settings** › **Stacks** › *Large areas*

1. In *Split an area with more than … issues*, type a whole number from 1 to 100, or tick *Never split*.
2. Choose **Save limit**.

**What happens next**

- You see “Limit saved”. Later cuts use the new limit; releases already cut do not change.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The number is outside 1 to 100 | “Enter a whole number from 1 to 100.” | Type another number |

### Cut from the command line

**Where:** the product's command-line tool

1. Name the stack, and add each issue to hold back, the next version or its date if you like.
2. Read what goes, what waits and what needs a look, then agree to the question.

```text
tcms release cut Backend
tcms release cut Backend --hold ACME-12 --next-version 2.6.0 --next-date 2027-01-15
tcms release list --stack Backend --state cut
```

**What happens next**

- You see the release that was cut, how many issues go to testing, and the next release.
- The tool needs a token that carries the Manager role. Only a Company Admin can issue one, under **Administration** › **API tokens**, and the release then names that Company Admin as the person who cut it.
- With no terminal to answer at, nothing is cut unless you add the option that says yes.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You answer no | “Cancelled. Nothing was cut.” | Run it again when ready |

> [!WARNING]
> If the answer is lost, list the cut releases before running it again: a second run cuts the next release.

## For Members

### Read a cut release

**Where:** **Releases** › a cut release

1. Read the header: the state, who cut it and when.
2. Work down the list, grouped by audience, then area or part, with plain summaries and [test case](release-cases.md) counts.
3. To see a story's tasks, choose “2 tasks” under it.
4. To find your own work, choose *Mine* in *Owner*.
5. Narrow the list with *Audience*, *Area*, *Owner* or the search over key, title and summary.

**What happens next**

- The total reads “12 issues”, or “3 of 12 issues” while filtered. The filters stay in the page's address, so a link keeps them.
- Issues with no audience are under **No audience**, last; those with no area under **No area**, last within each audience.
- A value AI suggested and nobody confirmed is marked, as is a proposed area.
- If nothing matches, you see “No issue matches” with **Clear**.
- A closed release reads the same way and nothing on it can be changed.

### Take or give an area

**Where:** **Releases** › a cut release › an area's *Owner*

1. Choose *Me*, another person, or *Nobody*.

**What happens next**

- The owner is saved. An area listed under two audiences has one owner, shown in both places.
- If the save is refused, the previous owner shows again, with why.

### Arrange the parts of an area

**Where:** **Releases** › a cut release › an issue › **Move to part**

1. Choose another part, or **New part**.
2. To name a part, type in *Name this part* and press Enter. The field shows once the area has more than one part.

**What happens next**

- You see, for example, “ACME-12 moved to part 2”.
- A part left with no issue is removed, with its name, owner and tester note. The other parts keep their numbers.
- A story's tasks have no part of their own: they go where the story goes.

> [!NOTE]
> A part's name cannot be changed while its owner has left the project. Choose another owner, or *Nobody*, first.

### Do the same from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Read a cut release: it comes grouped as the page is.
2. Set who tests an area or part, or name a part.
3. Move an issue to another part; one above the highest makes a new part.

```text
tcms release show Backend 2.5.0
tcms release area Backend 2.5.0 --area Checkout --part 1 --owner "Milo Tester"
tcms release move-part Backend 2.5.0 ACME-12 --part 2
```

**What happens next**

- Your assistant acts as you, with a Member's reach. It cannot cut a release.
- Your assistant reads a large release in pages of 25 issues.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who cuts a release | A Manager or Company Admin; never a Member, an AI assistant or a build pipeline | *Cut a release* | no — fixed in the system |
| Which release can be cut | A stack's open release only, once | *Cut a release* | no — fixed in the system |
| A cut with nothing to test | Refused | *Cut a release* | no — fixed in the system |
| A changed list | A cut is refused when issues joined or left since the page was read; a changed title does not refuse it | *Cut a release* | no — fixed in the system |
| Undoing a cut | Not possible | *Cut a release* | no — fixed in the system |
| Needed issues | Left behind only after **Cut without them** | *Cut a release* | no — fixed in the system |
| Missing values | No area, no audience, unconfirmed values, a proposed area and issues waiting to be sorted never block a cut | *Cut a release* | no — fixed in the system |
| Next version | 1 to 40 characters, not used by the stack already; left empty, the proposal is used | *Cut a release* | on the cut page |
| Next release's target date | None unless you give one | *Cut a release* | on the cut page |
| Earlier cuts | A stack can be cut while an earlier cut release is still in testing; the page says, for example, “Backend 2.4.0 is still in testing” | *Cut a release* | no — fixed in the system |
| A merge or move during a cut | Goes to the new open release | everywhere | no — fixed in the system |
| A fixed list | No issue joins or leaves a cut release, or is deleted from it; its stack and release do not change | everywhere | no — fixed in the system |
| Sub-tasks moved after a cut | Moving a task under another story, or out of one, is still accepted and changes which rows the release lists | *Read a cut release* | no — fixed in the system |
| Corrections after a cut | An issue's area, audience or summary can still be corrected, and the page follows | *Read a cut release* | on the issue |
| Area limit | 9 issues unless changed; 1 to 100, or never split | *Set how large a part may be* | on **Settings** › **Stacks** |
| Who arranges a cut release | A Member, Manager or Company Admin | *Take or give an area* | no — fixed in the system |
| Area owner | A person who works on the project, or nobody | *Take or give an area* | on the release page |
| An owner who leaves the project | Stays named until someone else is chosen | *Take or give an area* | on the release page |
| Part name | 1 to 60 characters, or none | *Arrange the parts of an area* | on the release page |
| Archiving a stack | Refused while one of its releases is cut and not closed | everywhere | no — fixed in the system |

## How it is calculated

### What goes to testing

```text
Goes to testing = issues in the release − held back
Moves on = issues only targeting the release
```

Where: an epic is not counted, and a task whose story is in the same release is listed under the story and not counted again. A task whose story is not in the release, only targeting included, is an issue of its own.

### How a large area is split

```text
Parts of an area = 1, when the area's issues are within the limit
Parts of an area = the issues filled into parts of at most the limit, otherwise
```

Where: splitting happens once, at the cut, area by area, “No area” included. Issues are taken by audience, then epic or story, then number; those with no audience or no parent come last. Issues of one audience and one epic or story stay in one part when they fit. A group larger than the limit fills the current part and continues in the next. An issue with no parent is placed on its own.

**Example**, with a limit of 9:

| Checkout holds | Parts |
|---|---|
| 12 issues with no parent | 9 and 3 |
| 5 of one epic, 5 of another, 2 with none | 5 and 7 |
| 4 of one epic, 11 of another | 9 and 6 |
| 9 issues | one part of 9 |

The cut page says “Checkout will split into at least 2 parts” for 12 issues. The cut itself may make more, because it keeps groups together.

### Who owns an area after a cut

```text
Owner = the owner of the same area and part in the stack's previous cut or closed release, else nobody
```

Where: the person must still work on the project. A part's name is not carried over.

### Which part an issue is in after a correction

```text
Part = the part given at the cut, while the issue's area is unchanged
Part = the lowest part of its new area, otherwise; part 1 if that area has none
```

Where: an area later removed from the project's list shows its issues under “No area”, and its owner is no longer shown. A part that a correction leaves with no issue is not shown.

## See also

- [Releases: planning work into each stack's open release](releases.md) — how work gets into a release before it is cut.
- [Stacks: set up and retire](stacks-setup.md) — the stacks each release belongs to.
- [Releases: issues that ship together](release-needs.md) — needs and joint cuts.
- [Releases: test a cut release](release-verdicts.md) — recording results.
- [Releases: what to check in each area](release-packs.md) — sheets.
- [Releases: put a release into production and close it](release-shipping.md) — after testing.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q2 | Moving a task under another story changes which issues a cut release lists. Should it be refused? | The list is meant to be fixed |  |
| Q3 | A Manager cuts from the command line only with a token a Company Admin issued, and the release names the Company Admin. Should a Manager have their own? | It decides who can cut there, and whose name the release carries |  |
| Q4 | The cut page says “at least” how many parts an area will split into. Is that enough? | The cut can make more parts than the figure shown |  |
| Q5 | A part's owner is carried to the next cut and its name is not. Should the name be carried? | Testers may rely on named parts |  |
| Q6 | Setting an owner or moving an issue is not recorded in the project's audit trail. Should it be? | Nobody can see afterwards who changed it |  |

## About this document

**Created:** 2026-12-22
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-016 · owner: product:doc-business-model · source: documenter @ e12dc2f2 · models: ENT-006 · spec: 2026-12-20-cut-a-release-design, 2026-12-20-issues-that-ship-together-design, 2026-12-20-test-and-close-a-release-design, 2026-12-20-area-packs-design, 2026-12-20-test-cases-by-area-design · audience: shareable -->
