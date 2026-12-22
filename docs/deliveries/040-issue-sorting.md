# What was delivered — Issue sorting

Every issue can now say its area, its audience, its stack and in one line what changed, filled in by AI or by hand.

Nothing has been tried against a running installation, in a browser or with a real model.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC2, AC17, AC18 | Everyone | Have new and changed issues sorted without typing, in runs of up to 20. An issue changed during a run is sorted again | [Sorting](../business-model/areas/issue-sorting.md#sorting) |
| AC3, AC16 | Members | Queue every issue still missing a value, and run the work on their own key where there is no server agent | [Queue unsorted issues](../business-model/areas/issue-sorting.md#queue-unsorted-issues) |
| AC4, AC5, AC15 | Members | Set area, audience, stack and summary on the issue, and ask an assistant or the command line to do the same | [Check and correct how an issue was sorted](../business-model/areas/issue-sorting.md#check-and-correct-how-an-issue-was-sorted) |
| AC6, AC7, AC8, AC9 | Members | See which values are only suggested and confirm them in one action. Confirmed values and set stacks are left alone | [Check and correct how an issue was sorted](../business-model/areas/issue-sorting.md#check-and-correct-how-an-issue-was-sorted) |
| AC11, AC12 | Managers | Add a proposed area as it is or renamed, point it at an existing area, or dismiss it | [Decide a proposed area](../business-model/areas/issue-sorting.md#decide-a-proposed-area) |
| AC13 | Managers | Keep the Area and Audience lists. A new project starts with three audiences and no areas | [Keep the Area and Audience lists](../business-model/areas/issue-sorting.md#keep-the-area-and-audience-lists) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| Classification of test cases | **Feature**, with values under other values | **Area**, one flat list. A value that had a parent is named by its full path, such as "Payments › Refunds". Existing assignments are kept | Everyone who files or filters test cases |
| Reports | Failures by feature | The table reads "Failures by area", with "(no area)" for cases that have none | Readers of reports |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC2 | A change of an issue's type sorts it again | No screen or tool changes a type, so nothing happens on it |
| AC19 | The issue's history shows what sorting and each person changed | The changes are recorded in the project's audit trail, which Managers read. The issue's page shows no history |
| AC10 | Sorting changes nothing on an issue in a cut or closed release | The rule is there, but no release can be cut yet. Such an issue's stack would still read as suggested |
| AC4 | With AI off, no screen mentions sorting | The screens do not. A newly created issue is still marked as waiting behind them |
| AC21 | The instructions choose the right area and audience at least 80% of the time | Not measured: the evaluation is written and has not been run |

## Before this counts as finished

| Check | State |
|---|---|
| The evaluation of 30 issues, at 80% or more for area and for audience | Not run. The owner runs it with a model key |
| One real run: create an issue with a server agent connected and watch it get its four values | Not done |
| The screens, the command line and the assistants are used against a running installation | Not done: each was tested against stand-ins |
| The demo data and the packaged installation carry sorting | Not checked on a running installation |
| Automated checks for this feature | Five fail by decision and wait for the owner: the suggested stack in a cut release, the empty answer for a proposal nobody carries, and the waiting mark with AI off |
| One automated check of the module switches, from the earlier delivery | It fails for a reason unrelated to sorting |
| Screenshots | **Screenshots:** pending |

## Assumed until the owner says otherwise

| Question | Assumption |
|---|---|
| May a Manager still nest one area under another? | The screens offer no tree; nothing stops a request from outside the web app |
| Does the project overview's count by area change name behind the screen? | Only the label says Area |
| May a person still edit or confirm values on an issue in a cut or closed release? | The issue's ordinary edit rules apply |
| Does a suggested value count as missing for **Sort unsorted issues**? | No, only an empty one |

## Questions this raised

6 new questions for the product owner — in [Issue sorting](../business-model/areas/issue-sorting.md#open-questions).

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 040 · source: documenter @ f642756d · spec: 2026-12-20-issue-sorting-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20 · audience: shareable -->
