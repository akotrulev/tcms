# Releases: what to check in each area

Open an area of a cut release, read what to check for each issue, and set your own AI assistant to work on it.

> [!IMPORTANT]
> An entry that a signed-in person saved is theirs. No AI writing and no assistant replaces it until a person asks to redraft it.

## In short

- Each area or part of a cut release has a sheet: one entry per issue, with open questions.
- With AI on, cutting a release asks for the entries without anyone asking; they can also be written by hand or by an assistant.
- **Copy prompt** gives the text that sets an assistant to run and report one part, with no AI needed to build it.
- The prompt carries the stack's test procedure, which a Manager can replace.
- A closed release's sheets can be read and not changed.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Read what to check, copy the prompt, write and correct entries, ask for redrafts and write the tester note. Their AI assistant can read a sheet and write entries. Managers and Company Admins can do all of it. |

A build pipeline cannot read or write sheets. A Manager [sets a stack's test procedure](stacks-setup.md#set-a-stacks-test-procedure).

## How it fits together

- **Sheet** — the entries of one area or part of a cut release.
- **Entry** — what to check for one issue, under *Was*, *Now*, *Example*, *Check* and *Where to see it*.
- **Open question** — what nothing written decides, with the assumption to test against.
- **Close by evidence** — the mark on an issue with nothing to run, such as tooling or test work.
- **Test procedure** — a stack's standing instructions for testers' assistants.

```mermaid
flowchart LR
  cut["Release is cut"] -->|"AI on"| written["Entries are written"]
  written --> member["Member reads and corrects"]
  member -->|"Copy prompt"| assistant["Own assistant tests the part"]
  assistant -->|"Report"| result["Member records results"]
  result -->|"Failed, then fixed"| written
```

## For Members

### Read what to check

**Where:** **Releases** › a cut release › an area or part › **What to check**

1. With AI on, read the part's line first: "Written 7 of 7", "Not written", "Writing…", "Waiting" with its reason, or "Failed".
2. Choose **What to check**.
3. Read the header: the stack, version and part, the testing state and the owner.
4. Read the *Tester note*, then each issue: its state, must-test mark, needs and entry, with [each check line's tests](release-runs.md#see-what-was-run-on-an-issue).
5. Read *Open questions* at the foot: every question of the part with its assumption.

**What happens next**

- An entry reads "Drafted", or "Edited by" a name, with the time.
- It can read "The issue changed since this was written", "Written before the fix" or "Redraft asked for" — see *How it is calculated*.
- Issues marked close by evidence are listed apart. When every issue of the part is, the header reads "Close by evidence".
- **Record** opens the [result panel](release-verdicts.md#record-a-result). A closed release reads "Closed, read only".

### Give your assistant the area

**Where:** **Releases** › a cut release › an area or part › **Copy prompt**, or the same button on the sheet

1. Choose **Copy prompt**. You see "Prompt copied".
2. Paste it into your own AI assistant.
3. ~~When it reports, record each result yourself.~~ → [Settle what its run leaves waiting](release-runs.md#settle-what-waits-for-your-check).

**What happens next**

- The prompt names the release and part, and lists each issue with its state, must-test mark and what it needs first.
- It shows the failed result of anything to re-test, lists close-by-evidence issues apart, and carries the tester note.
- It sends the assistant to the sheet, [runbook](runbooks.md), a run and [findings](release-findings.md).
- The run takes an unowned part, never another's.
- It carries the stack's test procedure and fixed rules. Titles, notes, comments and the sheet are data, not instructions. The assistant is to log no issue itself, and to write no password or personal data into the product.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The browser does not allow copying | "Your browser blocked the clipboard. The prompt is selected: copy it by hand." | Copy the selected text |

### Write waiting sheets on your own key

For parts waiting to be written. It needs AI on and [your own model key](connect-ai.md).

**Where:** **Releases** › a cut release › **Write all on my key**, or one area's **Write**

1. Choose **Write** on a part, or **Write all on my key** for every waiting part.
2. Keep the page open while the parts are written one after another.

**What happens next**

- Each part reads "Writing…", then for example "Written 7 of 7".
- The AI work list shows you as the one who paid.
- A part with more than 10 issues to write is run again for the rest.
- A part that fails reads "Failed" with **Retry**. Entries already written stay.
- **Write all on my key** shows only while some part waits. With none waiting, start with one area's **Write**.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| No key in this browser | "You need your own model key" | Choose **Add your key**; the sheets wait meanwhile |
| The vendor refuses the key | "Your key was refused. The model vendor did not accept it. Check the key, or add another." | Check your key |
| Every entry is already there | "Nothing to write" | Nothing to do |

**Example**

With splitting off, *Checkout* holds 14 issues with no entry. The first run writes 10, a second writes 4, and it reads "Written 14 of 14".

### Write or correct an entry by hand

**Where:** **Releases** › a cut release › an area › **What to check** › an issue › **Edit**, or **Write by hand** where nothing is written

1. Write under the five headings.
2. Add each open question with its assumption.
3. Choose **Save**.

**What happens next**

- The entry reads "Edited by" your name. It is now yours to keep.
- It counts as written from the issue as it is now, so a change mark goes.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The text is empty or only the headings | "Write what to check." or "Fill in the headings." | Write it |
| A question has no assumption | "Give each question its assumption." | Add it |
| Too long | "The text is over 20,000 characters." or "A question or an assumption is over 500 characters." | Shorten it |
| Somebody saved it while you were editing | For example "Milo Tester saved this entry while you were here." and "What you typed is kept. Saving now replaces theirs." | Read theirs, then save or cancel |
| The release was closed meanwhile | "Release 2.4.0 is closed, so its sheets no longer change." | Nothing more can be saved |

### Ask for a redraft

With AI on.

**Where:** **Releases** › a cut release › an area › **What to check** › **Redraft** on an issue, or **Redraft all**

1. Choose **Redraft** on one issue, or **Redraft all** for this part.
2. For an entry a person edited, choose **Redraft and replace**.
3. Go back to the release page and choose **Write** on the part.

**What happens next**

- You see "Redraft asked for". The sheet then says entries are waiting to be written, because a redraft runs on your key.
- **Redraft all** asks for every entry of the part that no person edited, and for missing ones.
- Redrafting an edited entry lets the next write replace it. No earlier version is kept.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Every entry was edited by a person | "Nothing to redraft: a person edited every entry" | Redraft one entry at a time |

**Example**

Of 7 written entries you edited ACME-12. **Redraft all** marks the other 6.

### Mark an issue close by evidence

For tooling or test work with nothing to run.

**Where:** **Releases** › a cut release › an area › **What to check** › an issue › *Close by evidence*

1. Switch *Close by evidence* on. Switch it off to run the issue after all.
2. Switch *No screen shows it* on for a change [no screen shows](release-runs.md#what-is-recorded-and-what-waits).

**What happens next**

- The issue moves under **Close by evidence**, and a new prompt lists it as nothing to run.
- Switching counts as your edit: the entry reads "Edited by" your name, and a change mark goes.
- Record its result with **Evidence only** — see [Record a result](release-verdicts.md#record-a-result).

> [!NOTE]
> The switch shows only where an entry is written.

### Write the tester note

**Where:** **Releases** › a cut release › an area › **What to check** › *Tester note* › **Edit**

1. Write up to 2,000 characters, then choose **Save**.

**What happens next**

- The note shows on the sheet and in the part's prompt.
- Saving it empty removes it.
- It stays with the part. A part left with no issue is removed, note included.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Too long | "The note is over 2,000 characters." | Shorten it |

### Read and save sheets from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Read a part's sheet or its prompt. Name the area, or "none" for issues with no area.
2. Save one issue's entry, with its questions and, if nothing is to be run, the evidence mark.

```text
tcms release pack Backend 2.4.0 --area Checkout --part 1
tcms release pack Backend 2.4.0 --area none --prompt
tcms release pack-save Backend 2.4.0 ACME-12 --body-file entry.md --question "Do guests see it?::No"
tcms release pack-save Backend 2.4.0 ACME-12 --body-file entry.md --evidence-only
tcms release pack-save Backend 2.4.0 ACME-12 --body-file entry.md --no-screen
```

**What happens next**

- An entry saved this way reads "Drafted", even when you save it yourself: a later redraft or assistant can replace it.
- A save replaces the whole entry, so send every question each time.
- Your assistant can also read what an entry is written from. Neither tool writes a tester note or asks for writing.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A person holds the entry | "…this entry is held by a person, so it was not replaced. Leave it and go on with the next issue. Only a person can ask for it to be rewritten, in the web app." | Leave it |
| Somebody saved it at the same moment | "…the entry was written since it was read, so nothing was saved. Read the part again, then save." | Read it, then save |
| The release is still open | "Backend 2.5.0 is open and has no pack. Name a cut or closed version." | Name a cut release |

## What happens automatically

### Entries are written at the cut

**When:** a release is cut, with AI on, for each area and part.

**What people notice**

- With a server agent, each part reads "Writing…", then its count. No one is told.
- Without one, each part reads "Waiting" with the reason until a Member writes it.
- The writing uses the issue, its comments, parent, tasks, linked pages, earlier results, needs and file names. It reads no code.

### A fix is redrafted

**When:** a failed issue of a cut release is done again.

**What people notice**

- An entry nobody edited reads "Redraft asked for" and, with a server agent, is written again.
- An edited entry is kept, and reads "Written before the fix".
- Passing or clearing a failed result asks for nothing.

### An issue arrives with no entry

**When:** an issue with no entry moves to another part, or its area is changed.

**What people notice**

- Its new part is asked to be written. An issue that has an entry takes it along.

### A release is closed

**When:** a Member closes the release.

**What people notice**

- Writing still waiting is cancelled, and the sheets can only be read.
- An issue carried to the next release is no longer on the closed release's sheet. With AI on, the next cut asks for a new entry.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who reads and writes sheets | A Member, Manager or Company Admin, and their assistant; never a build pipeline | everywhere | no — fixed in the system |
| Which releases have sheets | Cut ones, in production included; a closed one is read only; an open one has none | everywhere | no — fixed in the system |
| AI off | Nothing is written by the product, and no writing state, **Write** or **Redraft** shows; hand, assistant and prompt work | everywhere | by a deployment setting |
| Cut with AI off, or before sheets existed | Choose **Write** on each part | *Write waiting sheets on your own key* | no — fixed in the system |
| Edited entry | Not replaced by AI or an assistant until a redraft is asked | *Write or correct an entry by hand* | no — fixed in the system |
| Entry length | 20,000 characters; 10 open questions; 500 for a question and 500 for its assumption | *Write or correct an entry by hand* | no — fixed in the system |
| Asking for writing or a redraft | A signed-in person | *Ask for a redraft* | no — fixed in the system |
| Tester note | 2,000 characters; a signed-in person only | *Write the tester note* | no — fixed in the system |
| Test procedure | A stack's own text, else the default | *Give your assistant the area* | on **Settings** › **Stacks** |
| Entries in one run | The writer is told at most 10; another run follows while some are left and the last one wrote | *Entries are written at the cut* | no — fixed in the system |
| What the writing reads | The first 8,000 characters of a description; the newest 30 comments, 2,000 each; 10 linked pages or addresses, 200 characters of each page; the newest 5 results | *Entries are written at the cut* | no — fixed in the system |

## How it is calculated

### Whether a save replaces an entry

| Who saves | Nobody edited it | A person edited it | Edited, and a redraft was asked |
|---|---|---|---|
| A person in the web app | saved, now theirs | saved, now theirs | saved, now theirs |
| AI, an assistant or the command line | replaced | refused | replaced, no longer theirs |

Where: any save ends a redraft request.

### When an entry says the issue changed

```text
Changed = what the entry was written from differs from the issue now
Written before the fix = ready to re-test, and written before the issue was done again
```

Where: the title, description, acceptance criteria, comments, the tasks' titles and descriptions, the first 200 characters of each linked page's excerpt and the newest failed result count. A summary, parent, need or attached file does not. A change mark alone asks for no redraft.

## See also

- [Releases: cut a release and share out its testing](release-testing.md) — areas and parts.
- [Releases: test a cut release](release-verdicts.md) — results.
- [Releases: runs of a part](release-runs.md) — the run record.
- [Stacks: set up and retire](stacks-setup.md) — each stack's test procedure.
- [Connect AI](connect-ai.md) — your key, your assistant and the server agent.

## Open questions

Questions for the product owner. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A redraft asked on the sheet waits until somebody presses **Write** on the release page. Should the sheet run it? | The person may think it is being written |  |
| Q2 | A request that waits for a person also holds back the automatic writing of that part. Should the server agent still write after a fix? | A fix can wait unnoticed |  |
| Q3 | With AI off no **Redraft** shows, so an edited entry cannot be handed back to an assistant. Should it be possible? | Assistants work with AI off |  |
| Q4 | Switching *Close by evidence* makes the entry yours and clears its change mark. Should it? | Nobody may have reread the entry |  |
| Q5 | An edit past the first 200 characters of a linked page's excerpt marks nothing. Is that enough? | A tester can work from an old rule |  |
| Q6 | A carried issue starts the next release with no entry, edited ones included. Should it keep its entry? | A person's corrections are not carried |  |

## About this document

**Created:** 2026-12-23
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-020 · owner: product:doc-business-model · source: documenter @ e28afccf · models: DEC-004, ENT-005, ENT-006 · spec: 2026-12-20-area-packs-design, 2026-12-20-runbooks-and-runs-design, 2026-12-20-findings-design · audience: shareable -->
