# Home: what waits on you and what was done

See what waits on you, what is in progress, what was finished and what share of the work AI did, across your projects.

## In short

- Opening the product shows Home. The list of projects is now at **Projects**.
- **Needs you** lists what waits on you and what waits on no one person, oldest first; nothing is dismissed by hand.
- A short AI-written digest of a project is shown for 7 days, to everyone on the project.
- The AI share counts changes to issues made by AI, over 30 days and 12 weeks, with no figure per person.
- A server agent writes a project's digest once a day, unless a Manager switches that off.

## Who uses it

| Who | What they do here |
|---|---|
| Everyone on a project | Clear what waits, follow the work, read or ask for a digest, see the AI share |
| Managers | Also decide on proposed areas, own AI key and budget problems, and switch the daily digest off |
| Operators | Set the hour of the daily digest |

## How it fits together

- **Needs you** — items that wait on a person. **Yours** wait on you alone; **Open to anyone** wait on no one person.
- **Change** — one operation on one issue, such as creating, editing, moving or commenting.
- **AI share** — changes made by an assistant or the server agent, out of all changes.
- **Automatic** — a change made by a pull request or a build pipeline.
- **Baseline** — a project's AI share over its first 30 days measured.
- **Digest** — a short AI-written account of one project over one period.

```mermaid
flowchart LR
  work["Work in your projects"] --> needs["Needs you"]
  work --> progress["In progress"]
  work --> done["Done"]
  work --> share["AI share"]
  done --> digest["Digest"]
  needs --> screen["The screen that resolves it"]
```

## For everyone on a project

### Clear what waits on you

Use it when you open the product.

**Where:** **Home** › **Needs you**

1. Pick a project in *Project*, or leave **All projects**.
2. Read **Yours**, then **Open to anyone**.
3. Press a row.
4. Do the work on the screen that opens, then come back.

**What happens next**

- The row says what waits, the project, the subject and how long it has waited.
- It opens the screen that resolves it, such as the issue, release or finding. A review opens **My work**.
- Once its cause is gone, the row is no longer listed.
- More than 3 rows of one kind in one project fold into one row that opens.
- Over 200 items, the oldest 200 are shown with the total.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Nothing waits | "Nothing waits on you" | Nothing |
| You are on no project | "No project yet" and **Go to Projects** | Ask to be added to a project |
| The list cannot be read | A message with **Try again** | Try again |

The rules for who sees each item are in *Rules and limits*.

### Look at what is in progress

**Where:** **Home** › **In progress**

1. Read the four lists.
2. Press a line to open it.

**What happens next**

- **Issues** lists work in Working or In review, with the assignee and a **Blocked** mark. Up to 100 are shown.
- **Releases being tested** shows each cut release: passed, failed, to test, and whether it is in production.
- **Runbook runs** shows the runs going on now, with who started each.
- A line counts the AI work queued and running.

### See what was done

**Where:** **Home** › **Done**

1. Choose **Today**, **7 days** or **30 days**.
2. Read the lines by day, newest first.
3. Press a line to open it.

**What happens next**

- The lines show finished issues, releases cut and closed, runbook runs, completed test runs and findings logged.
- Each line says when, and who did it: a person, their assistant, the server agent, a pull request or CI.
- An issue that AI ever changed is marked **with AI**.
- Finished AI work is counted by project and kind under **AI work**. Those lines name no time or person.
- Up to 200 lines are shown, with the total.

**Example** — on 23 December, **7 days** shows what was finished since 00:00 UTC on 17 December, today included.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Nothing was finished | "Nothing was finished in this period" | Choose a longer period |

### Read a digest, or ask for one

**Where:** **Home** › **Digest**

1. Read a project's digest. It says "Written by AI", its period and when it was written.
2. To get a new one, choose **Today**, **7 days** or **30 days** at the top of the page.
3. For a project with no digest, also pick it in *Project*.
4. Choose **Summarise**.

**What happens next**

- It runs on your own [model key](connect-ai.md#add-your-model-key), and reads "The digest is being written."
- The new digest replaces the old one for everyone on the project.
- If one is already waiting or running for the project, you get that one, with its own period.
- A digest is plain text of at most 2,000 characters, with no links.
- It is hidden 7 days after it was written.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You have no key | "Waiting for a key." and **Add your AI key** | Add a key, then choose **Summarise** again |
| The run fails | "The digest could not be written." and **See AI work** | Retry it there |
| No project is picked and none has a digest | "Pick a project to get a digest" | Pick a project |
| AI is switched off on the installation | No **Summarise** button | Ask your operator |

### See what share AI did

**Where:** **Home** › **AI share**

1. Read the figure for the last 30 days and its three counts: **AI**, **People** and **Automatic**.
2. Read the 12 weeks, then the line for each project.
3. To see one project's weeks, pick it in *Project*.

**What happens next**

- Each project shows its 30-day share and its baseline, or "measuring, day n of 30".
- A week or project with no changes reads "No changes".

See *How it is calculated*.

### Read Home from your assistant or the command line

Use it to ask what needs you without opening the product.

**Where:** your own AI assistant, or the command line

1. Ask your assistant what waits on you, what was done, or what share AI did.
2. Or run the home command, for one project or all of yours, over today, 7 or 30 days.

**What happens next**

- You see what you would see on Home.
- The command line lists what waits and what was done. It does not show the AI share.
- An assistant tied to one project reads that project.
- An assistant cannot ask for a digest or change the daily setting.

## For Managers

### Switch the daily digest off

The server agent writes a daily digest until you switch it off.

**Where:** project settings › **Server agent** › **Daily digest**

1. Clear **Daily digest**, or tick it again.
2. Choose **Save**.

**What happens next**

- With it off, no daily digest is written. People can still choose **Summarise**.
- A server agent is set up with **Daily digest** ticked.

See [Set up the server agent](connect-ai.md#set-up-the-server-agent).

## For operators

### Set the hour of the daily digest

The daily digest is queued at 04:00 UTC unless you choose another hour.

1. Set the digest hour, from 0 to 23, in the deployment settings.
2. The supplied deployment files do not pass this setting on, so add it there.
3. Restart the product.

**What happens next**

- A value outside 0 to 23 stops the product from starting.
- If the product is down at that hour, that day's digests are not queued.

## What happens automatically

### The daily digest

**When:** every day at 04:00 UTC, for each project that qualifies.

**What people notice**

- A project qualifies when its server agent is on, has an accepted key and budget, and **Daily digest** is ticked.
- It also needs a change to an issue or release in the last 24 hours.
- The digest covers those 24 hours and is paid by the server agent.
- A project with no server agent, or an archived one, gets none; with AI switched off, no project does.
- While any digest of the project is waiting or running, no daily one is added.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Which projects appear | Those you can open, not archived | everywhere | no — fixed in the system |
| Testing failed | On a cut release: the assignee; with none, anyone | *Clear what waits on you* | no — fixed in the system |
| Ready to test again | The issue is done again: the owner of its release part; with none, anyone | *Clear what waits on you* | on the release screen, by setting the owner |
| Run result to check, run assumption | The part's owner; with none, whoever started the run; only until the release closes | *Clear what waits on you* | on the release screen, by setting the owner |
| Open finding, of either kind | Its owner, after the release closes too; with none, anyone | *Clear what waits on you* | on the finding |
| Part with no tester | Anyone, while it has issues to test or to re-test | *Clear what waits on you* | no — fixed in the system |
| Release in production that cannot close | Anyone: no passed smoke test, or a must-test issue not passed | *Clear what waits on you* | no — fixed in the system |
| Blocked issue, merge that entered no release | The assignee; with none, anyone | *Clear what waits on you* | no — fixed in the system |
| Merge needing a second person | Everyone but the assignee | *Clear what waits on you* | no — fixed in the system |
| AI proposed a new area | Managers of the project only | *Clear what waits on you* | no — fixed in the system |
| Proposed criteria, tasks and questions | Whoever asked; if the server agent filed them, anyone | *Clear what waits on you* | no — fixed in the system |
| When questions stop being listed | A person comments on the issue in the product; a comment from an assistant or the command line does not count | *Clear what waits on you* | no — fixed in the system |
| Test cases for an issue | In a cut release, the part's owner; else the assignee; with none, anyone | *Clear what waits on you* | no — fixed in the system |
| Proposed test cases tied to no issue | Anyone, one row per project | *Clear what waits on you* | no — fixed in the system |
| Review asked of you or your team | You, until you take part; test cases, suites and plans only | *Clear what waits on you* | no — fixed in the system |
| AI work only a person can run | Listed to whoever asked | *Clear what waits on you* | no — fixed in the system |
| AI work: key refused or budget spent | Yours if you are a Manager, else open to anyone | *Clear what waits on you* | no — fixed in the system |
| AI work: no server agent, or it is off | Anyone | *Clear what waits on you* | no — fixed in the system |
| Failed AI work | Listed for 7 days, to whoever asked; with nobody, anyone | *Clear what waits on you* | no — fixed in the system |
| Waiting since | When the cause began; the oldest cause of a row | *Clear what waits on you* | no — fixed in the system |
| Finished releases and findings | A release imported with nobody who cut it is left out; a finding counts when a person logged it | *See what was done* | no — fixed in the system |
| Days | Calendar days in universal time (UTC) | *See what was done* | no — fixed in the system |
| Changes that do not count | A refused close, a refused move and a merge left waiting | *See what share AI did* | no — fixed in the system |
| Who counts as AI | The server agent, the assistant behind **Ask**, and a token with the Agent role | *See what share AI did* | no — fixed in the system |
| Digest length and life | 2,000 characters; shown for 7 days; the newest one only | *Read a digest, or ask for one* | no — fixed in the system |
| Who can write a digest | The product's own AI only, never a typed text or an outside app | *Read a digest, or ask for one* | no — fixed in the system |
| Who can ask for a digest | Anyone who can contribute to the project | *Read a digest, or ask for one* | on the People screen, by their role |
| Daily digest hour | 04:00 UTC | *The daily digest* | by a deployment setting |

## How it is calculated

### AI share

```
AI share = AI changes ÷ all changes × 100, to a whole percent, a half rounding up
All changes = AI + People + Automatic
```

Where: a change is one operation on one issue. One bulk action counts once for each issue it touches.

- **AI** — the server agent, the assistant behind **Ask**, and any assistant using a token with the Agent role.
- **Automatic** — pull requests and build pipelines.
- **People** — everything else, a token with another role included.

**Example** — 7 AI, 11 People and 2 Automatic changes make 20.

```
AI share = 7 ÷ 20 × 100 = 35%
```

The last 30 days are the past 720 hours. Weeks start on Monday, 00:00 UTC.

### Baseline

```
Baseline = AI share of the changes in the project's first 30 days measured
```

Where: day 1 is the day this feature reached the project: the upgrade, or the project's creation.

**Example** — day 1 is 1 December. On 5 December it reads "measuring, day 5 of 30". From 31 December it shows the figure.

With no change in those 30 days it reads "Baseline: no changes".

## See also

- [Releases: test a cut release](release-verdicts.md) — record the results that items point to
- [Releases: findings from testing](release-findings.md) — work an open finding
- [Connect AI](connect-ai.md) — your key, the server agent and AI work
- [Boards](boards.md) — block a card and clear the mark
- [Story refinement](story-refinement.md) — decide what was proposed

## Open questions

These are questions for the product owner that the code cannot answer.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Should an assistant using a token with a role other than Agent count as AI? | Its changes are counted under People, so the share reads lower | |
| Q2 | Should a review of a documentation page be listed on Home? | The person asked to review it is not told there | |
| Q3 | Should a comment typed from the command line answer a proposal's questions? | A person's own command line comment leaves the row listed | |
| Q4 | Should someone's waiting digest stop the project's daily one? | One person without a key can stop the daily digest until it is run or cancelled | |
| Q5 | Should a person be able to have **Ask** write the digest in words they choose? | Everyone on the project reads it as written by AI | |
| Q6 | Should AI work still be listed when AI is switched off on the installation? | The row opens a screen that is hidden then | |
| Q7 | Should a digest being written still show after the page is reloaded? | The card says nothing until **Summarise** is pressed again | |

## About this document

**Created:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — no running non-production installation or test logins were given to this run

<!-- guide · id: AREA-026 · owner: product:doc-business-model · source: documenter @ 93956ae9 · models: DEC-010, DEC-011 · spec: 2026-12-20-what-happened-design · audience: shareable -->