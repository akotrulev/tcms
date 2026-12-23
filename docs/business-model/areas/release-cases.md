# Releases: test cases for each issue

Get test cases suggested or proposed for an issue, decide which belong to it, and use their results when you test a release.

> [!IMPORTANT]
> Nothing suggested or proposed becomes part of an issue until a signed-in person accepts it, and no result records a verdict by itself.

## In short

- A Member asks for test cases on an issue: existing cases that cover it are suggested, and a new case is proposed where none does.
- An issue holds at most 20 suggestions and 10 proposed cases waiting.
- A cut release shows how each issue's linked cases did against that version and stack.
- On a done issue, one press fills the result from the cases; you still choose what was checked and save.
- Cases are optional: an issue with none is tested by its result alone.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Ask for cases, accept, edit or reject them, link cases by hand, read results, fill a result and run cases. Their AI assistant can read, suggest and propose. Managers and Company Admins can do all of it. |
| Build pipelines | Post test results that count for a release, and can suggest cases, with a CI credential. They never accept, reject or ask. |

## How it fits together

- **Linked case** — a test case a person accepted for an issue, or linked by hand.
- **Case suggestion** — an existing test case put forward for an issue, waiting for a person.
- **Proposed case** — a new test case filed for an issue; not a test case until accepted.
- **Result for a release** — what a linked case last did against that release's version and stack.
- **Before the last change** — a result older than the issue's last move to done; shown, not counted.

```mermaid
flowchart LR
  ask["Member asks for cases"] --> wait["Cases wait for review"]
  helper["An assistant files them"] --> wait
  wait -->|"Accept"| linked["Case linked to the issue"]
  wait -->|"Reject"| gone["Not offered again"]
  linked --> row["The release counts its results"]
  row -->|"Run cases"| run["A test run records results"]
  run --> row
  row -->|"Use these results"| verdict["The tester saves the result"]
```

## For Members

Managers and Company Admins can do these too.

### Ask for test cases

Use it on a story, or another issue of its level, that needs cases.

**Where:** **Work** › the issue › **Linked test cases** › **Suggest cases**, or in a cut release, an issue › **Record** › **Suggest cases**

1. Choose **Suggest cases**.

**What happens next**

- You see “Looking for test cases…” while it runs on your own model key.
- What it finds waits under **To review** on the issue, each with a reason.
- When nothing waits, **Last search:** shows the run's one-line summary.
- It looks among the cases of the issue's area that are not deprecated, or the whole project when the issue has no area.
- Where an acceptance criterion or a check of the issue's sheet entry has no case, it can propose a new one.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| No key is saved | “You need your own model key” | Choose **Add your key**, then **Suggest cases** again |
| The request is still waiting | “Suggestions are waiting:” and why, for example “It needs a person to run it” | Choose **Suggest cases** again with a key saved |
| The run fails | “Looking for test cases failed.” | Choose **See AI work** |
| AI is switched off | There is no **Suggest cases** | Link cases by hand |

> [!NOTE]
> A sub-task's own page has no **Linked test cases**. In a cut release, a sub-task listed without its story has **Suggest cases** under **Record**.

### Ask for a whole area of a release

**Where:** **Releases** › a cut release › an area or part › **Suggest cases**

1. Choose **Suggest cases** on the area's heading.

**What happens next**

- One request starts for each issue of the part with no linked case and nothing to review. With no such issue, the button is not offered.
- It covers the whole part, whatever the filters show.
- Each of those rows reads “Looking for test cases…”, then shows how many are to review.

### Decide what waits

**Where:** **Work** › the issue › **Linked test cases** › **To review**, or **Releases** › a cut release › an issue › **Record**

1. Read the case and its reason. On a proposed case, **Show 3 steps**, for example, opens its steps.
2. Choose **Accept** or **Reject**.

**What happens next**

- Accepting a suggestion links the case to the issue.
- Accepting a proposed case creates a draft case in the issue's area, with you as its author, and links it.
- A rejected suggestion is not suggested for this issue again. You can still link the case by hand.
- After you reject a proposed case, one of the same title cannot be filed for the issue again.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A proposed case can no longer be created | “This case cannot be created as it stands.” and the fields | Choose **Edit** |

A proposed case also waits under **Test cases** › **Proposals**. Its page names the issue, and **Accept and create the case** links it.

### Edit a proposed case before accepting it

**Where:** **Work** › the issue › **Linked test cases** › **To review** › **Edit**

1. Choose **Edit** on the proposed case.
2. Change what you need in the case editor.
3. Choose **Accept case**.

**What happens next**

- The case is created as it is on screen, linked, and you return to where you came from.
- Your edits are not kept as a draft: a reload starts from the proposal again.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody decided it first | “This proposal has already been decided.” | Go back to the issue |

### Link test cases by hand

**Where:** **Work** › the issue › **Linked test cases** › **Link test cases**, or in a cut release, an issue › **Record** › **Link test cases**

1. Choose **Link test cases**.
2. Add or remove cases, then save.

**What happens next**

- What you save replaces the issue's own links. A story's tasks keep theirs.

### See how the cases did in a release

**Where:** **Releases** › a cut release › an issue's case count

1. Read the count on a row, for example “3 cases · 2 passed, 1 failed” or “2 to review”.
2. Choose it to list each case under **Test cases**, with its result, run, tester and time.

**What happens next**

- A story counts its own cases and those of the tasks listed under it. “To review” counts only the story's own.
- A closed release still shows the counts and the list, and offers nothing to suggest, run or fill.
- A row with no linked case and nothing to review shows no count.

**Example**

ACME-12 is done in Backend 2.4.0 and has TC-1 and TC-2. TC-1 passed in a run for 2.4.0 after the issue was done. TC-2 passed in one the week before, while the issue was still being worked on. The row reads “2 cases · 1 passed, 1 before the last change”.

### Fill the result from the cases

**Where:** **Releases** › a cut release › an issue › **Record** › **Use these results**

1. Choose **Use these results**, offered on a done issue when a case failed or every case passed.
2. Choose **Screen checked**, **API only** or **Evidence only**.
3. Choose **Save**.

**What happens next**

- *Result* reads **Failed** or **Passed**, and an empty *Note* gets one line per case with its result and run.
- A note you already typed stays as it is.
- Nothing is recorded until you save. [Testing a release](release-verdicts.md#record-a-result) describes what saving does.

### Run the linked cases

**Where:** **Releases** › a cut release › an issue › **Record** › **Run cases**, or an area or part › **Run cases**

1. Choose **Run cases**.

**What happens next**

- A test run opens with the linked cases, for the release's version and stack, named for example “2.4.0 · ACME-12”.
- On an issue, an unfinished run already holding all its cases is offered instead, as **Continue TR-12**.
- Results recorded in the run show on the release when you return.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The project runs only approved cases | “This project only runs approved test cases.” with the cases named | Choose **Run anyway**, or approve them first |

### Read and file cases from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Read an issue's linked and waiting cases. Add a stack and release for their results.
2. Have your assistant suggest cases or propose a new one.

```text
tcms issue cases ACME-12
tcms issue cases ACME-12 --stack Backend --release 2.4.0
```

**What happens next**

- Your assistant files suggestions and proposals with no key saved in the product.
- Neither accepts, rejects or asks for suggestions.
- With the machine-readable option, the command gives linked, waiting and proposed cases, and the results when a release is named.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Only a stack or only a release is named | “--stack and --release go together: a version is unique only within a stack.” | Name both |
| A title is already waiting or rejected | “The issue has a proposal of this title waiting or rejected. Do not file it again.” | Leave it |
| Ten proposed cases already wait | “The issue has its limit of proposed cases waiting for a decision. Decide some of them first.” | Decide some |

## For build pipelines

### Post results that count

**Where:** the pipeline's own steps

1. Post results naming the release's version and stack.

**What happens next**

- They count like a tester's for every linked case they cover.
- Without a stack they count only while one stack has that version.
- A pipeline can also suggest existing cases. They wait like any other.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| When cases are looked for | Only when somebody asks; never at a cut or when an issue changes | *Ask for test cases* | no — fixed in the system |
| Who asks | A signed-in Member, Manager or Company Admin | *Ask for test cases* | no — fixed in the system |
| AI off | Nothing can be asked for; deciding, linking, results, running and filling still work | *Ask for test cases* | by a deployment setting |
| Requests | One open at a time for each issue | *Ask for test cases* | no — fixed in the system |
| Where it looks | The area's cases, not deprecated, at most 200, most recently changed first; with no area, the whole project | *Ask for test cases* | no — fixed in the system |
| What it reads | The issue, its parent, tasks and sheet entry; 8,000 characters of a description; the newest 30 comments, 2,000 each | *Ask for test cases* | no — fixed in the system |
| Not suggested | A case already linked, waiting, accepted or rejected for the issue, deprecated, or not the project's | *Ask for test cases* | no — fixed in the system |
| Waiting suggestions | 20 an issue | *Decide what waits* | no — fixed in the system |
| Waiting proposed cases | 10 an issue | *Decide what waits* | no — fixed in the system |
| A repeated title | Not filed when one of that title waits or was rejected for the issue, whatever its capitals | *Decide what waits* | no — fixed in the system |
| A reason | 1 to 500 characters | *Decide what waits* | no — fixed in the system |
| Who decides | A signed-in Member, Manager or Company Admin; never an assistant or a pipeline | *Decide what waits* | no — fixed in the system |
| A linked case deprecated or deleted | Deprecated still counts; deleted is no longer listed | *See how the cases did in a release* | no — fixed in the system |
| Which result counts | The newest for the version and stack, not before the issue was last done | *See how the cases did in a release* | no — fixed in the system |
| Filling a result | Only on a press, only on a done issue | *Fill the result from the cases* | no — fixed in the system |
| Unapproved cases | Refused where the project runs only approved cases; a Member can override | *Run the linked cases* | on **Settings** › **Review policy** |
| Closed release | Cases and results show; nothing to suggest, run or fill | *See how the cases did in a release* | no — fixed in the system |

## How it is calculated

### Which result counts

```text
Result = the newest recorded result of the case where
         version = the release's version
         and the run names the release's stack, in any capitals,
             or names none while only one stack has that version
```

Where: results from any run count, pipelines' included, whatever the configuration. A deleted run counts for nothing. The newest wins even when it is a retest.

### How a case reads

```text
Not run                = no result, or the newest is Untested, Retest or WIP
Before the last change = the issue is done and the result is older than the moment it became done
Passed, Failed         = the newest result is of that kind
Blocked or skipped     = the newest result is blocked or skipped
```

Where: an issue that is not done cuts nothing off. Saving or clearing a result on the release can itself move the issue to done. Then nothing is cut off, not even results from before an earlier time it was done.

### What Use these results offers

```text
Offered only on a done issue:
Failed  = any case Failed
Passed  = at least one case, and every case Passed
nothing = anything else
```

**Example**

ACME-12 is done with three cases. Two read Passed and one reads Failed: it offers **Failed**. Run the failed case again and record a pass: all three read Passed, and it offers **Passed**.

## Good to know

### Does accepting a case change the release's readiness?

It can. Readiness of an open release is measured over linked cases. See [Releases](releases.md#a-releases-readiness).

### Do cases have to pass before a release closes?

No. Closing looks at the results testers save, not at the cases.

## See also

- [Releases: test a cut release](release-verdicts.md) — saving the result.
- [Releases: cut a release and share out its testing](release-testing.md) — areas and parts.
- [Releases: what to check in each area](release-packs.md) — the check lines a proposal answers.
- [Releases: runs of a part](release-runs.md) — runbook runs, which are not test runs.
- [Test Repository](test-repository.md) — test cases and their approval.
- [Connect AI](connect-ai.md) — your key and AI work.

## Open questions

Questions for the product owner. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | After a saved or cleared result moves an issue to done, results from before an earlier time it was done count again. Should they stay uncounted? | An old pass can fill in Passed |  |
| Q2 | A case deprecated after it was suggested still waits and can be accepted. Should it drop off? | Deprecated cases are otherwise never suggested |  |
| Q3 | A suggestion whose case was linked by hand takes no place among the 20. Unlinking can bring it back and show more than 20. Is that acceptable? | The limit can be passed |  |
| Q4 | A sub-task's page has no **Linked test cases**. Should it? | Its cases are asked for only from a release |  |
| Q5 | A closed release's row can read “1 to review” while its list offers nothing to review. Should the count go? | A reader looks for it |  |
| Q6 | A story's “to review” leaves out what waits on its tasks, though their cases are counted. Should it include them? | Waiting cases can be missed |  |
| Q7 | A request waiting for a key later reads “It needs a person to run it”. Should it name the key? | A Member may not know what to do |  |
| Q8 | **Reject** on the issue takes no note and no confirmation. Should it? | A rejected case is not offered again |  |

## About this document

**Created:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-024 · owner: product:doc-business-model · source: documenter @ e12dc2f2 · models: ENT-010, DEC-008 · spec: 2026-12-20-test-cases-by-area-design · audience: shareable -->
