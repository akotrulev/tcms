# Connect AI: the assistant, your key and the server agent

Ask an assistant about what is on screen, connect your own AI app, and give a project a server agent that works on the project's own key.

> [!IMPORTANT]
> The assistant, the server agent and an app that signs in delete nothing and never do more than a Member can. AI shows only where the operator has switched it on.

## In short

- With your own model key, you ask the assistant from **Ask** in the top bar, and it answers as you.
- Your key stays in your browser; the server agent's key is saved encrypted and only its last 4 characters show again.
- A Manager sets up one server agent per project, with a monthly token budget that starts at 2,000,000.
- AI work is listed with who triggered it, who paid, the model and the tokens; a waiting piece says why.
- An outside AI app connects by address with a pasted token or, where AI is on, a sign-in.

## Who uses it

| Who | What they do here |
|---|---|
| Everyone who signs in | Add a model key, ask the assistant, connect and revoke an outside app |
| Members | See AI work, run a waiting piece on their own key, cancel and retry |
| Managers | Set up, check, switch off and remove the project's server agent |
| Operators | Switch AI on for an installation |

## How it fits together

- **Your own key** — a key from your account with Anthropic, OpenAI, Google or OpenRouter. What you start runs on it.
- **Assistant** — the panel behind **Ask**. It acts as you.
- **Outside app** — your own AI app, such as a desktop assistant.
- **Server agent** — the project's own AI, set up by a Manager, for work nobody is at the keyboard for.
- **AI work** — a stored piece of AI work and what it cost.

```mermaid
flowchart LR
  operator["Operator switches AI on"] --> person["You add your key"]
  person --> ask["You ask the assistant"]
  operator --> app["You connect an outside app"]
  operator --> manager["Manager sets up the server agent"]
  manager --> work["AI work: the check"]
  work --> member["Member runs waiting work"]
```

The check is one piece of AI work; [writing what to check](release-packs.md) and [a digest](home.md) are others.

## For everyone who signs in

### Add your model key

**Where:** your name menu › **AI key**

1. Paste the key into *Key*. The page says which vendor it recognised.
2. Pick a *Model*.
3. Tick **Remember on this device** to keep the key after you close the tab.
4. Choose **Test and save**.

**What happens next**

- The key is tried against its vendor, and saved only if it works: "Your key works and is saved in this browser."
- The page shows the vendor, the model and the last 4 characters. **Forget key** removes it.
- If you came from the assistant panel, you go back to that screen with the panel open.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The key is from none of the 4 vendors | "This does not look like a key from Anthropic, OpenAI, Google or OpenRouter." | Use one of those |
| The installation offers no model for that vendor | "This instance offers no model for that vendor." | Use another vendor's key |
| The vendor refuses the key | "Your key was refused. The model vendor did not accept it. Check the key, or add another." | Check it |
| The vendor account has no quota | "Your key’s quota is used up. Top up your account with the vendor, or add another key." | Top up |

### Ask the assistant

For a question or a change, on any screen.

**Where:** **Ask** in the top bar, or ⌘J (Ctrl+J)

1. Type your question under *Ask the assistant*.
2. Press Enter, or choose **Send**. Shift+Enter starts a new line.
3. Read the answer as it arrives. **Stop** ends it.
4. Choose **New conversation** to start again.

**What happens next**

- The panel says which model vendor your question goes to, under your own account.
- It lists each thing the assistant looked up or changed, as working, done or refused.
- On a project's screens it acts in that project. On a test case, run or document page it also knows which one you are looking at.
- A change it makes is made as you and recorded so it can be told from your own click. It asks for no confirmation.
- The product stores neither your question nor the answer. The conversation is lost when you reload or close the tab.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You have no key | "The assistant runs on your own model key, and you have none here yet." | Choose **Add your key** |
| More than 20 messages in a minute | "Too many messages. Wait … seconds, then try again." | Wait |
| The product's tools cannot be reached | "The app’s tools could not be reached. Try again shortly." | Try again |
| The assistant service is down | "The assistant is unavailable. Try again shortly. The rest of the product is not affected." | **Try again** |
| The vendor cannot answer | "The model vendor could not answer. Try again shortly." | **Try again** |

> [!NOTE]
> On an issue's own page the assistant is not told the project. If you are on more than one project, it cannot read that issue. Ask from the project's board or list instead.

### Connect an outside app

Your own AI app can use the address with a [token you paste](identity-access.md#connect-an-ai-assistant), even with AI off, or sign in as below where AI is on.

**Where:** **AI assistants** › **Connect by address**

1. Copy the *Address* and give it to your app, with no token.
2. Your app sends you to **Allow an assistant**. Sign in if asked.
3. Check where you will be sent back to and what the app calls itself.
4. Pick the *Project*.
5. Leave **May also change things** ticked, or clear it to let the app only read.
6. Choose **Allow** or **Deny**.

**What happens next**

- The app works as you in that one project, with a Member's reach, for 90 days.
- It shows under **Connected apps** with its project, whether it may change things and when it was last used.
- A token named after the app and you also appears in your assistant list.
- If you choose **Deny**, you go back to the app and nothing is connected.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The request is old or unknown | "This request has expired or does not exist. Nothing was allowed. Start the connection again from the assistant." | Start again from your app |

### Revoke an outside app

**Where:** **AI assistants** › **Connected apps** › **Revoke**

1. Choose **Revoke** beside the app and confirm.

**What happens next**

- The app's next call is refused. What it already did stays.
- A connection whose token was revoked elsewhere reads "Needs reconnecting".

## For Members

### See the project's AI work

**Where:** project › **More** › **AI work**

1. Open the list. The newest is first, 50 to a page.
2. Read *State*, *Triggered by*, *Paid by*, *Model* and *Tokens*.

**What happens next**

- The line above the list says whether the server agent is "Not set up", "Set up and on", "Switched off" or "Key refused".
- A waiting piece gives its reason: "No server agent is set up", "The server agent is switched off", "The server agent’s key was refused" or "This month’s budget is spent".
- [Writing](release-packs.md), [a proposal](story-refinement.md), [suggested cases](release-cases.md) or [a digest](home.md) you asked for waits with "It needs a person to run it".
- A check shows who started it under *Triggered by*.

### Run waiting work on your own key

Use it when a piece is waiting or queued.

**Where:** project › **More** › **AI work** › **Run on my key**

1. Choose **Run on my key** on the row. With no key saved, choose **Add your key** first.

**What happens next**

- The work starts and you may close the browser.
- It is recorded as paid by you, and the server agent does not also run it.
- It runs as you, with what you can see.
- If your key is refused, the work goes back to the list, where the server agent may pick it up.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Someone or the server agent took it first | "This work was already taken. Someone else, or the server agent, got there first. The list has been refreshed." | Nothing |
| Your key or its model cannot be used | "Your key was refused." or "That model is not available here." | Check your key |
| You may not contribute to the project | The buttons are greyed out | Ask a Manager |

### Cancel or retry AI work

**Where:** project › **More** › **AI work**

1. Choose **Cancel** on a waiting, queued or running piece, or **Retry** on a failed one.

**What happens next**

- A cancelled piece never reads "Done". Changes already made stay, and tokens already used are counted.
- A retried piece starts again with 3 attempts. Its earlier tokens stay.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The work has already ended | "Only a waiting or running job can be cancelled." | Nothing |
| The same work is already open again | "Only a failed job can be retried, and not while the same work is already open." | Wait for the open one |

## For Managers

### Set up the server agent

**Where:** project settings › **Server agent**

1. Pick the *Model*. The list is grouped by vendor.
2. Paste the vendor's *Key*.
3. Set the *Monthly token budget*. It starts at 2,000,000.
4. Leave **Switched on** and **Daily digest** ticked, and choose **Save**.

**What happens next**

- The key is saved encrypted. Only its last 4 characters show again.
- Leave *Key* empty on later saves to keep it. A new key clears a refusal.
- The agent works in this project only, with a Member's reach, and belongs to no person's account.
- The page shows the tokens used this month against the budget (see *How it is calculated*).

**Example** — 1,990,000 of 2,000,000 tokens are used, so one more check starts. It takes 12,000, and nothing new starts after it.

```
Used = 1,990,000 + 12,000 = 2,002,000
```

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You are not a Manager | "Only a Manager of … can set up its server agent." | Read its state on **AI work** |
| No key on the first save | "Paste a key." | Paste one |
| Another vendor's model, same key | "A different vendor needs its own key." | Paste that vendor's key |
| Budget outside 1,000 to 1,000,000,000 | "At least 1,000 tokens." or "At most 1,000,000,000 tokens." | Change it |

### Check the server agent

**Where:** project settings › **Server agent** › **Check**

1. Choose **Check**.

**What happens next**

- The agent is asked to name the project, on the project's key.
- The result shows the state, the model, the tokens and what the agent said.
- If it cannot run, the result gives the waiting reason.
- While one check is open, choosing **Check** again follows the same one.
- The result panel is gone after a reload. The work stays on **AI work**.

### Remove the server agent

**Where:** project settings › **Server agent** › **Remove**

> [!WARNING]
> Removing deletes the key and the settings. Waiting work stays listed.

1. Choose **Remove**, then confirm.

**What happens next**

- Waiting work can still be run on a person's own key.

## For operators

### Switch AI on

AI is off on a new installation. Follow "Switching AI on" in the deployment notes: 2 switches, 4 secrets, 1 sign-in for the assistant service and 1 proxy setting.

**What happens next**

- **Ask**, **AI key**, **AI work**, **Server agent** and **Connect by address** appear.
- With AI off, none of them shows; everything else, a pasted token included, works.
- The installation's configuration lists the models offered.

## What happens automatically

### The server agent takes waiting work

**When:** within about 5 seconds of a check waiting, while the agent is on, its key is accepted and budget is left.

**What people notice**

- The oldest work goes first and reads "Running", then "Done".

### A failed run is tried again

**When:** the model vendor or the tools fail during a run.

**What people notice**

- The work is tried again after 1 minute, then after 5. The third failure reads "Failed" with its reason code.
- A run that reaches its limit reads "Failed" and is not tried again by itself.
- A run that stops reporting becomes available again after 15 minutes, and that counts as an attempt.

### A refused server agent key

**When:** the vendor refuses the server agent's key or says its quota is spent.

**What people notice**

- The settings read "Key refused" with "Work is waiting: save a new key."
- The work goes back to waiting, and that run does not count as an attempt.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| AI is off until switched on | Off | *Switch AI on* | by a deployment setting |
| Messages to the assistant | 20 a minute, per person and project | *Ask the assistant* | no — fixed in the system |
| Models offered | Claude Sonnet 5.5, Claude Haiku 5.5, Claude Opus 5.5, GPT-6.2 Sol, Gemini 4 Neon, OpenRouter Auto | *Add your model key* | by a deployment setting |
| Outside connection by signing in | 1 project, 90 days, read or read and change | *Connect an outside app* | no — fixed in the system |
| The address | Takes a pasted token with the tools service on, a sign-in with AI on | *Connect an outside app* | by a deployment setting |
| Monthly token budget | 2,000,000 at first; 1,000 to 1,000,000,000 | *Set up the server agent* | on the Server agent screen |
| One run | 30 model steps, 200,000 tokens, 10 minutes | *A failed run is tried again* | no — fixed in the system |
| Attempts | 3, with waits of 1 and 5 minutes | *A failed run is tried again* | no — fixed in the system |

## How it is calculated

### Tokens used this month

```
Used = SUM(tokens in + tokens out) of the project's AI work counted to this month
A new run on the server agent can start only while Used < Budget
```

Where: *tokens in* and *tokens out* are what the vendor reports for each run; the month is the calendar month in universal time (UTC). Work counts to the month the server agent last started it. If a person later runs the same work, their tokens count there too.

A run already started finishes. Nothing new starts on the agent until the next month or until a Manager raises the budget.

## See also

- [Identity & Access](identity-access.md) — connect an app with a token you paste

## Open questions

Questions for the product owner.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Should the assistant be told the project on an issue's own page? | With more than 1 project, they cannot ask about that issue | |
| Q2 | When a person's own run fails or their key is refused, should the server agent be allowed to pick the work up? | The project then pays for work a person chose to pay for | |
| Q3 | Should cancel, retry and run be recorded in the project's history? | They are not | |
| Q4 | Should the server agent's budget count a person's run of work the agent had started? | The month can read higher than the agent spent | |
| Q5 | Should signing out everywhere or changing a password end outside connections? | They go on until revoked | |
| Q6 | Should a read-only, never-delete limit also hold outside the assistant and tools service? | That service keeps it, not the permissions | |
| Q7 | Who decides the model list, and how often is it reviewed? | Only the Anthropic models have been run against a vendor | |

## About this document

**Created:** 2026-12-22
**Last updated:** 2026-12-26
**Describes:** the product as it was on 2026-12-26
**Screenshots:** pending — this run had no gateway image on the machine and no package token in its shell to build one

<!-- guide · id: AREA-013 · owner: product:doc-business-model · source: documenter @ 97d662e7 · models: ENT-005 · spec: 2026-12-20-connect-ai-design, 2026-12-20-area-packs-design, 2026-12-20-test-cases-by-area-design, 2026-12-20-what-happened-design · audience: shareable -->
