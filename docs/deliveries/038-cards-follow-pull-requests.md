# What was delivered — Cards follow pull requests

A Manager can connect a GitHub repository. A pull request that names an issue now moves its card to In review when it opens and into the stack's open release when it merges.

No real GitHub delivery has yet reached the product. Everything below was proved with signed sample deliveries, and a person still has to see a real pull request move a real card.

## New — what people can do now
| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Managers | Connect a repository from the repository's row, see the address, the secret once and the one event to choose, and see Connected with the time of the last delivery after GitHub's test | [Connect a repository to GitHub](../business-model/areas/pull-requests.md#connect-a-repository-to-github) |
| AC2 | Managers | Replace the secret or disconnect a repository; a Member, an assistant and a build pipeline are refused, and the secret cannot be shown again | [Replace the secret](../business-model/areas/pull-requests.md#replace-the-secret) |
| AC3 | Managers | See that a delivery with a secret that does not match was refused; after a new secret or a disconnect, deliveries made the old way change nothing | [Disconnect a repository](../business-model/areas/pull-requests.md#disconnect-a-repository) |
| AC4 | Members | Have a ready pull request that names the issue in its title, branch or after a closing word move it to In review from New, Refining, To do or Working, and see it listed on the issue | [A pull request opens or changes](../business-model/areas/pull-requests.md#a-pull-request-opens-or-changes) |
| AC5 | Members | Have a draft move a not-started issue to Working, marking it ready move it to In review, and converting it back to draft move it to Working | [A pull request opens or changes](../business-model/areas/pull-requests.md#a-pull-request-opens-or-changes) |
| AC6 | Members | Have a merge into the repository's default branch put the issue in its stack's open release | [A pull request merges](../business-model/areas/pull-requests.md#a-pull-request-merges) |
| AC7 | Members | See a pull request that only mentions an issue, or any pull request of a revert, listed on the issue without moving it | [Start a branch that links itself](../business-model/areas/pull-requests.md#start-a-branch-that-links-itself) |
| AC8 | Members | Have one pull request that names several issues move each; a key of another project moves nothing, and an epic lists it without moving | [Start a branch that links itself](../business-model/areas/pull-requests.md#start-a-branch-that-links-itself) |
| AC9 | Members | Have a merge wait while a second delivering pull request is open, and the issue go into the release when the last is merged or closed; a merge never finishes the issue twice | [A pull request merges](../business-model/areas/pull-requests.md#a-pull-request-merges) |
| AC10 | Members | Have closing the only delivering pull request return an In review card to Working, reopening move it back, and editing the key out do the same and take it off the issue | [A pull request opens or changes](../business-model/areas/pull-requests.md#a-pull-request-opens-or-changes) |
| AC11 | Members | Keep a Done issue where it is: no pull request moves it back, and a repeat, a push or an edit that changes no key changes nothing | [A pull request opens or changes](../business-model/areas/pull-requests.md#a-pull-request-opens-or-changes) |
| AC12 | Members | See a merge into another branch than the default move nothing and show the branch it merged into | [Read an issue's pull requests](../business-model/areas/pull-requests.md#read-an-issues-pull-requests) |
| AC13 | Members | Have a merged issue with no stack take the repository's stack, else the project's only active one; with several it stays, marked Merged · needs a stack | [Finish an issue on a merge](../business-model/areas/pull-requests.md#finish-an-issue-on-a-merge) |
| AC14 | Members | See a merge of an assigned issue wait, marked Merged · needs a second person, when review to close is on; an unassigned issue goes straight in | [Finish a merge that is waiting](../business-model/areas/pull-requests.md#finish-a-merge-that-is-waiting) |
| AC15 | Members | See the card stay, marked Merged · needs a move, where the workflow has no step to Done | [Finish a merge that is waiting](../business-model/areas/pull-requests.md#finish-a-merge-that-is-waiting) |
| AC16 | Members | See the mark leave when the issue reaches a done status or enters a release by any path, or a new delivering pull request opens | [Finish a merge that is waiting](../business-model/areas/pull-requests.md#finish-a-merge-that-is-waiting) |
| AC17 | Members | Have an issue of a cut release that went back to Working return to Done in that release when its fix merges | [A pull request merges](../business-model/areas/pull-requests.md#a-pull-request-merges) |
| AC18 | Members | See each pull request's repository, number, title, state, author and link on the issue; the project's history records each link, change, move and wait with no person as its actor | [Read an issue's pull requests](../business-model/areas/pull-requests.md#read-an-issues-pull-requests) |
| AC19 | Members | Have a pull request from a fork move nothing until it is merged | [A pull request merges](../business-model/areas/pull-requests.md#a-pull-request-merges) |
| AC20 | Members | Copy a branch name carrying the issue's key, and read the branch name, the pull requests and the waiting mark from the command line and an assistant | [Start a branch that links itself](../business-model/areas/pull-requests.md#start-a-branch-that-links-itself) |
| AC21 | Managers | Rely on a repository's deliveries changing no issue of another project or company | [Connect a repository to GitHub](../business-model/areas/pull-requests.md#connect-a-repository-to-github) |

## Changed — what works differently
| What | Before | Now | Who notices |
|---|---|---|---|
| The pull request on an issue | One link typed by hand on a task, shown in its own panel | A *Pull requests* panel on a story or task lists every pull request GitHub reports; a link typed by hand shows once as “reported by hand” | Members |
| A repository's stack | A note that nothing read | Used when a merged pull request finishes an issue that has no stack, while that stack is active | Managers |
| The card | A Blocked mark only | Also a “Merged · needs a stack”, “needs a second person” or “needs a move” mark when a merge waits | Members |
| The command line and assistants | An issue showed no pull requests | The command-line issue read and the assistant's issue read give the branch name, the pull requests and the waiting reason; the board read marks a waiting card | Members, assistants |

## Not delivered
| Criterion | What was planned | What the product does today |
|---|---|---|
| AC11 | An event older than one already applied never undoes a person's move | An event no newer than the one already applied is ignored, so two events of one pull request stamped the same second count as one; a hand-sent open and merge need their times set apart |
| AC13–AC16 | The banner on the issue offers **Add to release**, after picking a stack | The banner explains the reason in words; the stack and the release controls in the issue's right-hand panel are where it is acted on |

## Tests awaiting a rewrite
Eight acceptance tests stay red by decision. The product does what the spec says, and a person has to rewrite each test; none is a missing criterion.

| Test | What it expects | What the product does today |
|---|---|---|
| A Manager's assistant lists, connects and disconnects (three tests) | The assistant is allowed | The assistant is refused, because it holds no permission to change settings |
| A build pipeline pinned to one project lists, connects and disconnects a repository of another project (three tests) | The pipeline is refused for lack of permission | The pipeline gets not found, because a credential pinned to one project reaches no other |
| A build pipeline pinned to one project reads an issue of another project | The pipeline reads it | The pipeline gets not found, for the same reason |
| A fork's pull request merged into another branch after a partner's merge | The fork's merge finishes the issue | The partner's merge had already finished it, so the fork's merge leaves the card where it is |

## Questions this raised
7 new questions for the product owner — in [Pull requests: cards follow the code](../business-model/areas/pull-requests.md#open-questions). One more reading, of what a repository's stack should do, is in [Stacks: set up and retire](../business-model/areas/stacks-setup.md#open-questions).

## About this document

**Delivered:** 2026-12-21
**Describes:** the product as it was on 2026-12-21

<!-- delivery · plan: 038 · source: documenter @ 2e535040 · spec: 2026-12-20-cards-follow-pull-requests-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21 · audience: shareable -->
