# Releases: test a cut release

Record what you tested on each issue of a cut release, and see where the whole release stands.

> [!IMPORTANT]
> ~~Only a signed-in person records a result, on the release page.~~ → A signed-in person records results on the release page. Finishing a [runbook run](release-runs.md) records passed and not tested, never a failure.

## In short

- A Member records passed, failed or not tested on each issue of a cut release, with a note and files.
- A failed issue goes back to Working and stays in the release; once it is done again it reads ready to re-test.
- Each area, or part, reads To do, In test or Tested, and the page counts results overall, per audience, area and person.
- An issue marked must-test has to pass before its release can close.
- Recording again keeps every earlier result with its note and files.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Record, change and clear results, start testing an area, mark must-test, filter, copy keys and read why an issue failed. Their AI assistant can read, start testing, mark must-test and run a part. Managers and Company Admins can do all of it. |
| Managers | Also remove another person's file from a result. Company Admins can do the same. |
| Build pipelines | Mark an issue must-test and read the results on an issue, with a CI credential. They cannot read the release page. |

## How it fits together

- **Result** — what a tester, or a finished run, recorded on one issue of one release: passed, failed or not tested.
- **To test** — nothing is recorded, or the result was cleared.
- **Ready to re-test** — a failed issue that is done again.
- **Must test** — a mark on an issue: its release does not close until it passes.
- **Area state** — To do, In test or Tested, worked out from the results.

```mermaid
flowchart LR
  record["Member records a result"] -->|"Passed"| done["Issue is done"]
  record -->|"Failed"| working["Issue goes back to Working"]
  working -->|"Fix is done"| retest["Ready to re-test"]
  retest -->|"Record again"| record
  record -->|"Nothing left to test"| tested["Area reads Tested"]
```

## For Members

### Record a result

For each issue you test, while the release is cut, in production included.

**Where:** **Releases** › a cut release › an issue › **Record**

1. Under *Result*, choose **Passed**, **Failed** or **Not tested**, or take a run's with [**Use this result**](release-runs.md#settle-what-waits-for-your-check). On a done issue, the linked test cases can fill it with [**Use these results**](release-cases.md#fill-the-result-from-the-cases).
2. For passed or failed, choose **Screen checked**, **API only** or **Evidence only**. None is chosen for you.
3. Write a *Note*; failed and not tested need one. Paste, drop or pick screenshots, recordings or files into it.
4. Choose **Save**.

**What happens next**

- The row shows the result, what was checked (“Evidence” for evidence only), your name and the time, and the counts follow.
- **Failed** on a done issue moves it back to Working. It stays in this release, and its board card reads, for example, “Failed in Backend 2.4.0”.
- **Passed** on an issue that is not done moves it to Done, in this release.
- **Not tested** after a failure that moved the issue returns it to Done, if nothing changed its status since.
- If your workflow or the second-person rule refuses a move, the result is saved and the status stays. A failed row then reads “Still marked done”; nothing else says why.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Something is missing | **Save** is greyed out, with “Choose a result.”, “Choose Screen checked, API only or Evidence only.” or “Say why in the note.” | Fill it in |
| A file is still going up | “Waiting for the files.” | Wait for it |
| The note is too long | “The note is over 20,000 characters.” | Shorten it |
| Somebody else recorded while the panel was open | For example “Milo Tester recorded Failed while you were here.” and “What you typed is kept. Saving now replaces theirs.” | Read theirs, then save or close |
| The release was closed meanwhile | “Release 2.4.0 is closed, so its verdicts no longer change.” | Nothing more can be recorded |

**Example**

ACME-12 is done in Backend 2.4.0. You record failed with a note. It moves to Working and reads Failed. Its fix is merged and it is done again: the row reads “Fix merged, ready to re-test”. You record passed. It reads Passed, and the failure stays in its history.

### Change or clear a result

**Where:** **Releases** › a cut release › an issue › **Record**

1. Record a new result, or choose **Clear**.

**What happens next**

- A cleared issue reads To test.
- Clearing after a failure that moved the issue returns it to Done, if nothing changed its status since.
- Earlier results stay under *History* in the panel and on the issue's page.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Nothing is recorded, or it was cleared | **Clear** is greyed out | Nothing to clear |

### Remove a file from a result

**Where:** **Releases** › a cut release › an issue › **Record** › *History*

1. Choose **Remove** beside a file you attached, and confirm.

**What happens next**

- You see “File removed”. The result and its note stay.
- Once the release is closed, no file of its results can be removed.

### Start testing an area

**Where:** **Releases** › a cut release › an area › **Start testing**

1. Choose **Start testing** on an area or part that reads To do.

**What happens next**

- It reads In test, under every audience that lists it.
- If nobody owned it, you become its owner.
- Starting a [run](release-runs.md) of a part does this too.
- Starting is not undone.

> [!NOTE]
> An area whose owner has left the project cannot be started. Choose another owner, or *Nobody*, first.

### Mark an issue must-test

**Where:** **Releases** › a cut release › an issue › **Must test**, or **Work** › the issue › **Must test**

1. Tick **Must test**. Untick it to let the release close without a pass.

**What happens next**

- The release cannot close until the issue passes, and the page lists it under “Must test, not passed:”.
- A story is must-test when it or a task under it is; the row then reads “Must test: a task”.
- On a cut release only a signed-in person removes the mark.
- The project's audit trail records each change.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| An assistant or the command line removes it on a cut release | A refusal ending “only a signed-in person can do this, not an API token or an assistant. Do it in the web app.” | Untick it yourself |

### See where the release stands

**Where:** **Releases** › a cut release

1. Read the counts at the top and, for example, “Areas tested: 2 of 5”.
2. Read the counts beside each audience and area.
3. Under **By person**, read each owner's areas with their states and what is passed, failed and left. Choose a name to show only their issues.
4. To narrow the list, use *Area state*, *Result*, *Must test only* and *Owner*, where **Mine** shows your areas. *Result* also offers **Waiting for my check** and **Waiting**.

**What happens next**

- The filters stay in the page's address, so a link keeps them.
- On the release list, each cut or closed release shows passed, failed and left.
- A count such as “2 waiting for your check” shows what runs left for you.

**Example**

Backend 2.4.0 has 10 issues: 5 passed, 1 failed, 1 ready to re-test, 1 not tested and 2 to test. The release list shows “5 passed”, “1 failed” and “4 left”.

### Copy the passed or failed keys

**Where:** **Releases** › a cut release › **Copy passed** or **Copy failed**

1. Choose one.

**What happens next**

- You get every passed key, or every failed and ready-to-re-test key, of the whole release whatever is filtered, in number order with commas between.
- You see, for example, “Copied 3 keys”.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| No key fits | “No issue to copy” | Nothing to copy |
| The browser does not allow it | “The browser blocked the clipboard” | Allow it in the browser |

### See why an issue failed

For whoever fixes it.

**Where:** **Work** › **Board** › the card, then the issue › **Testing**

1. Find the card that reads “Failed in Backend 2.4.0” and open the issue.
2. Under **Testing**, read the newest result of each release with its note and files. Choose **History · 2**, for example, for earlier ones.

**What happens next**

- The card keeps the mark until the issue is done again, also after it is carried to the next release.
- Its stack and release cannot be changed while it is in a cut release.
- A fix that waits reads on the release row, for example, “Fix merged, waiting for a second person”.
- Your assistant, asked what it needs to work the issue, is told the failure with its note and files.
- A result that names a run shows that run's results and files; one recorded from a [finding](release-findings.md) links to it.

### Read results from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Read a cut release: each issue shows where it stands, the result, who and when, and the start of the note.
2. Ask for only the passed or the failed keys.
3. Start testing an area, or set the must-test mark.

```text
tcms release show Backend 2.4.0
tcms release show Backend 2.4.0 --failed-keys
tcms release area Backend 2.4.0 --area Checkout --part 1 --start
tcms issue edit ACME-12 --must-test
tcms issue context ACME-12
```

**What happens next**

- Your assistant gets the whole release's counts and both key lists, and the issues in pages of 25.
- ~~It cannot record or clear a result.~~ → It records one only by finishing a [run](release-runs.md), and cannot clear one.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Keys asked of an open release | “Backend 2.5.0 is open and has not been tested. Name a cut or closed version.” | Name a cut release |

## For Managers

### Remove another person's file

**Where:** **Releases** › a cut release › an issue › **Record** › *History*

1. Choose **Remove** beside the file, and confirm.

**What happens next**

- The same applies as for *Remove a file from a result*.

## For build pipelines

### Mark and read from a pipeline

**Where:** the pipeline's own steps, with the command-line tool

1. Set the must-test mark when you create or edit an issue.
2. Read an issue with the machine-readable option to get its results.

**What happens next**

- A pipeline cannot remove the mark on an issue of a cut release.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Which issues get a result | Every issue the release tests: a story with its tasks as one; a task whose story is not in the release on its own | *Record a result* | no — fixed in the system |
| Who records and clears | A signed-in Member, Manager or Company Admin, on any issue, whoever owns its area; a finished run also records passed and not tested | *Record a result* | no — fixed in the system |
| When | While the release is cut, in production included; never while it is open or closed | *Record a result* | no — fixed in the system |
| What was checked | Screen, API only or evidence only, for passed and failed; evidence only closes tooling or test work without saying an API was called | *Record a result* | no — fixed in the system |
| Note | Needed for failed and not tested; at most 20,000 characters | *Record a result* | no — fixed in the system |
| Largest file | 100 MB | *Record a result* | by a deployment setting |
| Removing a file | Whoever attached it, or a Manager, until the release closes | *Remove a file from a result* | no — fixed in the system |
| A pass | Stays passed when the issue is later moved back to Working | *Record a result* | no — fixed in the system |
| A refused move | The result is kept and the status stays | *Record a result* | on **Settings** › **Workflow** |
| Start testing | Once for an area or part; not undone | *Start testing an area* | no — fixed in the system |
| Must test | Off unless set; a Member, assistant or pipeline sets it | *Mark an issue must-test* | on the issue |
| Removing must-test on a cut release | A signed-in person only | *Mark an issue must-test* | no — fixed in the system |
| Notices | Nobody is told about a failure | everywhere | no — fixed in the system |

## How it is calculated

### Where an issue stands

| Newest result in this release | The issue now | Reads |
|---|---|---|
| none, or cleared | any | To test |
| passed | any | Passed |
| not tested | any | Not tested |
| failed | not done, or done since before the failure | Failed |
| failed | became done after the failure | Ready to re-test |

### Where an area stands

```text
Area state = Tested, when no issue of it is To test or Ready to re-test
             otherwise In test, when testing was started or any issue has a result
             otherwise To do
Left = To test + Ready to re-test + Not tested
```

Where: each part of a split area has its own state. Failed and not tested count towards Tested.

### What a result does to the status

```text
Failed, on a done issue = the issue goes to Working
Passed, on an issue not done = the issue goes to Done
Not tested or cleared = back to Done, when a failure moved it and nothing has since
```

## See also

- [Releases: put a release into production and close it](release-shipping.md) — what follows testing.
- [Releases: cut a release and share out its testing](release-testing.md) — cutting, owners and parts.
- [Releases: what to check in each area](release-packs.md) — the sheet and the prompt for testers.
- [Releases: runs of a part](release-runs.md) — what an assistant ran and what waits.
- [Releases: findings from testing](release-findings.md) — a failure recorded from what a run found.
- [Pull requests: cards follow the code](pull-requests.md) — how a merged fix finishes an issue.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A passed issue moved back to Working still reads Passed. Should it read To test? | The release counts it as tested |  |
| Q2 | When a status move is refused, nothing says why. Should the page say? | A tester sees a result and an unchanged card |  |
| Q3 | A pipeline reads results issue by issue, never for a whole release. Is that enough? | A delivery step may want to know what failed |  |
| Q4 | A mark set while an issue is created leaves no record of its own. Should it? | Later changes of the mark are recorded |  |
| Q5 | The issue's page does not say who set or removed the mark. Should it? | Removing it lets a release close |  |

## About this document

**Created:** 2026-12-22
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-018 · owner: product:doc-business-model · source: documenter @ e28afccf · models: ENT-007, DEC-007 · spec: 2026-12-20-test-and-close-a-release-design, 2026-12-20-area-packs-design, 2026-12-20-runbooks-and-runs-design, 2026-12-20-test-cases-by-area-design, 2026-12-20-findings-design · audience: shareable -->
