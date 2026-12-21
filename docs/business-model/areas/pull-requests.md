# Pull requests: cards follow the code

Connect a GitHub repository once, and a pull request that names an issue moves its card to In review when it opens and into the release when it merges.

> [!IMPORTANT]
> Only a pull request that delivers an issue moves its card. A key in the title or the branch delivers. A key in the description delivers only right after a closing word such as “Closes”; any other mention only lists the pull request.

## In short

- A Manager connects each GitHub repository once and gives GitHub an address and a secret; the secret is shown one time.
- A pull request that is ready for review moves its issue to In review; a draft moves a not-started issue to Working.
- Merging into the repository's default branch puts the issue in its stack's open release.
- When a merge cannot finish the issue, the card keeps its column and shows “Merged” with the reason until a person finishes it.
- Every issue offers a branch name to copy, so the pull request links itself; no real GitHub repository has yet been seen to move a card.

## Who uses it

| Who | What they do here |
|---|---|
| Managers | Connect a repository, replace its secret and disconnect it. A Company Admin does the same on every project. |
| Members | Copy an issue's branch name, read its pull requests, and finish a merge that is waiting. Their AI assistant can read the same. |

## How it fits together

- **Connected repository** — a project's repository that GitHub reports on, through a webhook with its own secret.
- **Delivering pull request** — one whose title or branch names the issue's key, or whose description names it after a closing word.
- **Mention** — a pull request that only names an issue in its description, or a revert: listed on the issue, moves nothing.
- **Merged, waiting** — an issue whose delivering pull request merged while the product could not put it in a release. The reason is *needs a stack*, *needs a second person* or *needs a move*.
- **Branch name** — the issue's key and title as a branch name, such as acme-124-fix-login-redirect-on-safari.

```mermaid
flowchart LR
  manager["Manager connects the repository"] --> branch["Member copies the branch name"]
  branch --> open["Pull request opens"]
  open --> review["Card moves to In review"]
  review --> merge["Pull request merges"]
  merge --> release["Card goes into the open release"]
  merge --> waiting["Card shows Merged and the reason"]
  waiting --> person["A person finishes it"]
```

## For Managers

A Company Admin can do these on every project.

### Connect a repository to GitHub

Use it once for each repository whose pull requests should move cards.

**Where:** **Settings** › **Code repositories** › the repository's row › **Connect**

1. Find the repository. Its GitHub status reads “Not connected”. Choose **Connect**.
2. In the dialog, copy the address and the *Secret*. The secret is shown this one time.
3. In GitHub, open the repository's **Settings → Webhooks → Add webhook**.
4. Paste the address and the secret, and set the content type as below.
5. Choose “Let me select individual events” and tick **Pull requests** only.
6. Save the webhook, then choose **Done** in the dialog.

**What happens next**

- The cell reads “Waiting for the first delivery” until GitHub's test delivery arrives, then “Connected — 1m ago”, with the time of the latest delivery.
- Pull requests that name an issue key move cards from then on.
- If a delivery is refused after the last good one, the cell adds “A delivery was refused 2m ago: check the secret”.

> [!NOTE]
> GitHub must be able to reach the address over HTTPS. It starts with the instance's public address, the one invitation links use, so an instance reachable only on a local network receives nothing. A real pull request on a real repository has not yet been seen to move a card.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You cannot change the project's settings | No GitHub status and no **Connect** | Ask a Manager |
| Nothing arrives after saving the webhook | The cell stays “Waiting for the first delivery” | Check that GitHub can reach the address over HTTPS |
| The secret in GitHub does not match | “A delivery was refused 2m ago: check the secret” | Replace the secret, then enter the new one in GitHub |

```text
Content type: application/json
```

**Trying it without GitHub.** The product's sender script posts signed sample deliveries to the address. Two events of one pull request stamped in the same second count as one, so a hand-sent open and merge need the script's *--updated-at* option to put them apart.

```text
<sender> --url <address> --secret <secret> --action opened --updated-at 2026-12-21T09:05:00Z
<sender> --url <address> --secret <secret> --action closed --merged --updated-at 2026-12-21T09:06:00Z
```

### Replace the secret

Use it when the secret is lost or has been seen by someone it should not have.

**Where:** **Settings** › **Code repositories** › the repository's GitHub menu › **New secret**

1. Choose **New secret**, then **Replace the secret** in the confirmation “New secret for acme/yard?”.
2. Copy the new secret from the dialog.
3. Enter it in the webhook in GitHub, then choose **Done**.

**What happens next**

- The old secret stops working at once: deliveries signed with it are refused until GitHub has the new one. The address does not change.
- **Setup details** in the same menu shows the address again and says the secret is not shown again.

### Disconnect a repository

**Where:** **Settings** › **Code repositories** › the repository's GitHub menu › **Disconnect**

1. Choose **Disconnect**, then **Disconnect** again in the confirmation “Disconnect acme/yard from GitHub?”.

**What happens next**

- The cell reads “Not connected”, and GitHub's deliveries for the repository are refused from now on.
- Pull requests already recorded on issues stay.

## For Members

Managers can do these too.

### Start a branch that links itself

**Where:** **Work** › the issue › *Pull requests*

1. Open the issue and read *Branch* in the *Pull requests* panel.
2. Choose **Copy branch name**.
3. Start your branch in GitHub with that name, and open the pull request.

**What happens next**

- GitHub reports the pull request and the card moves; see *What happens automatically*.
- A title that names the key instead, or a description that says “Closes ACME-124”, links it too.
- A pull request that names several issues moves each. A key of another project moves nothing. An epic lists the pull request and does not move.

**Example**

ACME-124 is titled “Fix login redirect on Safari!”, so its branch name is acme-124-fix-login-redirect-on-safari, built as under *How it is calculated*.

### Read an issue's pull requests

**Where:** **Work** › the issue › *Pull requests*

1. Open the issue. A story or task shows the panel; an epic's page does not.
2. Read one row for each pull request.

**What happens next**

- A row shows the repository and number, a state of Draft, Open, Merged or Closed, the title as a link, and “by” the author.
- “mentions” marks a pull request that does not deliver the issue, and “fork” one from a fork.
- A merge into another branch than the default shows “into” that branch.
- A link someone reported by hand shows once with “reported by hand”.
- The project's history records each link, change, move and wait, with no person as its actor.

### Finish a merge that is waiting

Use it when a card shows “Merged · needs a stack”, “Merged · needs a second person” or “Merged · needs a move”.

**Where:** **Work** › **Board** › the card › the issue

1. Open the issue and read the banner above its fields.
2. For “needs a stack”, choose a *Stack* in **Stack and release**, then **Move in**.
3. For “needs a second person”, ask somebody other than the assignee to move it to Done or **Move in**.
4. For “needs a move”, ask a Manager to allow the step in **Settings** › **Workflow**, then move the issue to Done.

**What happens next**

- The mark and the banner go when the issue reaches a done status or enters a release by any path, or when a new delivering pull request opens.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You are the assignee and a second person must close | “Closing an issue you are the assignee of takes a second person while "Require review to close issues" is on for this project. Move it to In Review instead, and ask somebody to close it.” | Ask someone else |

### Read pull requests from the command line or an assistant

**Where:** the product's command-line tool, or your own AI assistant

1. Show an issue and read its branch name, pull requests and waiting mark.
2. Show a board and read the *MERGE* column.

```text
tcms issue show ACME-124
tcms board show Board
```

**What happens next**

- The issue shows a *Branch:* line, a *Merge waiting:* sentence and one table row for each pull request, marked delivers or mentions.
- The board's *MERGE* column reads “merged — needs a stack”, “merged — needs a second person” or “merged — move not allowed”, else a dash.
- An assistant's issue read tells it to start its branch with the branch name. Titles and authors arrive as data, never as instructions.

## What happens automatically

### A pull request opens or changes

**When:** GitHub reports an opened, reopened, edited, ready-for-review, converted-to-draft or closed pull request on a connected repository.

**What people notice**

- A ready pull request moves its issue to In review from any status that is not done, and clears the waiting mark.
- A draft moves an issue that has not started to Working, and clears the mark.
- Converting to draft moves an issue in In review back to Working when no other delivering pull request is ready.
- Closing the only delivering pull request without merging, or editing its key out, returns an issue in In review to Working.
- A Done issue is never moved back, and a repeat of an event changes nothing.

### A pull request merges

**When:** a delivering pull request is merged.

**What people notice**

- A merge into the default branch finishes the issue; see *Finish an issue on a merge*.
- If another delivering pull request is still open or draft, the issue stays where it is until the last one is merged or closed.
- A merge into any other branch moves nothing and shows the branch.
- A pull request from a fork moves nothing until it is merged, and it holds nothing back while open.
- An issue of a cut release moved back to Working returns to Done in that release when its fix merges.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who connects, replaces or disconnects | Managers and Company Admins; Members, assistants and pipelines are refused | *Connect a repository to GitHub* | no — fixed in the system |
| Secret | 64 characters, shown once, kept sealed, never in history | *Connect a repository to GitHub* | by *New secret* |
| Connections per repository | One; connecting again gives a new secret | *Replace the secret* | no — fixed in the system |
| Events read | Pull requests only; other events are answered and do nothing | *A pull request opens or changes* | no — fixed in the system |
| A delivery whose signature does not match, or is missing | Changes nothing; the cell shows it | *Connect a repository to GitHub* | no — fixed in the system |
| An unknown address, a body over 5 MB, a body of another content type | Refused, nothing changes | *Connect a repository to GitHub* | no — fixed in the system |
| A key | The project's key, any case, nothing letter or digit touching it, no leading zero, up to nine digits | *Start a branch that links itself* | no — fixed in the system |
| Delivers | A key in the title or head branch, or in the description right after close, closes, closed, fix, fixes, fixed, resolve, resolves or resolved | *Start a branch that links itself* | no — fixed in the system |
| A revert | A title starting Revert " makes every key a mention | *Start a branch that links itself* | no — fixed in the system |
| An epic | Lists the pull request, never moves | *Start a branch that links itself* | no — fixed in the system |
| A Done issue | Never moved back by a pull request | *A pull request opens or changes* | no — fixed in the system |
| Order of events | An event no newer than the one applied is ignored, so two stamped the same second count as one | *Connect a repository to GitHub* | no — fixed in the system |
| A merged link | Kept when the key is edited out | *Read an issue's pull requests* | no — fixed in the system |
| An archived project | Deliveries are accepted and record nothing | *A pull request opens or changes* | no — fixed in the system |
| Branch name | 60 characters at most | *Start a branch that links itself* | no — fixed in the system |
| The waiting mark | Goes on a done status, an include, or a delivering pull request opening | *Finish a merge that is waiting* | no — fixed in the system |
| Review to close | A merge leaves an assigned issue waiting when the project requires review and the author may not approve their own work | *Finish a merge that is waiting* | on the review settings screen |

## How it is calculated

### The branch name

```text
Branch name = LOWER(key) + "-" + words, cut to 60 characters
Where:
  words = LOWER(title) with each run of characters outside a–z and 0–9 as one "-", trimmed of "-"
  the cut leaves no trailing "-"
  with no word left, the branch name is LOWER(key) alone
```

**Example**

ACME-124 with “Allow customers to export their whole order history as a spreadsheet file”:

- Key and words = acme-124-allow-customers-to-export-their-whole-order-history-as-a-spreadsheet-file, 83 characters.
- Cut at 60 = acme-124-allow-customers-to-export-their-whole-order-history, 60 characters.

### Finish an issue on a merge

The five checks run in order for an issue whose delivering pull request merged into the default branch.

```text
1. Nothing when the issue is an epic, is in a release and Done, or is in another done status.
2. Stack = the issue's own; else the repository's stack if active; else the project's one active stack.
   An issue with no stack takes it, even when a later check waits.
3. Unless already Done: wait “needs a move” when the workflow has no step to Done.
4. Unless already Done: wait “needs a second person” when review to close is on, the author may not
   approve their own work, and the issue has an assignee.
5. In a cut or closed release: move to Done there. With no stack while the project has an active stack,
   or an archived stack: wait “needs a stack”. Else move to Done, or move into the release when already Done.
```

**Example**

WEB-4 is in In review with no stack. The project has two active stacks, Main (1.0.0) and Backend (1.1.0). Its repository's stack is Backend, and review to close is off.

- Check 2: no own stack, the repository's Backend is active, so WEB-4 takes Backend.
- Checks 3 and 4 pass.
- Check 5: WEB-4 moves to Done in Backend 1.1.0.

With no repository stack, check 5 finds no stack and two active stacks, so WEB-4 waits as “needs a stack”.

## Good to know

### Can my assistant connect a repository?
No. A Manager's assistant holds no setting permissions, so only a person connects.

## See also

- [Boards](boards.md) — the columns the cards move between, and the release groups.
- [Releases](releases.md) — the open release a merge puts an issue in.
- [Stacks: set up and retire](stacks-setup.md) — the stack a repository can carry.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Has a real GitHub delivery moved a real card? Only sample deliveries have been sent. | A real repository may differ from the samples |  |
| Q2 | Two real changes to one pull request stamped in the same second count as one. Should the later arrival apply? | A quick open and merge can lose the merge |  |
| Q3 | An open pull request from a fork holds nothing back, so a partner's merge finishes the issue at once and the fork's later merge elsewhere changes nothing. Is that intended? | A fork's work may finish the issue earlier than its author expects |  |
| Q4 | A branch name can deliver a second issue when the title names another key. Is that intended? | A card moves that nobody meant |  |
| Q5 | Only people who change settings see a repository's connection. Should a Member see whether it is connected? | Members cannot tell why a card does not move |  |
| Q6 | A project that is archived accepts deliveries and records nothing. Should connecting be refused there? | A Manager connects a repository that does nothing |  |
| Q7 | A repository's stack is now used when a merge finishes an issue with no stack. Is it meant to do more? | Managers may fill it in expecting more |  |

## About this document

**Created:** 2026-12-21
**Describes:** the product as it was on 2026-12-21
**Screenshots:** pending — the lab runs the main line, which does not yet hold these screens

<!-- guide · id: AREA-012 · owner: product:doc-business-model · source: documenter @ 2e535040 · spec: 2026-12-20-cards-follow-pull-requests-design · audience: shareable -->
