# What was delivered — The three-column board

A team can now follow all its building work on one board, from To do to In release, and refine rough epics and stories on a second one.

## New — what people can do now
| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Everyone | Open a project's two boards: **Board** (To do, Working, In review, In release, with Working and In review under **In progress**) and **Refinement** (New, Refining, Ready) | [Read the board](../business-model/areas/boards.md#read-the-board) |
| AC2 | Everyone | Keep every issue through the upgrade, each in the column its old status matched, with a blocked issue in Working carrying the mark | [Is there still a Blocked column, or a testing board?](../business-model/areas/boards.md#is-there-still-a-blocked-column-or-a-testing-board) |
| AC3 | Members | Create an issue from the **+** on a column; an epic or story starts in New and any other type in To do, and nothing is created finished | [Create an issue from a column](../business-model/areas/boards.md#create-an-issue-from-a-column) |
| AC4 | Everyone | See only epics and stories on **Refinement**, and no epics on **Board** | [Refine a story](../business-model/areas/boards.md#refine-a-story) |
| AC5 | Members | Move a card between To do, Working, In review and In release by dragging, from the keyboard or from the card's **Move to** menu | [Move a card](../business-model/areas/boards.md#move-a-card) |
| AC6 | Members | Move a card into **In release** and put the issue in its stack's open release, shown under the stack's name and version; moving it out takes it out and leaves it in the column chosen | [Put work in a release](../business-model/areas/boards.md#put-work-in-a-release) |
| AC7 | Members | See one group in In release for each active stack's open release, empty ones included; a card with no stack dropped on a group takes that stack | [Put work in a release](../business-model/areas/boards.md#put-work-in-a-release) |
| AC8 | Members | Be asked for a stack, or **Done without a release**, when a card with no stack is dropped on In release and the project has several active stacks | [Put work in a release](../business-model/areas/boards.md#put-work-in-a-release) |
| AC9 | Everyone | See finished work that is in no release under **No release** for 14 days | [Read the board](../business-model/areas/boards.md#read-the-board) |
| AC10 | Members | Add an issue to a release from the issue or the release page and see its card move to In release; take it out and it moves to Working | [Put work in a release](../business-model/areas/boards.md#put-work-in-a-release) |
| AC11 | Members | Be stopped from moving their own issue into In release, by any path, while review before closing is on | [Move a card](../business-model/areas/boards.md#move-a-card) |
| AC12 | Members | Mark a card Blocked with a reason, see the mark and reason on the card and the issue, unblock it, and filter the board and the issue list to blocked issues; the Blocked tile of **My work** counts them | [Block a card and unblock it](../business-model/areas/boards.md#block-a-card-and-unblock-it) |
| AC13 | Members, build pipelines | Move a card by column or status, name a stack for In release, block and unblock from the command line and through an assistant, under the same rules as the person | [Use boards from the command line](../business-model/areas/boards.md#use-boards-from-the-command-line) |
| AC14 | Everyone | Read a card that shows type, key, title, priority when critical or high, assignee, stack, target release, epic, labels, sub-task progress, due date, AI eligibility and the Blocked mark, with no estimate and no test results | [Read the board](../business-model/areas/boards.md#read-the-board) |
| AC15 | Managers | Rename, add and remove columns, set a work-in-progress limit and group the board; rename the four statuses that hold a role, which cannot be removed | [Change the statuses](../business-model/areas/boards.md#change-the-statuses) |

## Changed — what works differently
| What | Before | Now | Who notices |
|---|---|---|---|
| Statuses | Eleven, including Ready to develop, Ready for test, In test, Ready to deploy and Rework | Six: New, Refining, To do, Working, In review and Done | Everyone |
| Boards | A PM board, a Dev board and a QA board | Two: **Board** and **Refinement**; the Done column is called In release | Everyone |
| Blocked | A column on every board, with the card remembering where it came from | A mark with a required reason on a card that stays in its column; finishing the issue clears it | Members |
| Testing | Three statuses and a QA board with linked cases and results on the card | No testing statuses; the cards show no test results | Members |
| Done | Only the PM board had it, as a count strip | In release, with a group per stack's open release and a group for work in none | Members |
| Release and status | A release was changed on the issue or the release page, and the card did not follow | Moving a card into In release or out changes the release, and **Add to release** or taking an issue out moves the card | Members |
| The card | Estimate, readiness signals, linked cases and the result bar | Estimate and results are gone; readiness signals show on **Refinement** | Members |
| Existing issues | Spread over eleven statuses | Converted on upgrade: New and Refining stayed; In progress and Rework became Working; Ready to develop became To do; the three testing statuses became Done in no release; a blocked issue is in Working with the mark and the reason “Blocked before the upgrade” | Everyone |
| Settings → Workflow | A switch for the blocking status | No switch; a status with a role shows a badge and cannot be removed | Managers |
| Command line and assistants | A move named a status or a column of three boards | Block and unblock commands are new, the board move command takes a stack for In release, and the board and issue lists take a blocked filter | Members, build pipelines |

## Not delivered
| Criterion | What was planned | What the product does today |
|---|---|---|
| AC7 | A card with another stack goes to its own group and the person is told | The web app does this and shows “WEB-7 belongs to Main, so it went to Main 1.0.0.” The command line, an assistant and any script that name a different stack are refused with “That release belongs to another stack, and an issue targets only its own stack's open release.” |
| AC8 | A move by an assistant or a script that names no stack is done without a release “and says so” | The command line and the assistant say so in words; a script reading the card's answer finds the stack and the release empty and no message |
| AC9 | Issues in a cut or closed release are not on the board, and one moved back to Working stays in its release | The board does not list the finished cards of a release that is not open, but nothing can cut a release yet, so no one can see it |

## Questions this raised
7 new questions for the product owner — in [Boards](../business-model/areas/boards.md#open-questions).

## Not verified
- No one has used a real mouse or keyboard on the board. The walk dispatched pointer and key events, and it found and fixed a keyboard drag that never landed on a card.
- Moving a card as a Member was walked, but the issue page's Blocked banner, the Blocked filter and refinement were walked as a Manager only.
- The Boards settings screen was not used; a column's name, a work-in-progress limit and the grouping were set another way and the board showed them.
- A project with one active stack, a project with none and a narrow window were not looked at.
- The upgrade has run on test data only, not on a copy of a deployed instance.
- The disabled **Remove** of a status that holds a role carries its reason where a mouse never shows it.
- The in-app user guide still describes the three boards, the Blocked column and Done as the PM board's, and says Ready to deploy is the tester's last word. It is out of date and is not changed by this plan.
- Seven rows of the test plan are covered by tests that do not name the row, so a search by its number finds nothing.
- Twenty-two assumptions of the test plan wait for the product owner, and each holds the plan's reading. They include which stack a move names, who is told when a card has none, and how a Manager's own statuses were converted. The plan's last check, that each of them is answered or accepted, is not ticked.
- The screens are not captured: the lab runs the main line, which does not hold this plan yet.

## About this document
**Delivered:** 2026-12-21
**Describes:** the product as it was on 2026-12-21

<!-- delivery · plan: 037 · source: documenter @ 8de907bc · spec: 2026-12-20-three-column-board-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15 · audience: shareable -->
