# Runbooks: the tests kept for each area

Read and correct the notes and tests your AI assistant runs for an area, release after release.

> [!IMPORTANT]
> Nothing in a runbook is deleted. Every save keeps the earlier text, with who wrote it, when, and whether an assistant did.

## In short

- Each area of a project has one runbook, and so do the issues with no area.
- A Member reads and edits it in the web app, with no AI connected; assistants and the command line can too.
- A test can be run at every cut, limited to one stack, or retired and brought back.
- A saved change never silently overwrites somebody else's.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Read runbooks, edit the notes, add, change, retire and restore tests, and restore earlier texts. Their AI assistant can read and save. Managers and Company Admins can do all of it. |

A build pipeline cannot read or change runbooks.

## How it fits together

- **Runbook** — an area's notes and tests. Every stack's releases share it.
- **Notes** — how to reach and set up the environment, data and known problems.
- **Test** — one script, numbered T1, T2 and so on: what to arrange, do and expect.
- **Carries** — which check lines of which issues a test carries out.

```mermaid
flowchart LR
  assistant["Assistant extends the runbook"] --> book["Area's runbook"]
  member["Member corrects it"] --> book
  book -->|"Next run"| run["Assistant runs the tests"]
```

## For Members

### Read and correct a runbook

**Where:** **Releases** › **Runbooks** › an area, or a cut release › an area › **Runbook**

1. Choose **Edit** under *Notes*, or **Write** when there are none, then save.
2. Choose a test, then **Edit**: its title, text, carried issues, test cases, **Stack** and **Run at every cut**.
3. To carry an issue, type its key and choose **Add issue**. Choose **Save**.

**What happens next**

- The text shows who wrote it and when, with “’s assistant” when an assistant did.
- A test reads **Changed since your run** when saved after you last started a run of this area, or when you never started one.
- An issue added here is carried as a whole. That can fail it in a [run](release-runs.md) but proves none of its check lines.
- A test case you name is shown as a link. No test case or test run changes.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody saved while you were typing | For example “Milo Tester saved this” with the time, “after you read it.” and “Yours is kept below. Saving again replaces their text with yours.” | Merge, then save or cancel |
| Something is missing or too long | “Give the test a title.”, “The text is over 10,000 characters.” or “A test carries at most 50 checks.” | Fix it |

**Example**

ACME-12 has two check lines. You add ACME-12 to T4 here, and T4 passes. ACME-12 still reads not tested, with both lines not run. Once your assistant points T4 at both lines, a pass of T4 passes it.

### Add, retire or restore a test

**Where:** **Releases** › **Runbooks** › an area

1. Choose **Add test**, fill it in and save.
2. Choose **Retire** on a test that no longer applies. Tick **Show retired** to see it, and choose **Restore** to bring it back.
3. Choose **History** on a test or on the notes, then **Restore this text** on an earlier one.

**What happens next**

- A retired test is not run.
- Restoring saves the earlier text as the newest one.
- The runbooks list shows each area's live tests and when it was last run.

### Keep a runbook from the command line or your assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Read an area's runbook. Name the area, or "none" for issues with no area.
2. Save the notes or one test.

```text
tcms release runbook Backend 2.4.0 --area Checkout
tcms release runbook-save Backend 2.4.0 --area Checkout --notes-file notes.md
tcms release runbook-save Backend 2.4.0 --area Checkout --test-file test --test TEST
```

**What happens next**

- To carry a check line, a test names it by the code that [reading the sheet](release-packs.md#read-and-save-sheets-from-the-command-line-or-your-assistant) prints beside it.
- Saving a test replaces the whole test, so send everything you want to keep.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The runbook was saved since you read it | “…it was saved since you read it, so nothing was saved. Read the runbook again, merge your change into the text there now, and save with its new revision as replaces.” | Read, merge, save |

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who reads and edits | A Member, Manager or Company Admin, and their assistant; never a build pipeline | everywhere | no — fixed in the system |
| One per area | Every stack's releases share it | everywhere | no — fixed in the system |
| Deleting | Nothing is deleted; a test is retired | *Add, retire or restore a test* | no — fixed in the system |
| A test's stack | A test limited to a stack runs only in that stack's releases | *Read and correct a runbook* | on the test |
| Carrying a whole issue | Proves none of its check lines | *Read and correct a runbook* | no — fixed in the system |
| Notes | 50,000 characters | *Read and correct a runbook* | no — fixed in the system |
| Test | Title 200 characters, text 10,000, 50 carried checks | *Read and correct a runbook* | no — fixed in the system |
| Live tests | 300 a runbook | *Add, retire or restore a test* | no — fixed in the system |

## Good to know

### Are runbook tests test cases?

No. They have no suites or review, and no case report counts them. A test may name cases.

### Can a removed area's runbook be opened?

No. Once a Manager removes an area from the project's list, its runbook is no longer listed.

## See also

- [Releases: runs of a part, and what waits for you](release-runs.md) — running the tests.
- [Releases: what to check in each area](release-packs.md) — the check lines a test carries.
- [Test Repository](test-repository.md) — test cases and suites.

## Open questions

Questions for the product owner. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | The web app carries an issue only as a whole, which proves no check line. Should a person be able to pick a line? | A test written in the web app cannot pass an issue that has check lines |  |
| Q2 | The product's own assistant and server agent cannot report a run but can change a runbook. Should they? | Other people's assistants run what is written there |  |
| Q3 | A test reads **Changed since your run** to somebody who never ran the area. Should it? | Every test looks changed to a new tester |  |

## About this document

**Created:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running installation holds these screens yet

<!-- guide · id: AREA-023 · owner: product:doc-business-model · source: documenter @ 4f341750 · spec: 2026-12-20-runbooks-and-runs-design · audience: shareable -->
