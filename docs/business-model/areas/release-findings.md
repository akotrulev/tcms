# Releases: findings from testing

Keep what a test run found in the cut release, check it, and turn it into the right thing with one confirmation.

> [!IMPORTANT]
> A finding becomes a bug, a failed result or a comment on an issue only when a signed-in person confirms it. An assistant records and completes findings and adds notes, and decides nothing.

## In short

- A report with parts missing is kept, reads **Not complete**, and cannot be verified.
- **Verify and log** turns it into a new bug, a failed result on the bug it was found in, or a comment on an open issue.
- Where nothing written decides what was expected, the finding is a question that a person rules.
- Findings still to verify never stop a release from closing.
- A finding is numbered within its release.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Record, complete, verify, rule and close findings, themselves or through their assistant. Managers and Company Admins can do the same, and remove files others attached. |

Build pipelines and the product's own assistants write nothing about findings.

## How it fits together

- **Kind** — **Bug** when something written decides what was expected, **Question** when nothing does.
- **Found in** — the release issue whose test found it. A finding may have none.
- **Fix side** — the stack the fix lies on, or **Not sure**.
- **Owner** — who is to check it: whoever recorded it, until a person assigns somebody else.

```mermaid
stateDiagram-v2
  state "To verify" as verify
  state "Logged" as logged
  state "Closed" as closed
  [*] --> verify: recorded
  verify --> logged: Verify and log
  verify --> closed: Close
  closed --> verify: Reopen
  logged --> verify: Reopen
```

## For Members

### See what a release found

**Where:** **Releases** › a cut release › **Findings**

1. Read the count on the release page, for example “2 findings to verify”, and the findings listed under each issue row.
2. Choose **Findings**. The list opens on **To verify**.
3. Filter by **Status**, **Kind**, **Owner**, **Area** or **Stack**, which is the fix side.
4. Choose a finding to open it.

**What happens next**

- If the release has none, you see “Nothing found yet”; if the filters hide them all, “Nothing matches”.
- An issue's page lists under **Found in this issue** what was found in it.

### Write a finding from a failed result

For a failed test of a [run](release-runs.md), while the release is not closed.

**Where:** **Releases** › a cut release › a run › **Write finding**

1. Choose **Write finding** on the failed result.
2. Check what is filled in.
3. Add *Steps*, *Account* and, for a bug, *Expected result* and *Decided by*.
4. Attach files, or say in *Why there is no file*.
5. Choose **Save finding**.

**What happens next**

- It gets the next number of the release and reads **To verify**, with you as owner.
- It cites the test result, so the result's files show as its own.
- The title, *What happened*, *Environment* and *Build* come from the test and run.
- *Found in* is the first issue the test carries.

> [!NOTE]
> Never write a password, PIN or token. *Account* takes the test user and record ids, or “no sign-in”.

### Complete or change a report

While the finding reads **To verify**.

**Where:** **Releases** › a cut release › **Findings** › a finding › **Edit**

1. Choose **Edit**, change any part or add files, and choose **Save**.

**What happens next**

- **Not complete** lists what is still missing, until nothing is.
- Turning a question into a bug needs *Expected result* and *Decided by*, and counts as ruling it.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody else changed it first | “Somebody else changed this finding”, their values, and yours kept | Compare, then **Save** again |
| *Found in* left the release | “A finding is found in an issue of the release whose test found it. Choose one of them, or leave it out.” | Choose another issue |

### Add a note or pass it on

**Where:** **Releases** › a cut release › **Findings** › a finding

1. To assign it, choose a name in **Owner**, or **Nobody**.
2. To add a note, write in *Note*. Choose a run in *Seen again in* when a later run saw it again.
3. Choose **Add note**.

**What happens next**

- A note is added in any state and is never edited or removed.
- *Seen again in* offers later runs of the same part.

### Log it as a new bug

When you have checked the finding yourself and nothing open describes it.

**Where:** **Releases** › a cut release › **Findings** › a finding › **Verify and log**

1. Choose **Verify and log**, and read *Similar*.
2. Keep **New bug**.
3. Check *Title*, *Priority*, *Stack* and *Area* — see *What the new bug starts with*.
4. Choose **Log new bug**.
5. Choose **Record a verdict on** the found-in issue when that issue fails too, or **Done**.

**What happens next**

- A bug is created whose description is the report, with its files.
- The finding reads **Logged**, with your name and the time.
- The bug's page shows it under **Found by testing**; the found-in issue's page shows it too.
- No result is recorded on the found-in issue until you record one.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Parts are missing | “The report is not complete: Account. Close this and complete it first.” (your parts) | **Edit** the report |
| Somebody else logged it first | “This finding is no longer to verify: it is logged as ACME-31.” | Open that issue |
| Somebody changed it meanwhile | “Somebody else changed this finding” | Read their change, then confirm again |

**Example**

Finding 1 of Backend 2.4.0 is *High*, found in ACME-12, with no fix side. ACME-12 is on Backend, in Checkout. The bug starts with priority High, stack Backend and area Checkout. It goes under ACME-12's epic.

### Record that the found-in bug still fails

When the found-in issue is itself a bug this release tests, and its own expected result still fails.

**Where:** **Releases** › a cut release › **Findings** › a finding › **Verify and log**

1. Choose **Verify and log**.
2. Choose the “still fails” option, for example “ACME-14 still fails”. It is chosen already when the report says so.
3. Choose **Screen checked** or **API only**.
4. Choose the button, for example “Record ACME-14 as failed”.

**What happens next**

- A failed result is recorded on that bug, with the finding's number, title and what happened.
- It [sends a done bug back to Working](release-verdicts.md#record-a-result). No second bug is made.
- The result links to the finding, and the bug lists the finding's files.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Not a counted bug of this release | “Only a finding found in a bug this release holds for testing can fail it. Log it as a new bug or as already known.” | Choose another option |
| Somebody else recorded a result | “Somebody else recorded or cleared it since you read it, so nothing was saved. Read the issue again, then save.” | Read it, then confirm |

### Link a finding to an issue already open

**Where:** **Releases** › a cut release › **Findings** › a finding › **Verify and log**

1. Choose **Verify and log**, then **Already known**.
2. Pick one of the similar issues, or use *Search issues*.
3. Choose the button, for example “Add to ACME-20”.

**What happens next**

- The issue gets a comment: “Seen again by testing in Backend 2.4.0 (finding 3).” and the report.
- The issue lists the finding's files. Its status and results do not change.
- No new issue is made.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The issue is done or an epic | “Choose an open issue, not an epic and not a finished one, or log the finding as a new bug.” | Log a new bug |

### Rule a question

**Where:** **Releases** › a cut release › **Findings** › a question

1. To call it a bug, choose **It is a bug**, write *Expected result* and *Decided by*, and choose **Save ruling**.
2. Otherwise choose **Not a bug**, write the *Reason* and choose **Close finding**.

**What happens next**

- Ruled a bug, it reads “Ruled a bug by” your name, and is then verified like any other.
- Ruled not a bug, it reads **Closed**.
- Either ruling is posted as a comment on the found-in issue, when it has one.

### Close or reopen a finding

**Where:** **Releases** › a cut release › **Findings** › a finding › **Close**

1. Choose **Close**.
2. In *Close as*, choose **Not a bug** (bugs), **Cannot reproduce** or **Duplicate**.
3. Write a note, or pick the finding it repeats in *Duplicate of*.
4. Choose **Close finding**.

**What happens next**

- It reads **Closed**, with your name. Nothing is deleted, and it can be reopened with **Reopen**.
- Closing a bug as not a bug posts no comment on the found-in issue.
- A logged finding can be reopened if it was **Already known**, or its issue was deleted.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The chosen finding is itself a duplicate | “Name another finding of this project that is not itself closed as a duplicate.” | Pick the original |

### Remove a file from a finding

**Where:** **Releases** › a cut release › **Findings** › a finding › **Remove**

1. Choose **Remove** beside a file you attached, and confirm. A Manager can remove anyone's.

**What happens next**

- The file is deleted for everyone.
- A logged finding's files, a cited test result's files and a closed release's files stay.
- A logged issue's page still offers **Remove** on such a file, and choosing it is refused: “A logged finding keeps its files: the issue shows them.”

### Have your assistant record findings

**Where:** **Releases** › a cut release › an area or part › **Copy prompt**

1. Paste the prompt into your own AI assistant and let it [run the part](release-runs.md#have-your-assistant-run-a-part).
2. When it finishes, open the findings it names and verify them.

**What happens next**

- The assistant is told to read the release's findings and the area's closed ones first.
- What is already there gets a “seen again” note, not a second finding.
- It records one finding for each failed test, known problem that showed and other fault, or a question.
- It is told never to verify, log, rule or close, and to say how many findings there are and where.
- A stack's own [test procedure](stacks-setup.md#set-a-stacks-test-procedure) does not remove this.

### Record findings from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. List or read findings, record one for a run, replace a report by its number, or add a note.

```text
tcms release findings Backend 2.4.0 --status open
tcms release finding Backend 2.4.0 3
tcms release finding-save Backend 2.4.0 --run RUN --report-file report --file shot.png
tcms release finding-save Backend 2.4.0 3 --report-file report
tcms release finding-note Backend 2.4.0 3 --body "Seen again" --run RUN
```

**What happens next**

- A part left out of a replacement is cleared; severity stays.
- Your assistant records and changes findings only on runs you started. It can add a note to any.
- A hosted assistant gets a one-time link to upload a file.
- There is no command or assistant action that verifies, rules, closes, reopens or assigns.

### Read the report behind an issue

For the developer, or their assistant, working on an issue that came from a finding.

**Where:** an issue's page › **Found by testing**

1. On a bug logged from a finding, read the description, which is the report, and open a finding for its notes.

**What happens next**

- The issue lists the finding's files.
- For a bug failed by a finding, your assistant's task summary gives only the finding's number, title and what happened. The findings commands give the full report.

## What happens automatically

### A release is closed

**When:** a Member closes the release.

**What people notice**

- The close window says, for example, “2 findings still to verify”, with **Show findings**. It never stops the close.
- Findings can still be completed, ruled, closed and logged as a new bug or an already-known one.
- No new finding is recorded, no failed result is recorded, and no file is removed.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who reads findings | A Member, Manager or Company Admin, and their assistant | everywhere | no |
| An assistant's reach | Records, changes and removes files only on runs its person started; notes on any | *Record findings from the command line or your assistant* | no |
| Who decides | Only a signed-in person verifies, rules, closes, reopens, assigns and changes the kind | everywhere | no |
| Which releases take findings | Cut ones, in production included; never closed | *Write a finding from a failed result* | no |
| Text lengths | Title 200; steps and what happened 10,000 each; expected result 4,000; decided by 2,000; environment 60; build 100; account and why there is no file 500; note 10,000; close note 2,000 | *Complete or change a report* | no |
| Files | 20 a finding, 100 MB each, plus those of the cited result | *Complete or change a report* | the size by a deployment setting |
| Removing a file | Whoever attached it, or a Manager; never once logged or once the release closes | *Remove a file from a finding* | no |
| Already known | An open issue of the project, not an epic | *Link a finding to an issue already open* | no |
| Still fails | Only on a bug the release tests, while not closed | *Record that the found-in bug still fails* | no |
| Severity | Starts at Medium | *Complete or change a report* | on each finding |

## How it is calculated

### When a report is complete

```text
Complete = steps, what happened, environment, build and account,
           and a file or a reason for none,
           and, for a bug, the expected result and what decides it
```

Where: a file of the cited result counts. A blank part is missing.

### What the new bug starts with

```text
Priority    = the finding's severity
Stack       = the fix side, else the found-in issue's stack
Area        = the found-in issue's area, else the run's
Parent      = the found-in issue's epic
Description = steps, expected result and source, what happened,
              environment with build and account, files,
              "Found while testing <key> in <stack> <version>"
```

Where: you can change the title, priority, stack and area. The bug has no assignee or release and is not must-test.

### What shows as similar

```text
Similar issues   = up to 5, open: logged from findings of the same found-in issue,
                   then the one the report names, then titles sharing a word
Similar findings = up to 5 others still to verify, found in the same issue
```

Where: a shared word has at least three letters or digits, and epics are left out of title matches. Nothing is preselected.

## Good to know

### Can I write a finding without a failed result?

From the web app, only from a failed result. The command line and your assistant record one against any run.

### Does logging a finding fail the issue it was found in?

No, except when you choose “still fails”. Record a result yourself when the fault fails that issue.

## See also

- [Releases: runs of a part](release-runs.md) — the runs findings come from.
- [Releases: test a cut release](release-verdicts.md) — recording a result.
- [Releases: put a release into production and close it](release-shipping.md) — closing.

## Open questions

Questions for the product owner. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Open findings never stop a close. Should one of severity Critical? | A release can ship with a serious finding nobody checked |  |
| Q2 | The findings list has no filter by found-in issue. Should it? | Testers look for one issue's findings |  |
| Q3 | After a close a file can be added to an open finding, but none removed. Is that intended? | Evidence can grow after release |  |
| Q4 | Closing a bug as not a bug posts no comment, while ruling a question does. Should it? | The next tester may not learn the ruling |  |
| Q5 | A failed result for several issues fills only the first as *Found in*. Should the person be asked? | The wrong issue may be named |  |
| Q6 | A “still fails” result names the finding's run only when that run reported on the bug. Should it always? | The run's evidence is then missing from the result |  |
| Q7 | No message goes to a new owner. Should one? | A passed-on finding can sit unseen |  |

## About this document

**Created:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-025 · owner: product:doc-business-model · source: documenter @ e28afccf · models: ENT-011, DEC-009 · spec: 2026-12-20-findings-design · audience: shareable -->
