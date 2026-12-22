# What was delivered — Connect AI

A person can add their own model key and ask an assistant on any screen. A Manager can give a project a server agent, and an outside AI app can connect by address.

AI is off until an operator switches it on. Nothing has run against a real model vendor beyond a check of Anthropic by the owner, or against a real outside app, and nothing is deployed.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Everyone | Add and test a model key, pick a model, and keep the key in the tab or on the device | [Add your model key](../business-model/areas/connect-ai.md#add-your-model-key) |
| AC2, AC3 | Everyone | Ask the assistant from any screen and read the answer as it arrives; with no key, be offered one | [Ask the assistant](../business-model/areas/connect-ai.md#ask-the-assistant) |
| AC4, AC5, AC6, AC7 | Everyone | Rely on AI having at most a Member's reach, deleting nothing, seeing only what you see, and its changes being told apart from your own | [Ask the assistant](../business-model/areas/connect-ai.md#ask-the-assistant) |
| AC8, AC9, AC11 | Managers | Set up, change, switch off and remove a server agent whose key never shows again | [Set up the server agent](../business-model/areas/connect-ai.md#set-up-the-server-agent) |
| AC10 | Managers | Check the server agent and see the model, tokens and result, or why not | [Check the server agent](../business-model/areas/connect-ai.md#check-the-server-agent) |
| AC12, AC20 | Members | See each piece of AI work, why it waits, who triggered and paid, the model and the tokens | [See the project's AI work](../business-model/areas/connect-ai.md#see-the-projects-ai-work) |
| AC13, AC14 | Members | Run a waiting piece on their own key; it runs once, and an abandoned run is free again after 15 minutes | [Run waiting work on your own key](../business-model/areas/connect-ai.md#run-waiting-work-on-your-own-key) |
| AC15, AC16 | Managers | Cap the month's tokens; one run stops at 30 steps, 200,000 tokens or 10 minutes | [How it is calculated](../business-model/areas/connect-ai.md#how-it-is-calculated) |
| AC17 | Managers | See that a key was refused, with work held until a new key | [A refused server agent key](../business-model/areas/connect-ai.md#a-refused-server-agent-key) |
| AC18, AC19 | Members | Have a vendor failure tried twice more, retry a failed piece and cancel a waiting or running one | [Cancel or retry AI work](../business-model/areas/connect-ai.md#cancel-or-retry-ai-work) |
| AC21, AC22, AC23 | Everyone | Connect an outside app by address to one project, read only or with changes, and revoke it | [Connect an outside app](../business-model/areas/connect-ai.md#connect-an-outside-app) |
| AC24 | Everyone | Use the product unchanged, with no AI entry shown, where AI is off | [Switch AI on](../business-model/areas/connect-ai.md#switch-ai-on) |
| AC25 | Everyone | Ask without the question or answer being stored by the product | [Ask the assistant](../business-model/areas/connect-ai.md#ask-the-assistant) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| The address outside apps use | The tools service answered it with a pasted token, where an operator had switched it on | It belongs to the assistant service, which signs people in and asks their consent. The tools service is reachable only inside the installation; the command-line tool with a token is unchanged | Operators, anyone using a token over that address |
| Who can create an assistant token | Any sign-in, including another assistant's or a build pipeline's token | Only a signed-in person | Scripts that created tokens with a token |
| Changing your password, signing out your other sessions, linking a sign-in | An assistant token could call them | Only a signed-in person | Assistants |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC2 | Inside a project the assistant acts in that project and knows which card you are looking at | Not met on an issue's own page: the assistant is not told the project, so a person on more than one project cannot ask about that issue. The owner decides before AI is switched on for users |

## Before anyone outside the team is told

| Check | State |
|---|---|
| A real outside app, Claude and one more, connects over the public address | Not done |
| The owner signs off the security review | Pending |
| An existing installation is switched on: a new sign-in for the assistant service and four secrets | Not done |

Built and not yet tried: the automated build pipeline has not run, and no image for the deployment machines has been built. The narrow-screen, dark and screen-reader passes were not made. Six models are offered; only Anthropic's were run against a vendor. Screenshots are still to be taken.

## Known limits from the security review

| Limit | What it means |
|---|---|
| Read only, and never deletes, are kept by the assistant and tools services | The token itself can do what a Member can if it left those services |
| An outside app with its own address scheme | The consent page shows a name the app chose |
| The secret between the two services | It opens every company's waiting work and the server agent keys, so it is as sensitive as all the stored data |
| Signing out everywhere or changing a password | A 15-minute session credential runs out on its own; an outside connection goes on until revoked |
| Your key in the browser | The web app sends no content security policy |

The two high findings of the review were fixed. An installation that ran an earlier version should check for tokens created by tokens; the review gives the query.

## Questions this raised

7 new questions for the product owner — in [Connect AI](../business-model/areas/connect-ai.md#open-questions).

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 039 · source: documenter @ d4cacd93 · spec: 2026-12-20-connect-ai-design · criteria: AC1, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23, AC24, AC25 · audience: shareable -->
