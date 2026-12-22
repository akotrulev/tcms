# Issue sorting: area, audience, stack and a plain summary

Say what each issue is about and who it reaches, by hand or with AI doing the first pass.

## In short

- Every issue can carry an area, an audience, a stack and a one-line summary.
- With AI on, a new or changed issue is queued and sorted in runs of up to 20 issues.
- A value set by AI or by an assistant shows as **Suggested** until a signed-in person confirms or changes it.
- Sorting never replaces a confirmed value or a stack that is already set.
- AI cannot add an area: it proposes one, and a Manager decides.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Set, correct and confirm the values on an issue, and queue unsorted issues. |
| Managers | Keep the Area and Audience lists and decide proposed areas, besides what a Member does. |

## How it fits together

- **Area** — one of the project's functional areas, such as Payments. Test cases use the same list.
- **Audience** — who a change reaches.
- **Sorting** — filling in area, audience, stack and summary.
- **Suggested** — a value no person has confirmed.
- **Proposed area** — a name AI offers that is not in the list yet.

```mermaid
flowchart LR
  issue["Issue created or changed"] --> wait["Waiting to be sorted"]
  wait --> run["AI sorting run"]
  run --> suggested["Suggested values"]
  run --> proposed["Proposed new area"]
  person["Member"] -->|"Confirm"| confirmed["Confirmed values"]
  suggested --> confirmed
  manager["Manager"] -->|"Add or Dismiss"| proposed
```

## For Members

### Check and correct how an issue was sorted

Use this when you open an issue.

**Where:** the issue's page › **Area and audience**

1. Read the summary under the title, then **Area** and **Audience**.
2. If they are right, choose **Confirm**.
3. To change one, pick another value from its list.

**What happens next**

- **Confirm** marks every suggested value on the issue as confirmed, the stack and summary included.
- A value you pick is saved at once and is confirmed.
- A value you set to "— none —" stays empty, and sorting leaves it empty.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The lists do not load | "The lists did not load, so there is nothing to choose from." | Choose **Retry**. |
| A change is refused | The reason, under the field. The value shows as it was. | Change what the reason names. |

### Write or edit the summary

Use this to say in one plain line what changed.

**Where:** the issue's page › under the title

1. Choose the summary, or **Add a one-line summary**.
2. Type one line of at most 200 characters.
3. Choose **Save**, or **Cancel**.

**What happens next**

- The line shows under the title and is confirmed.

### Set the values when you create an issue

The new issue form offers **Area** and **Audience**, both optional. What you choose there is confirmed.

### Set the values through your assistant or the command line

**Where:** your own AI assistant, or the command line

1. Ask to set the issue's area, audience or summary.
2. Name an area or audience that is in the project's list.

**What happens next**

- The value shows as **Suggested**, because it was not set in the web app by a signed-in person.
- Neither can confirm a value.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The name is not in the list | A refusal that shows the list. Nothing is changed. | Use a listed name. |

### Give an issue an existing area instead of a proposed one

The issue shows "Proposed new area:" and a name. Pick an existing area under **Area**. The proposal leaves that issue.

### Queue unsorted issues

Use this for issues written before AI was connected, imported ones included.

**Where:** **AI work** › **Sort unsorted issues**

1. Choose **Sort unsorted issues**.
2. Read the answer beside the button: "Queued 12 issues." or "None needed it."

**What happens next**

- Every issue with an empty value that sorting may fill starts waiting.
- A piece of work, **Sort new and changed issues**, appears on **AI work**.
- If the project has no server agent, run it on your own key. See [Connect AI](connect-ai.md).

## For Managers

Managers do the Member tasks too.

### Keep the Area and Audience lists

**Where:** project **Settings** › **Classification**

1. Open the **Area** or **Audience** list.
2. Add a value, rename one, or retire one.

**What happens next**

- A new project starts with no areas, and with the audiences **Customer facing**, **Operator facing** and **Internal**.
- A retired value no longer shows on an issue or a test case. Sorting may fill the empty field again.

### Decide a proposed area

Use this when AI found no area that fits.

**Where:** project **Settings** › **Classification** › **Proposed areas**

1. Read the proposed name and how many issues carry it.
2. Correct the name if you wish, then choose **Add**.
3. Or choose an area under **Use existing…**.
4. Or choose **Dismiss**.

**What happens next**

- After **Add** or **Use existing…**, every issue carrying that name gets the area, still marked **Suggested**.
- After **Dismiss**, those issues lose the proposal and keep no new area.
- If the corrected name is already in the list, that area is used.

> [!TIP]
> On an issue's page, **Add** beside the proposed name accepts it for every issue that carries it.

## What happens automatically

### Queueing a new or changed issue

**When:** an issue is created; its title, description, acceptance criteria or parent changes; or a pull request that delivers it is merged.

**What people notice**

- With AI on, the issue reads "Waiting to be sorted." with a link to **AI work**.
- One piece of sorting work per project waits there, however many issues wait.
- Moving or commenting on an issue does not queue it.

### Sorting

**When:** the server agent takes the work, or a Member runs it on their own key.

**What people notice**

- Empty and suggested area, audience and summary are filled, and marked **Suggested**.
- An issue with no stack gets one; an epic gets none.
- Where no area fits, the issue shows a proposed new area and the list stays as it was.
- Issues still waiting after a finished run are queued again.
- The project's audit trail records what changed, and whom the run acted as. The issue's page shows no history.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who sets and confirms values | Anyone on the project | *Check and correct how an issue was sorted* | no — fixed in the system |
| Who confirms | Only a signed-in person, never an access token | *Set the values through your assistant or the command line* | no — fixed in the system |
| Who keeps the lists and decides proposals | Managers | *Decide a proposed area* | no — fixed in the system |
| Who queues unsorted issues | Anyone on the project | *Queue unsorted issues* | no — fixed in the system |
| Areas and audiences on an issue | One of each, or none | *Check and correct how an issue was sorted* | no — fixed in the system |
| Areas on a test case | Several; a test case has no audience | *Keep the Area and Audience lists* | no — fixed in the system |
| Summary | One line, at most 200 characters | *Write or edit the summary* | no — fixed in the system |
| A confirmed value | Sorting leaves it; a person or their assistant can still change it | *Sorting* | no — fixed in the system |
| A stack that is set | Sorting never changes it, and never puts an issue in a release | *Sorting* | no — fixed in the system |
| Issues in one run | Up to 20, the longest waiting first | *Sorting* | no — fixed in the system |
| Unanswered issue | Stops waiting after 3 runs, until it changes or is queued again | *Sorting* | no — fixed in the system |
| Long description | Only its first 4,000 characters are read by a run | *Sorting* | no — fixed in the system |
| Changed during a run | The issue stays waiting and is sorted again | *Sorting* | no — fixed in the system |
| AI off | Nothing is run and no screen mentions sorting; everything is set by hand | *Queueing a new or changed issue* | by a deployment setting |

## Good to know

### Does AI add audiences or stacks?

No. It picks from the lists. An unknown audience or stack is left unfilled.

### What became of the Feature classification?

It is now **Area**, one flat list. A value that had a parent is named by its full path, such as "Payments › Refunds". Test cases keep their assignments.

### Do board cards or backlog rows show these values?

No. They show on the issue's page.

## See also

- [Connect AI](connect-ai.md) — the server agent, your own key and the AI work page.
- [Boards](boards.md) — how an issue moves once it is sorted.
- [Stacks](stacks-setup.md) — the list a stack is picked from.
- [Test Repository](test-repository.md) — test cases, which are classified by the same areas.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Should a change of an issue's type sort it again? | No screen or tool changes a type today | |
| Q2 | May a Manager still nest one area under another? | The screens offer no tree, but a request from outside the web app can set a parent | |
| Q3 | May a person still edit or confirm values on an issue in a cut release? | Only sorting is barred, and the cut release's page follows a correction | |
| Q4 | Should a suggested value count as missing for **Sort unsorted issues**? | Today only empty fields count | |
| Q5 | Should the stack of an issue in a cut release still read as suggested? | It does | |
| Q6 | Should an issue created while AI is off be left not waiting? | It is marked waiting, and no screen says so | |

## About this document

**Created:** 2026-12-22
**Describes:** the product as it was on 2026-12-22
**Screenshots:** pending — no running environment was given

<!-- guide · id: AREA-015 · owner: product:doc-business-model · source: documenter @ f642756d · models: DEC-003 · spec: 2026-12-20-issue-sorting-design · audience: shareable -->
