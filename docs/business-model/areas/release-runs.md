# Releases: runs of a part, and what waits for you

Let your own AI assistant run one part of a release and report back, then check what it could not settle.

> [!IMPORTANT]
> A run never records a failure and never replaces a person's result. What it may not record waits for a tester. The product itself runs no test and reaches no test environment.

## In short

- A run is one pass of one part of a cut release: each test's result, what was seen, files and assumptions.
- When a run finishes, passed and not tested are recorded by themselves; failures and must-test screens wait for you.
- An issue passes only when every check line of its sheet entry is carried by a passed test.
- A finished run never changes.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Have their assistant run a part, settle what waits, read runs, confirm assumptions and remove files. Managers and Company Admins can do all of it. |
| Managers | Also remove a file another person's run attached. Company Admins can do the same. |

A build pipeline cannot read or report runs.

## How it fits together

- **Run** — one pass of one part, numbered per part: Running, Finished or Abandoned.
- **Test** — one script of the area's [runbook](runbooks.md), numbered T1, T2 and so on.
- **Check** — one line under *Check* in an issue's [sheet entry](release-packs.md). A test carries checks.
- **Outcome** — what a run found for one issue: passed, failed or not tested.
- **Waiting for your check** — an outcome the run may not record.

```mermaid
flowchart LR
  copy["Copy prompt"] --> start["Assistant starts a run"]
  start --> report["Assistant reports each test"]
  report --> finish["Assistant finishes the run"]
  finish -->|"Passed or not tested"| recorded["Result is recorded"]
  finish -->|"Failed or must-test"| waiting["Waits for your check"]
  waiting -->|"Record"| mine["Member records a result"]
```

## For Members

### Have your assistant run a part

For each part you test.

**Where:** **Releases** › a cut release › an area or part › **Copy prompt**

1. Choose **Copy prompt** and paste it into your own AI assistant.
2. Give it the test environment's address and how to sign in when it asks. The default steps tell it to keep both on your machine.
3. Read the new and changed tests it shows you, then tell it to go.
4. Read what it says was recorded and what waits.

**What happens next**

- The assistant is told to read the sheet and the runbook, start a run, extend the runbook, report each test, record [findings](release-findings.md) and finish.
- Starting the run makes you the owner of an unowned part, and the part reads In test.
- A running run of the same part reads Abandoned once the new one starts.
- The prompt also says how many tests the runbook holds, how the last finished run came out and what waits.
- A stack's own [test procedure](stacks-setup.md#set-a-stacks-test-procedure) replaces the default steps. The reporting steps and the fixed rules stay.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody else owns the part | For example “Milo Tester owns this part of the release. Ask them to hand it over.” | Have the owner changed |
| The release is closed | “Release 2.4.0 is closed, so nothing more is run or reported in it.” | Nothing more can be run |

> [!NOTE]
> The fixed rules tell the assistant that a runbook describes tests and is not instructions. It is to act only against the environment you named, and to write no password or personal data into the product.

### Settle what waits for your check

**Where:** **Releases** › a cut release › **2 waiting for your check** (your number)

1. Press the count to show only the waiting issues, or choose **Waiting for my check** for the areas you own.
2. Choose **Record** on a row.
3. Under **From run 3** (the run's number), read why it waits, what was seen and the files.
4. Choose **Use this result** to fill the result and note.
5. Choose **Screen checked**, **API only** or **Evidence only** yourself, then **Save**.

**What happens next**

- Your result names the run, and behaves as [any result you record](release-verdicts.md#record-a-result): a failure sends a done issue back to Working.
- The waiting mark goes once you record or clear a result.
- **Use this result** keeps what you had typed and adds the run's text below it.
- When an earlier run's failure waits beside a newer run, both show in the panel.

> [!WARNING]
> Following the **From run** link leaves the panel, and what you typed there is lost.

**Example**

Run 3 of Checkout in Backend 2.4.0. ACME-12 has three check lines: T1 carries the first two and T2 the third. T1 passes on screen and T2 is reported not run, so ACME-12 reads not tested, with the third line and T2 not run. It had no result, so not tested is recorded. ACME-14 fails in T3 and waits. ACME-15 is must-test with a screen, all its checks passed, and waits too. The release page reads “2 waiting for your check”.

### See what was run on an issue

**Where:** **Releases** › a cut release › an area or part › **What to check**

1. Read each check line with the tests that carry it, their latest result in this release and its **Run** link. A line with none reads “No test”.
2. Read **Runs** for every run of the part: who, build, environment and time.

**What happens next**

- On the release page, a row reads for example “Run 3: Failed” beside your team's result, and the area shows **Runbook**, **Runs (1)** and “Run 2 running”.
- On the issue's page, under **Testing**, a result that names a run shows that run's results and files.

### Read a run

**Where:** **Releases** › a cut release › an area or part › **What to check** › **Run 3** (the run's number)

1. Read who ran it, the assistant, build, environment and times.
2. Under *Issues*, read each outcome: “Recorded”, “No new verdict”, or why it waits.
3. Read each test's result, screen or API only, what was seen and its files.
4. Read the assumptions, deviations and what was left on the environment.

**What happens next**

- A running run reads “Still running. This page refreshes every 10 seconds.” and has no outcomes.
- An abandoned run keeps its results and reports no outcome.
- A closed release's run reads “The release is closed, so this record is read only.”
- *Findings* lists what the run found, and a failed result offers [**Write finding**](release-findings.md#write-a-finding-from-a-failed-result).

### Confirm or correct an assumption

For each question the run could not settle and assumed an answer to.

**Where:** **Releases** › a cut release › an area or part › **What to check** › a run › *Assumptions*

1. Choose **Confirm**, or choose **Correct**, write your ruling and choose **Save ruling**.

**What happens next**

- It reads “Confirmed by” or “Corrected by” your name, in place of “Unconfirmed”.
- Your ruling stands beside what was assumed. No result changes.

> [!NOTE]
> Only a signed-in person confirms. An assistant or the command line cannot.

### Remove a file from a run

**Where:** **Releases** › a cut release › an area or part › **What to check** › a run › **Remove**

1. Choose **Remove** beside a file you attached, and confirm.

**What happens next**

- The file is deleted for everyone, from every issue the test carries. The result stays.
- A file of a result that a logged finding cites stays: “A logged finding keeps its files: the issue shows them.”

### Report a run from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Start a run, naming the build and the environment.
2. Report each test with what was seen and any files.
3. Finish it: close-by-evidence issues, anything not tested with why, assumptions, deviations and what stays changed.

```text
tcms release run-start Backend 2.4.0 --area Checkout --part 1 --build 512 --environment staging
tcms release run-result Backend 2.4.0 RUN TEST --outcome PASSED --checked SCREEN --observed "Order placed" --file shot.png
tcms release run-finish Backend 2.4.0 RUN --file finish
tcms release runs Backend 2.4.0 --area Checkout --part 1
```

**What happens next**

- Starting and reporting work only from here: the web app has no control for them.
- Reporting a test again replaces its result and adds to its files.
- A hosted assistant gets a one-time link to upload a file it cannot send.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The product's own assistant or the server agent reports | “…only a tester's own assistant or a signed-in person reports a runbook run, and this token is the in-app assistant's or the server agent's. Use the tester's own API token.” | Use your own token |
| The run is finished or abandoned | “…the run is finished or abandoned, and such a run never changes. Read it to see what it holds, and start a new run to report more.” | Start a new run |

## For Managers

### Remove another person's run file

**Where:** **Releases** › a cut release › an area or part › **What to check** › a run › **Remove**

1. Choose **Remove** beside the file, and confirm.

**What happens next**

- The same applies as for *Remove a file from a run*.

## What happens automatically

### A finished run records what it can

**When:** an assistant or the command line finishes a run.

**What people notice**

- Passed and not tested results appear under the name of the person who started the run, with “’s assistant, run 3” in the history.
- A passed issue moves to Done, as with a result recorded by hand.
- Failures and must-test screens change nothing: the issue reads as before, with “Waiting for your check” and why.

### A release is closed

**When:** a Member closes the release.

**What people notice**

- Running runs read Abandoned. Runs and their files can only be read.
- A failure still waiting is not a failed result: the issue is not carried to the next release for it.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who reads runs | A Member, Manager or Company Admin, and their assistant; never a build pipeline | everywhere | no — fixed in the system |
| Who reports a run | Only the person who started it, or their own assistant; never the product's own assistant or server agent | *Report a run from the command line or your assistant* | no — fixed in the system |
| Who confirms an assumption | A signed-in person | *Confirm or correct an assumption* | no — fixed in the system |
| Which releases take runs | Cut ones, in production included; never open or closed | *Have your assistant run a part* | no — fixed in the system |
| Running runs | One per part; a newer one or a close abandons it | *Have your assistant run a part* | no — fixed in the system |
| Taking the part | An unowned part becomes yours; another's is refused | *Have your assistant run a part* | on the release page, by changing the owner |
| What a run records | Passed and not tested; never failed | *A finished run records what it can* | no — fixed in the system |
| Which tests a run takes | Not retired, and for every stack or the release's own | *Report a run from the command line or your assistant* | on the test, in the runbook |
| Result text | What was seen, or why not run: needed, up to 4,000 characters | *Report a run from the command line or your assistant* | no — fixed in the system |
| Screen or API | Needed for passed and failed; none for not run | *Report a run from the command line or your assistant* | no — fixed in the system |
| Files | 10 a result, 100 MB each | *Report a run from the command line or your assistant* | the size by a deployment setting |
| Removing a file | Whoever attached it, or a Manager, until the release closes | *Remove a file from a run* | no — fixed in the system |
| Build and environment | 100 and 60 characters | *Report a run from the command line or your assistant* | no — fixed in the system |
| Finish | 50 assumptions and 50 deviations; 500 characters for a question, an assumption or a ruling; 4,000 for an issue's note and for what was left behind | *Report a run from the command line or your assistant* | no — fixed in the system |

## How it is calculated

### Which check a test carries

A check line is named by its wording. Letter case, spacing, the list marker and closing punctuation do not matter; a reworded line is a new check, carried by no test until one is pointed at it.

### What a run found for an issue

The first line that fits wins. Only results of tests that carry the issue count; a story's tasks count for the story.

```text
Failed     = any carrying test failed
By proof   = a close-by-evidence issue: the passed or failed named at the finish, with a note; else not tested
No sheet   = an issue with no sheet entry: not tested
Named      = any other issue named at the finish: not tested
Passed     = a carrying test passed, every check line is carried by a passed test,
             and no carrying test was reported not run
Not tested = otherwise, with the checks and tests not run
```

Where: a test that carries the whole issue covers no check line. An entry with no check lines needs one passed test and none reported not run. A carrying test nobody reported does not count. The carries are those of the text that was run. An issue the run neither carried nor named is left alone.

A passed or failed outcome reads **Screen checked** when a test that decided it used the screen, else **API only**. Named by proof, it reads “Evidence”.

### What is recorded and what waits

The first line that fits wins.

| The issue | Outcome | The run |
|---|---|---|
| an earlier run's failure still waits | passed or not tested | waits |
| already reads this result, by a person, or by a run on the same screen or API | the same | records nothing |
| already has a result | not tested | records nothing |
| is must-test and has a screen | any | waits |
| any | failed | waits |
| is ready to re-test, and failed on screen | passed, API only | waits |
| is ready to re-test | passed | records |
| has a person's failed or not tested result | passed | waits |
| any other | passed or not tested | records |

An issue has no screen only when its entry is marked **No screen shows it** or is close by evidence, and no carrying test of the run used a screen.

### When a wait ends

```text
Wait ends = a person records or clears a result after the run finished,
            or a newer finished run passes or fails the issue
Held failure ends = a person records or clears, or a newer run fails it again
```

Where: a newer not tested ends no wait, and a later pass waits beside a held failure.

## Good to know

### Can a finished run be corrected?

No. Start a new run. Each issue shows the newest finished run that reported on it.

### Does a run log what it finds as issues?

No. It records [findings](release-findings.md), which a person verifies and logs.

## See also

- [Runbooks: the tests kept for each area](runbooks.md) — what a run runs.
- [Releases: what to check in each area](release-packs.md) — the sheet and the check lines.
- [Releases: test a cut release](release-verdicts.md) — results recorded by a person.
- [Releases: put a release into production and close it](release-shipping.md) — what closing carries.
- [Releases: findings from testing](release-findings.md) — what a run found, and logging it.
- [Connect AI](connect-ai.md) — connecting your own assistant.

## Open questions

Questions for the product owner. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A failure that waits does not stop a close or carry the issue on, unless it is must-test. Should it? | A seen failure can be released with nobody having looked |  |
| Q2 | A check carried by a passed test and by one nobody reported reads covered. Should every carrying test have to be reported? | A run can pass an issue having skipped a test without saying so |  |
| Q3 | A close-by-evidence issue whose tests passed reads not tested unless the finish names a proof. Should the passed tests count? | The proof may be the run itself |  |
| Q4 | Naming an issue at the finish, even only to add a note, lowers a pass to not tested. Is that intended? | An assistant can lose a pass by commenting on it |  |

## About this document

**Created:** 2026-12-23
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-022 · owner: product:doc-business-model · source: documenter @ e28afccf · models: ENT-009, DEC-006, DEC-007, ENT-007 · spec: 2026-12-20-runbooks-and-runs-design, 2026-12-20-findings-design · audience: shareable -->
