# What was delivered — Stacks, each with one open release

A project can now list its stacks, such as Backend and Frontend, and every stack always has one open release that people plan work into and move work in to.

## New — what people can do now
| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC3 | Managers | Add a stack with a name and an optional first version (1.0.0 unless another is typed), and see its open release on the release list; a name that differs from another only in capitals is refused | [Add a stack](../business-model/areas/stacks-setup.md#add-a-stack) |
| AC2 | Members, assistants, build pipelines | Are refused when they add, rename, reorder, archive or delete a stack | [Stacks: set up and retire](../business-model/areas/stacks-setup.md) |
| AC4, AC5 | Everyone | Start a new project with one stack, Main, and its open release 1.0.0; with no active stack the release list says to add one in Settings → Stacks | [A new project gets a stack](../business-model/areas/stacks-setup.md#a-new-project-gets-a-stack) |
| AC13 | Managers | Rename and reorder stacks; the releases, issues and repositories keep the stack under its new name | [Rename or reorder stacks](../business-model/areas/stacks-setup.md#rename-or-reorder-stacks) |
| AC14, AC15, AC16 | Managers | Archive a stack with an empty open release, unarchive it for a new open release with the next version, and delete a stack no issue ever carried | [Archive a stack](../business-model/areas/stacks-setup.md#archive-a-stack) |
| AC6, AC7 | Members, assistants, build pipelines | Set and clear the stack of any issue but an epic | [Tag an issue with a stack](../business-model/areas/releases.md#tag-an-issue-with-a-stack) |
| AC8, AC9, AC10 | Members, assistants, build pipelines | Plan an issue for its stack's open release, move it in and out, and have it follow a change of stack | [Plan an issue for the open release](../business-model/areas/releases.md#plan-an-issue-for-the-open-release) |
| AC11 | Members | Edit the open release's version, target date and description; a version only has to be unique within its stack | [Change the open release's version, date or description](../business-model/areas/releases.md#change-the-open-releases-version-date-or-description) |
| AC12 | Managers | Get the next version proposed when a stack is unarchived: 2.4.0 gives 2.5.0, v3.0 gives v3.1, 7 gives 8, nightly gives nightly-next | [The next version proposed](../business-model/areas/stacks-setup.md#the-next-version-proposed) |
| AC17 | Members | Read the release list grouped by stack, open first, then cut and closed, filtered by stack and state | [See the project's releases](../business-model/areas/releases.md#see-the-projects-releases) |
| AC18 | Members | Read a release's readiness and burn-up over the same issues, a story and its own tasks counted once | [What a release counts](../business-model/areas/releases.md#what-a-release-counts) |
| AC19 | Build pipelines | Post results that name a stack and a version; results with a version alone count when one stack has it, and the release says how many arrived without a stack | [Post test results that name a stack](../business-model/areas/releases.md#post-test-results-that-name-a-stack) |
| AC20, AC21 | Members | See one timeline lane per stack, the calendar with each stack's name, and an Open releases line per stack on the overview | [See the open releases on the timeline, calendar and overview](../business-model/areas/releases.md#see-the-open-releases-on-the-timeline-calendar-and-overview) |
| AC22 | Managers | Set a repository's stack on the Code repositories page | [Set a code repository's stack](../business-model/areas/stacks-setup.md#set-a-code-repositorys-stack) |
| AC23 | Members, Managers, assistants | List stacks, set an issue's stack, target the open release, move an issue in and read a release by stack and version from the command line and an assistant; a Manager adds and archives a stack from the command line | [Work with releases from the command line](../business-model/areas/releases.md#work-with-releases-from-the-command-line) |
| AC24 | Everyone | Cannot read or change a stack, release or issue of another company or of a project they hold no grant on | [Releases: planning work into each stack's open release](../business-model/areas/releases.md) |
| AC25 | Managers | Get each released version of a Jira import as a Closed release in an archived stack named Imported, and a report naming the unreleased versions | [An import files released versions](../business-model/areas/stacks-setup.md#an-import-files-released-versions) |

## Changed — what works differently
| What | Before | Now | Who notices |
|---|---|---|---|
| Making a release | A Member created releases by hand and a Manager marked them released | Nobody creates, deletes or publishes a release: a stack brings its open release, and there is no New release and no Mark released | Members, Managers |
| Release states | Planned and Released | Open, Cut and Closed; only Open can be reached until the cut and the close are built | Everyone |
| Existing releases | Each project had its own releases | Every release made before was removed on upgrade; the issues fell to no release, the test runs kept their version text, and each project received the stack Main with an open release 1.0.0 | Everyone |
| An issue's release | Named by its version | The issue has a stack, and the release is that stack's open release, either Targeting or In the release | Members, assistants |
| Test results | Counted for a release by version alone | May also name a stack; a version two stacks share counts for neither until the stack is named | Build pipelines |
| The overview | One Next release panel | An Open releases line per stack; the two release tiles read the nearest open release | Members |
| The burn-up of an open release | Withheld when every issue was assigned after the release was made | Drawn once the release has an issue, reading “In the release” against “Total scope”; a Closed release made by an import still has none | Members |
| Planning from the backlog | **Move to release** listed the project's releases | Lists each stack's open release, such as Backend 2.4, and sets the stack too | Members |
| Command line | Commands to create and publish a release, and to set an issue's release by its version | Gone; the stack commands and a command that sets an issue's stack and place in its release replace them | Members, Managers, build pipelines |
| Archived stacks on the release list | Not applicable | **Archived stacks** appears only once an archived stack has a release, because archiving deletes an empty open release | Managers |

## Not delivered
| Criterion | What was planned | What the product does today |
|---|---|---|
| AC23 | A command to post results that names the stack, and a results tool for assistants that takes it | The stack is named when a run is created, from the command line and from an assistant; there is no separate command or tool for posting results |
| AC25 | A Jira or Azure DevOps import files every released version | A Jira import does. An Azure DevOps import brings no versions, so it makes no release |
| AC18 | A release's burn-up for every release | A Closed release whose issues were all assigned after it was made has no burn-up, which includes a release closed by an import |

## Not verified
- A real pointer drag and a keyboard-only reorder of the stack order. The drag ran on synthetic events; the up and down arrows were used otherwise.
- The migration on a populated instance. It ran over staged releases with issues, runs and facts pointing at them, but no real instance was upgraded.
- A Closed release made by an import. The one in the walk-through was inserted by hand.
- The rollback after a failed save of a stack order, and a target made at the same moment as an archive.
- Six questions of the test plan await the product owner, and each holds the plan's assumption.
- They ask where an import report lists unreleased versions, what an import from the Microsoft tracker does, and what unarchiving does with no release left.
- They also ask what a delete does after an issue let go of the stack, and what a cut release's description may do.
- The last asks what results naming a stack that no longer exists count for.
- Branch coverage of the command-line tool and assistant packages was not measured again after their task; the figures of that task stand.
- Two integration tests were red when the plan's last task ran and belong to other plans.
- The default branch has since removed their cause and was merged; the suite was not run again.
- The screens were walked on a local stack, not on the lab, so the guides' screenshots are pending.

## Questions this raised
8 new questions for the product owner — in [Releases](../business-model/areas/releases.md#open-questions) and [Stacks](../business-model/areas/stacks-setup.md#open-questions).

## About this document
**Delivered:** 2026-12-20
**Describes:** the product as it was on 2026-12-20

<!-- delivery · plan: 036 · source: documenter @ 20ebedc7 · spec: 2026-12-20-stacks-and-open-releases-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23, AC24, AC25 · audience: shareable -->
