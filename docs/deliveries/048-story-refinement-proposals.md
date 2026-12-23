# What was delivered — Story refinement proposals

A Member can now ask for acceptance criteria and a breakdown of a rough epic or story, then accept, edit or reject each proposed item.

Nothing has been tried against a running installation or looked at in a browser, and no real AI model has written a proposal.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | Ask for a proposal from an epic's or story's page, or from its card on the **Refinement** board, with an optional note. It runs on a model key | [Ask for a proposal](../business-model/areas/story-refinement.md#ask-for-a-proposal) |
| AC2, AC4 | Members | Read proposed criteria, proposed issues and questions. The issue is unchanged and no issue exists until a person accepts | [Read what was proposed](../business-model/areas/story-refinement.md#read-what-was-proposed) |
| AC3, AC23 | Members | See sub-tasks of one stack each under a story, and stories or tasks under an epic. One proposal holds at most 15 criteria, 12 issues and 10 questions | [Rules and limits](../business-model/areas/story-refinement.md#rules-and-limits) |
| AC5, AC22 | Members | Let their own assistant, or the one in the product, file the same proposal and read what waits and was decided. Read the same from the command line | [Have your assistant propose a breakdown](../business-model/areas/story-refinement.md#have-your-assistant-propose-a-breakdown) |
| AC6, AC7, AC8, AC10 | Members | Accept one item, several or all, all or none. Criteria are added to the issue; tasks are created under it. Assistants, pipelines and the command line cannot | [Accept what is right](../business-model/areas/story-refinement.md#accept-what-is-right) |
| AC9 | Members | Edit any field first; what is added or created is what was on screen | [Edit an item before you accept it](../business-model/areas/story-refinement.md#edit-an-item-before-you-accept-it) |
| AC11 | Members | Reject an item so that it is not proposed again for that issue in the same words | [Reject an item](../business-model/areas/story-refinement.md#reject-an-item) |
| AC12, AC14 | Members | Have two tasks of different stacks linked when both are accepted, or remove the need first. The epic or story keeps its status, stack, assignee and release | [Accept what is right](../business-model/areas/story-refinement.md#accept-what-is-right) |
| AC13 | Members | Ask again later. The new round replaces what waited | [Ask again](../business-model/areas/story-refinement.md#ask-again) |
| AC15, AC16 | Members | With AI off, review what an assistant filed. After the issue is done or its release cut, reject what still waits | [Rules and limits](../business-model/areas/story-refinement.md#rules-and-limits) |
| AC17, AC18 | Members | Have a run that is given only the means to read the issue's proposal, file one and open a linked page, under instructions that treat all issue text as data | [Ask for a proposal](../business-model/areas/story-refinement.md#ask-for-a-proposal) |
| AC19 | Members | Reach proposals only in their own company and projects | [Rules and limits](../business-model/areas/story-refinement.md#rules-and-limits) |
| AC21 | Members | See how many items wait on each card of the **Refinement** board | [Boards](../business-model/areas/boards.md#refine-a-story) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| Epic page | No acceptance criteria shown | Lists them once it has any | Members |
| Card menu on **Refinement** | A card with nowhere to move had no menu | It has one, holding **Ask for a proposal**, with AI on | Members |
| AI work list | No proposal work | Shows **Propose criteria and tasks** | Members |
| Project audit | No proposal entries | Records each proposal filed, accepted and rejected | Managers |
| Assistant tools and commands | 54 tools | 56 tools and one more command, listed in the in-app guide | Members |
| Upgrading | — | One change, V40, is applied. It adds places for proposals and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC1 | The request runs on the asker's own key | While it waits, any Member with a key can run it. That Member pays, and the proposal reads as their assistant's |
| AC1 | The card and the page say why a request waits | A run that fails on a refused key says so as it happens. Later the card and page say only that it needs a person, or that it waits for a key |
| AC20 | The issue's history shows each proposal, who filed it, and who accepted or rejected what | The issue has no history view. The record is in **Project audit**, which a Member cannot open. The page shows the latest round and counts |
| AC21 | A card shows how many items wait | While a request is queued, running or waiting, the card shows that instead of the count |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistant tools used against a running installation | Not done: each was tested against stand-ins. No journey was driven against the server |
| Proposals written by a real model, including planted instructions and what is not repeated | Not done: 17 prepared examples wait for the owner to run them, then one real run |
| That the assistant in the product, asked in chat, files a proposal instead of creating issues | No automated check: it rests on the wording of the tool's description |
| The signals and log lines operators get | No automated check |
| Failing: four cases of the check TP-045 | They expect an explanation with a "not found" answer, and the product sends none on purpose. Their last point, that nothing changed, is never reached. The owner decides |
| Failing: 14 older server checks | Recorded by earlier deliveries and waiting for the owner |
| Failing: one older screen check, AC7 TP-007 of an earlier delivery | Fails alone as well as with the rest; recorded by an earlier delivery |
| Screenshots | **Screenshots:** pending |

## Questions this raised

6 new questions for the product owner are in [Story refinement](../business-model/areas/story-refinement.md#open-questions). Five more points from testing the design are here.

| Point | What happens today |
|---|---|
| Is a run held to the proposal firmly enough? | It is held by the three tools it is given. The product itself would accept another change made under its sign-in, within a Member's reach |
| Who is refused for lacking permission? | Every role that sees a project may propose and ask. Only a pipeline is refused asking, and it would be refused anyway as not a person |
| An epic in a project with no active stack | Its proposed tasks are listed under **Stories**, since neither has a stack |
| A sub-bar heading for a story on a board | Its menu offers **Ask for a proposal** but shows no waiting state |
| Accepting criteria | The story is sorted again, as after typing them, and may then be offered a stack |

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 048 · source: documenter @ 32caa305 · spec: 2026-12-20-story-refinement-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23 · audience: shareable -->
