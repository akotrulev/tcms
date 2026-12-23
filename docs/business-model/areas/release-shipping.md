# Releases: put a release into production and close it

Mark a tested release as in production, record its smoke test, and close it, carrying what still fails to the next release.

> [!IMPORTANT]
> Closing is final. A closed release is never reopened, and only its findings can still be worked.

## In short

- A Member marks a cut release as in production after seeing what has not passed, and can undo that until the release closes.
- One smoke test, passed or failed, is recorded for the release in production.
- A release closes only in production, with a passed smoke test and every must-test issue passed.
- At closing, failed and ready-to-re-test issues move to the stack's next release; untested ones stay.
- A need that would be left behind is named, and the step goes on only after you say so.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Mark production, record the smoke test, undo, close, and read a closed release. Managers and Company Admins can do all of it. |
| Managers | Also remove another person's file from a smoke test. Company Admins can do the same. |

No AI assistant, command line or build pipeline takes any of these steps.

## How it fits together

- **In production** — a cut release somebody marked as deployed there. The product deploys nothing; it records what happened.
- **Smoke test** — a check that the production deployment works.
- **Closed** — the release is history.
- **Carried over** — an issue closing moves to the next release because it has not passed after failing.

```mermaid
flowchart LR
  cut["Cut release"] -->|"Mark in production"| prod["In production"]
  prod -->|"Undo production"| cut
  prod -->|"Record smoke test"| smoke["Smoke test passed"]
  smoke -->|"Close release"| closed["Closed release"]
  closed -->|"Failed issues move"| next["Next release"]
```

## For Members

### Mark a release in production

For a cut release that has been deployed.

**Where:** **Releases** › a cut release › **Mark in production**

1. Read **Not passed**: the issues grouped as Failed, Ready to re-test, Not tested and To test.
2. Read **Needs left behind**, if shown. Choose **Mark Backend 2.5.0 in production too**, or tick **Go on without them**.
3. Choose **Mark in production**.

**What happens next**

- The release and the release list read **In production**, and the header says since when and who marked it.
- Releases taken together are all marked, or none.
- Results can still be recorded and changed.
- Testing results never stop the mark.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody recorded a result, so other issues have not passed | “Backend 2.4.0: The issues that have not passed differ from those you were shown, so nothing was done. Read the list again.” | Read the list again, then confirm |
| A need appeared since you opened the window | “Nothing was done. These needs are unmet and not acknowledged: ACME-20 needs ACME-7. Take the needed issue's release too, or acknowledge the need.” | Tick **Go on without them** again, or add the release |
| Somebody else marked it first | “Already marked in production” | Close the window |
| The other release is not ready | “Backend 2.5.0 cannot be marked in production.” | Go on without it, or mark later |

### Record the smoke test

**Where:** **Releases** › a release in production › **Record smoke test**

1. Choose **Passed** or **Failed**.
2. Write a note; failed needs one. Paste, drop or pick files into it.
3. Choose **Save**.

**What happens next**

- The page reads, for example, “Smoke test: Passed by Milo Tester” with the time.
- Recording again replaces it, and the history keeps each one.
- A failed smoke test stops the close.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Something is missing | **Save** is greyed out, with “Choose a result.” or “Say why in the note.” | Fill it in |
| Somebody else recorded meanwhile | For example “Milo Tester recorded Failed while you were here.” | Read theirs, then save or close |
| The mark was undone meanwhile | “Mark it as in production first: the smoke test and the close come after.” | Mark it again |

### Undo the production mark

**Where:** **Releases** › a release in production › **Undo production**

1. Choose **Undo production**.
2. Read “The release goes back to Cut, and its smoke test is discarded.”, then confirm with **Undo production**.

**What happens next**

- The release reads **Cut** again. Test results stay.
- The smoke test no longer counts, though the history keeps it. After marking again, record a new one.

### Close the release

For a release in production whose testing is finished.

**Where:** **Releases** › a release in production › **Close release**

1. Read **Stops closing**, if shown.
2. Read **Not passed**: each issue says “moves to Backend 2.5.0” or “stays, unverified”. [Findings still to verify](release-findings.md#a-release-is-closed) are counted and never stop the close.
3. For needs left behind, choose **Close Backend 2.5.0 too**, or tick **Go on without them**.
4. Choose **Close release**, or **Close releases**.

**What happens next**

- The release reads **Closed**, by whom and when, and nothing on it but its findings can be changed.
- Failed and ready-to-re-test issues move with their tasks to the stack's open release: in it when done, only targeting it when not.
- To test and not tested issues stay, recorded as never verified; a [run's](release-runs.md) unrecorded failure carries nothing.
- A carried issue has no result in its new release and is tested after that release is cut.
- Once a stack has no cut release left, it can be archived.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A condition is not met | Under **Stops closing**: “Not marked in production”, “No smoke test is recorded”, “The smoke test failed” or “Must test, not passed” with the keys; the close button is greyed out | Meet it, or remove a must-test mark |
| Which issues have not passed changed | “Backend 2.4.0: The issues that have not passed differ from those you were shown, so nothing was done. Read the list again.” | Read the list again, then confirm |
| A need appeared since you opened the window | “Nothing was done. These needs are unmet and not acknowledged: ACME-20 needs ACME-7. Take the needed issue's release too, or acknowledge the need.” | Tick again, or add the release |
| The other release is not ready | “Backend 2.5.0 is not ready to close.” | Go on without it, or close later |

> [!WARNING]
> There is no way back from closing.

**Example**

Backend 2.4.0 has STK-1 passed, STK-2 failed and in Working, STK-3 ready to re-test, STK-4 to test and STK-5 not tested. You close it while 2.5.0 is open.

| Issue | Where it ends |
|---|---|
| STK-2 | 2.5.0, targeting it |
| STK-3 | 2.5.0, in it |
| STK-1, STK-4, STK-5 | 2.4.0 |

Closed 2.4.0 then counts 1 passed, 0 failed and 2 left, and lists STK-2 and STK-3 as carried.

### Read a closed release

**Where:** **Releases** › a closed release

1. Read the header, for example “closed by Milo Tester” with the date, then who cut it.
2. Read the counts, the smoke test and the issues. There are no action buttons, but a row's case count opens its [test cases](release-cases.md#see-how-the-cases-did-in-a-release).
3. Under **Carried to the next release · 2**, read each issue's key, its result and, for example, “now in 2.5.0”.

**What happens next**

- The counts cover only the issues that stayed, so failed reads 0.
- **Copy failed** still includes the carried keys.
- A carried issue later taken out of every release leaves the carried list.
- The command line's view of a release does not list carried issues, so its failed keys name none of them.
- A release closed by import has no testing to show.

## For Managers

### Remove a smoke test file

**Where:** **Releases** › a release in production › **Record smoke test** › *History*

1. Choose **Remove** beside the file, and confirm.

**What happens next**

- A Member can remove a file they attached in the same way.
- After the release closes, its files stay.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who takes these steps | A signed-in Member, Manager or Company Admin; never an assistant or a pipeline | everywhere | no — fixed in the system |
| Which release | A cut release, marked once until undone | *Mark a release in production* | no — fixed in the system |
| Testing and the mark | No result stops it | *Mark a release in production* | no — fixed in the system |
| Undoing the mark | Until the release is closed | *Undo the production mark* | no — fixed in the system |
| Smoke test | Only in production; one counts; failed needs a note of at most 20,000 characters | *Record the smoke test* | no — fixed in the system |
| Closing needs | In production, a passed smoke test, every must-test issue passed | *Close the release* | no — fixed in the system |
| What is carried | Failed and ready to re-test | *Close the release* | no — fixed in the system |
| What stays | Passed, to test and not tested | *Close the release* | no — fixed in the system |
| A changed list | The step is refused when the set of issues not passed differs; a change within that set does not refuse it | *Close the release* | no — fixed in the system |
| Needs | Each one named must be accepted before the step | *Mark a release in production* | no — fixed in the system |
| Several releases | All take the step or none; same project, each once | *Close the release* | no — fixed in the system |
| A closed release | No result, smoke test, mark, file, area or [sheet](release-packs.md) change; [findings](release-findings.md) stay workable | *Read a closed release* | no — fixed in the system |
| Notices | Nobody is told | everywhere | no — fixed in the system |

## How it is calculated

### What stops a close

```text
Can close = in production
            and the newest smoke test since the mark passed
            and no must-test issue is other than Passed
```

Where: a story counts as must-test when it or a task under it is marked.

### What closing moves

```text
Carried = the issues that read Failed or Ready to re-test, with their tasks
In the next release = a carried issue that is done
Targeting the next release = a carried issue that is not done
```

### A need left behind

```text
Left behind = the needing issue is in a release taking the step
              and (the needed issue failed testing
                   or it takes no part and has not reached the step)
```

Where: the stages in order are in no release, open, cut, in production and closed. To mark production, the needed issue must be in production or closed; to close, closed.

**Example**

ACME-20 in Frontend 3.1.0 needs ACME-7 in Backend 2.5.0, which is in production.

| You | The window |
|---|---|
| Mark Frontend in production | names no need |
| Close Frontend | names it, and offers **Close Backend 2.5.0 too** when Backend can close |

## See also

- [Releases: test a cut release](release-verdicts.md) — recording results and marking must-test.
- [Releases: issues that ship together](release-needs.md) — saying one issue needs another.
- [Releases: planning work into each stack's open release](releases.md) — the release list and the next release.
- [Stacks: set up and retire](stacks-setup.md) — archiving a stack.
- [Releases: findings from testing](release-findings.md) — what is left to verify.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A closed release counts no failed issues, because they moved on. Should it count how many it closed with? | The release list shows 0 failed |  |
| Q2 | An issue listed as to test that is failed before you confirm is carried over, though the window said it stays. Should the close be refused? | The person agreed to something else |  |
| Q3 | A closed release lists its issues by audience and area, as a cut one does, not by number. Is that the order wanted? | An automated check expects number order |  |
| Q4 | A carried issue later taken out of every release leaves the carried list. Should it stay? | The closed release loses the trace of it |  |
| Q5 | Should the command line list what was carried? | Its failed keys are empty after a close |  |
| Q6 | Any Member can close a release, which cannot be undone. Should only a Manager? | Cutting is a Manager's |  |

## About this document

**Created:** 2026-12-22
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-019 · owner: product:doc-business-model · source: documenter @ e28afccf · models: ENT-006 · spec: 2026-12-20-test-and-close-a-release-design, 2026-12-20-runbooks-and-runs-design, 2026-12-20-test-cases-by-area-design, 2026-12-20-findings-design · audience: shareable -->
