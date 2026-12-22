# What was delivered — Issues that ship together

A Member can now say that an issue needs an issue of another stack. A Manager is warned before a cut leaves the needed one behind, and can cut both releases at once.

Nothing has been tried against a running installation or looked at in a browser.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC3, AC4 | Members | Say that an issue needs an issue of another stack, from either of the two, see it on both and remove it. An issue can have several, and two can need each other | [Say that an issue needs another](../business-model/areas/release-needs.md#say-that-an-issue-needs-another) |
| AC2 | Members, build pipelines | Add, read and remove needs from the command line. An assistant adds and reads them, and removes one where its app can ask the person to confirm | [Work with needs from the command line or your assistant](../business-model/areas/release-needs.md#work-with-needs-from-the-command-line-or-your-assistant) |
| AC5 | Members | Read on a board card what the issue needs and what needs it, with “behind” in words | [See needs on the board](../business-model/areas/release-needs.md#see-needs-on-the-board) |
| AC6 | Members | See which needed work has not got as far as the issue waiting for it | [When a need is behind](../business-model/areas/release-needs.md#when-a-need-is-behind) |
| AC7, AC11, AC12 | Managers | See on the cut page what would go to testers without what it needs, and why. Add a finished needed issue to its release from there | [Check what a cut would leave behind](../business-model/areas/release-needs.md#check-what-a-cut-would-leave-behind) |
| AC8, AC14 | Managers | Cut without a needed issue after saying so. A need added since the page was read refuses the cut, and the audit record names what was left behind | [Cut without what is needed](../business-model/areas/release-needs.md#cut-without-what-is-needed) |
| AC9, AC10 | Managers | Cut several stacks' releases in one confirmation, each with its own hold-backs, next version and date. All are cut or none, and the warnings follow the choice | [Cut another stack's release with it](../business-model/areas/release-needs.md#cut-another-stacks-release-with-it) |
| AC13 | Members | Read on a cut or closed release what each issue and task needs, with behind ones marked | [See what a cut release needs](../business-model/areas/release-needs.md#see-what-a-cut-release-needs) |
| AC15 | Managers | Cut several stacks from the command line, after being told what would be left behind | [Cut several stacks from the command line](../business-model/areas/release-needs.md#cut-several-stacks-from-the-command-line) |
| AC16 | Everyone | A need whose other issue was deleted or became an epic is not shown and never warns | [Rules and limits](../business-model/areas/release-needs.md#rules-and-limits) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| A cut that leaves a needed issue behind | No issue could need another, so a cut said nothing | It goes ahead only after the Manager ticks **Cut without them**, or gives the matching option on the command line | Managers |
| A refused cut | The message did not name the release | When the product refuses one release, the message opens with its stack and version | Managers |
| Assistant apps | The tool that writes issues could delete nothing | It can remove a need, so it is marked as able to delete. An app that asks before using such a tool may ask before it changes an issue | People who connect their own assistant |
| Upgrading | — | One change, V37, is applied. It adds a place for needs and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC1 | Both issues' histories record a need added or removed | The project's audit trail records it against both issues, and Managers read that. The issue's page shows no history |
| AC15 | A Manager's command line cuts releases | The command exists, but a Manager cannot get a token of their own that may cut. A Company Admin has to issue one with the Manager role, and the releases then name that Company Admin |
| — | Marking a release as in production, or closing it, warns as a cut does | No screen marks a release as in production or closes one, so nothing warns there |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistants used against a running installation | Not done: each was tested against stand-ins |
| Two things at the same moment: two cuts, a cut and a change to an issue, two people adding one need | No automated check tries any of them |
| A joint cut while somebody changes an issue of one of those stacks | One of the two can fail, with nothing half-saved. A one-line change would avoid it and waits for the owner's answer |
| The assistant inside the product, which adds a need and cannot remove one | No automated check of this feature covers it, and that part's own tests did not run on the development machine |
| The signals operators get about needs and about cuts without them | No automated check covers them |
| One rule in three places | The server, the cut page and the command line each work out what a cut leaves behind. The server's answer decides |
| Small gaps accepted for now | From the command line a further stack takes its proposed version and no date. A done needed issue with no stack is offered nothing. A needing issue held back in an added release gets no note. **Cut without them** stays ticked until a new need appears. A card shows “behind” on **Needs** only. The audit screen does not show which needs a cut went without |
| Automated checks | Those of this feature pass. The ones that fail belong to earlier deliveries and wait for the owner |
| Screenshots | **Screenshots:** pending |

## Assumed until the owner says otherwise

| Question | Assumption |
|---|---|
| Does a need stop a move or a merge? | No: it warns at a cut |
| May a cut leave a needed issue behind? | Yes, after the Manager says so |
| May part of a joint cut go through? | No: all or none |
| Is anyone told about a need? | No message is sent |

## Questions this raised

7 new questions for the product owner. Six are in [Releases: issues that ship together](../business-model/areas/release-needs.md#open-questions). The seventh is whether a joint cut should take its turn in the same order as other changes to those stacks.

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 042 · source: documenter @ 81092f46 · spec: 2026-12-20-issues-that-ship-together-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16 · audience: shareable -->
