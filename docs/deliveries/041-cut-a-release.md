# What was delivered — Cut a release

A Manager can now cut a stack's open release, and testers get the cut release as one list by audience and area, with an owner for each area.

Nothing has been tried against a running installation or looked at in a browser.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC7, AC18 | Managers | Cut a stack's open release from the board or the release page, with the next release starting at the same moment. An earlier cut release may still be in testing | [Cut a release](../business-model/areas/release-testing.md#cut-a-release) |
| AC2, AC5, AC6 | Managers | See what goes to testing, what moves on and what needs a look before confirming. A list that changed underneath is refused | [Cut a release](../business-model/areas/release-testing.md#cut-a-release) |
| AC3 | Managers | Hold single issues back to the next release; a story takes its tasks with it | [Cut a release](../business-model/areas/release-testing.md#cut-a-release) |
| AC4 | Managers | See merged work waiting outside the release, with why, and add it | [Add merged work that is waiting](../business-model/areas/release-testing.md#add-merged-work-that-is-waiting) |
| AC9, AC10, AC14 | Members | Read a cut release by audience and area with plain summaries, filter and search it, and find their own areas | [Read a cut release](../business-model/areas/release-testing.md#read-a-cut-release) |
| AC11 | Members | Set or clear who tests each area. An area starts with the owner it had in the stack's previous cut | [Take or give an area](../business-model/areas/release-testing.md#take-or-give-an-area) |
| AC12, AC13 | Members | Work an area of more than 9 issues as parts, move issues between parts and name a part | [Arrange the parts of an area](../business-model/areas/release-testing.md#arrange-the-parts-of-an-area) |
| AC13 | Managers | Change how large a part may be, or turn splitting off | [Set how large a part may be](../business-model/areas/release-testing.md#set-how-large-a-part-may-be) |
| AC15 | Members, Managers | Read a cut release, set owners and move issues from the command line or through an assistant; cut from the command line | [Do the same from the command line or your assistant](../business-model/areas/release-testing.md#do-the-same-from-the-command-line-or-your-assistant) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| Undoing a cut | No release could be cut | A cut is not undone | Managers |
| Deleting an issue | Possible whatever release it was in | An issue in a cut or closed release cannot be deleted. The web app and the other tools offer no deletion of issues, so this meets requests made to the product directly | People who script against the product |
| The page of a cut or closed release | Two lists, in the release and targeting | One list by audience and area | Everyone reading releases |
| The board | A release stayed open for good | A cut release's finished cards leave *In release* | Members |
| Archiving a stack | No stack ever had a cut release | A stack with a cut release cannot be archived, and no screen closes a release | Managers |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC8 | A cut release's list does not change | Nothing joins it and nothing in it can be deleted, but a task can still be moved under another story, or out of one, which changes the rows the release lists |
| AC15 | A Manager's command line cuts a release | The command exists, but a Manager cannot get a token of their own that may cut. A Company Admin has to issue one with the Manager role, and the release then names that Company Admin as the person who cut it |
| AC16 | Each issue's history says it was cut, held back or moved to the next release | The changes are recorded in the project's audit trail, which Managers read. The issue's page shows no history |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistants used against a running installation | Not done: each was tested against stand-ins |
| The same moment as a cut: moving, editing, holding or deleting an issue, or two people changing owners | Only a merge arriving during a cut was tried |
| The signals operators get about a cut and about a change of owners or parts | No automated check covers them |
| Small gaps accepted for now | A part's name cannot be changed while its owner has left the project. Running the command-line cut again after a lost answer cuts the next release. A closed release imported after a cut leaves the next cut no owner to carry |
| Automated checks | Those of this feature pass. Fourteen from earlier deliveries fail and wait for the owner |
| Screenshots | **Screenshots:** pending |

## Assumed until the owner says otherwise

| Question | Assumption |
|---|---|
| Can a cut be taken back? | No: the cut release is tested as it is |
| May any Member set any area's owner? | Yes |
| Is anyone told at the cut? | No message is sent |
| How large may a part be to start with? | 9 issues |

## Questions this raised

6 new questions for the product owner — in [Cut a release and share out its testing](../business-model/areas/release-testing.md#open-questions).

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 041 · source: documenter @ efbc4415 · spec: 2026-12-20-cut-a-release-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18 · audience: shareable -->
