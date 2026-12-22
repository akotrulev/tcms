# What was delivered — Test and close a release

A Member can now record test results on a cut release, mark it as in production and close it, with what still fails moving to the next release.

Nothing has been tried against a running installation or looked at in a browser.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | Record passed, failed or not tested on an issue of a cut release, saying what was checked with **Screen checked** or **API only**. The release shows the result, who gave it and when | [Record a result](../business-model/areas/release-verdicts.md#record-a-result) |
| AC2 | Members, Managers | Paste, drop or pick screenshots, recordings and files into the note, up to 100 MB each. Whoever attached one, or a Manager, can remove it until the release closes | [Remove a file from a result](../business-model/areas/release-verdicts.md#remove-a-file-from-a-result) |
| AC3 | Members | Record again or clear without losing earlier results. Somebody else's newer result is shown before anything is saved over it | [Change or clear a result](../business-model/areas/release-verdicts.md#change-or-clear-a-result) |
| AC4 | Everyone | Trust that only a signed-in person records results, marks production, records a smoke test or closes. Assistants and build pipelines only read results | [Read results from the command line or your assistant](../business-model/areas/release-verdicts.md#read-results-from-the-command-line-or-your-assistant) |
| AC5, AC6 | Members | See a failed issue go back to Working with a mark on its card, read ready to re-test once done again, and pass it | [See why an issue failed](../business-model/areas/release-verdicts.md#see-why-an-issue-failed) |
| AC7 | Members | Read each release's results, notes and files on the issue's page. The assistant working the issue is told why it failed | [See why an issue failed](../business-model/areas/release-verdicts.md#see-why-an-issue-failed) |
| AC8, AC9, AC10 | Members | See counts overall and per audience, area and person, filter the list, and start testing an area, which reads To do, In test or Tested | [See where the release stands](../business-model/areas/release-verdicts.md#see-where-the-release-stands) |
| AC11 | Members | Copy the passed keys, or the failed and ready-to-re-test ones, in one press | [Copy the passed or failed keys](../business-model/areas/release-verdicts.md#copy-the-passed-or-failed-keys) |
| AC12 | Members, build pipelines | Mark an issue must-test, so its release cannot close until it passes | [Mark an issue must-test](../business-model/areas/release-verdicts.md#mark-an-issue-must-test) |
| AC13 | Members | Mark a release as in production after seeing what has not passed, and undo it until the release closes | [Mark a release in production](../business-model/areas/release-shipping.md#mark-a-release-in-production) |
| AC14 | Members | Record the smoke test in production, passed or failed, with a note and files | [Record the smoke test](../business-model/areas/release-shipping.md#record-the-smoke-test) |
| AC15, AC16 | Members | Close a release after reading what stops it and what happens to each issue that has not passed | [Close the release](../business-model/areas/release-shipping.md#close-the-release) |
| AC17, AC18 | Members | Find failed and ready-to-re-test issues in the next release, and read a closed release, which nothing can change | [Read a closed release](../business-model/areas/release-shipping.md#read-a-closed-release) |
| AC19 | Members | See which needed work would be left behind at production or closing, and take another stack's release the same step at once | [Close the release](../business-model/areas/release-shipping.md#close-the-release) |
| AC20 | Everyone | Read In production, and passed, failed and left, on the release list | [See where the release stands](../business-model/areas/release-verdicts.md#see-where-the-release-stands) |
| AC21 | Members | Read a cut release with its results and key lists, start an area and mark must-test from the command line or through an assistant | [Read results from the command line or your assistant](../business-model/areas/release-verdicts.md#read-results-from-the-command-line-or-your-assistant) |
| AC22 | Everyone | Reach only the releases, results and files of projects they were given | [Who uses it](../business-model/areas/release-verdicts.md#who-uses-it) |
| AC23 | Managers | Find in the audit trail who recorded each result, marked production, recorded the smoke test and closed | [Rules and limits](../business-model/areas/release-shipping.md#rules-and-limits) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| Readiness | Every release showed it, on its page and in the list | A cut or closed release shows testing in its place. The command line still prints readiness for one | Everyone |
| Failed work at closing | No screen closed a release | Failed and ready-to-re-test issues move to the stack's next release | Members, Managers |
| A failed result | No result could be recorded | A done issue goes back to Working | Developers |
| Release states | Open, Cut and, by import only, Closed | A cut release can read In production, and can be closed | Everyone |
| Needs | A need was behind by release stage, and only a cut warned | In production is a stage, a failed needed issue is behind, and production and closing warn too | Members, Managers |
| Archiving a stack | A stack that had been cut could not be archived | It can once that release is closed | Managers |
| Upgrading | — | One change, V38, is applied. It adds places for results, production and the must-test mark, which starts off, and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC16 | Closing is refused when the list it showed has changed | It is refused when different issues have not passed. An issue listed as to test and failed before you confirm is carried over, though the window said it stays. Marking production compares the same way |
| AC20 | Cut and closed releases show how many passed, failed and are left | A closed release counts 0 failed, because those issues moved on. They are listed on it as carried |
| AC12, AC23 | Each must-test change and each carry-over shows in the issue's history | The project's audit trail records them, and Managers read that. The issue's page shows results only. A mark set while creating an issue writes no record of its own |
| — | Results recorded over MCP or by an assistant, planned for a later feature | No assistant, command line or pipeline records one |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistants used against a running installation | Not done: each was tested against stand-ins |
| Two closes at the same moment | No automated check tries it; only a result recorded during a close is tried |
| The signals operators get, the record of a removed file and a result saved over another at once | No automated check covers them |
| Order of a closed release | It lists issues by audience and area, as a cut one does. One automated check expects number order and fails until the owner decides which is wanted |
| Other automated checks | Some from earlier deliveries fail and wait for the owner; one about file storage fails on a disk with under 5% free |
| Screenshots | **Screenshots:** pending |

## Questions this raised

New questions for the product owner are in [Releases: test a cut release](../business-model/areas/release-verdicts.md#open-questions) and [Releases: put a release into production and close it](../business-model/areas/release-shipping.md#open-questions). Five more are here.

| Question | What happens today |
|---|---|
| Should somebody who can see a project but not work on it read results? | Every role that sees a project can work on it, so the case does not arise |
| Should a pipeline read results for a whole release? | It reads them one issue at a time |
| Should a refused status move say why? | The result is kept, the status stays and nothing explains it |
| Is it enough that two closes at once are untried? | Each close locks its releases; no check tries two together |
| Should a carried issue stay listed after it is taken out of every release? | It leaves the carried list of the closed release |

The command line's view of a release does not list carried issues, so after a close its list of failed keys names none of them.

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 043 · source: documenter @ 1dc1f4e7 · spec: 2026-12-20-test-and-close-a-release-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23 · audience: shareable -->
