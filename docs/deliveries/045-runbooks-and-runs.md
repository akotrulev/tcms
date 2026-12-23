# What was delivered — Runbooks run by an assistant and reported back

A tester's own assistant can now keep an area's runbook, run it and report back. The release shows per issue what was run, what was seen and what waits for a person.

Nothing has been seen working against a running installation: no screen, command or assistant tool, and no real assistant has run a prompt.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | Keep one runbook per area, and one for issues with no area: notes and tests that stay from release to release, run at every cut, limited to a stack or retired. Nothing is removed | [Add, retire or restore a test](../business-model/areas/runbooks.md#add-retire-or-restore-a-test) |
| AC2 | Members | Read every earlier text with who wrote it, when and whether by their assistant, restore one, and be told when somebody else saved first, keeping what they typed | [Read and correct a runbook](../business-model/areas/runbooks.md#read-and-correct-a-runbook) |
| AC3 | Members | Read and edit a runbook in the web app, with no AI connected | [Read and correct a runbook](../business-model/areas/runbooks.md#read-and-correct-a-runbook) |
| AC4, AC5 | Members | Copy one prompt that has their assistant read the sheet and runbook, start a run, show new and changed tests, run, report and finish. Starting takes an unowned part, is refused on another's and abandons an unfinished run | [Have your assistant run a part](../business-model/areas/release-runs.md#have-your-assistant-run-a-part) |
| AC6 | Members | See who ran what, on which build and environment, each result with what was seen and its files, the assumptions, the deviations and what was left behind | [Read a run](../business-model/areas/release-runs.md#read-a-run) |
| AC7 | Members, Managers | Attach files up to 100 MB to a result from the command line or an assistant. Their uploader or a Manager can remove them while the release is not closed | [Report a run from the command line or your assistant](../business-model/areas/release-runs.md#report-a-run-from-the-command-line-or-your-assistant) |
| AC8 | Members | Read each check line of a sheet with the tests that carry it and their latest result, and see which lines no test carries | [See what was run on an issue](../business-model/areas/release-runs.md#see-what-was-run-on-an-issue) |
| AC9 to AC13 | Members | Have a finished run read each issue failed, passed or not tested, record passed and not tested by itself, and leave failures and must-test screens for a person. A person's result is not replaced | [A finished run records what it can](../business-model/areas/release-runs.md#a-finished-run-records-what-it-can) |
| AC14 | Members | See on the release page how many issues wait and why, filter to them, and record from a run's result, choosing what they checked themselves | [Settle what waits for your check](../business-model/areas/release-runs.md#settle-what-waits-for-your-check) |
| AC15 | Members | Keep the first run when a second is made, see the newest finished run on each issue, and keep a result that a later "not tested" does not replace | [What is recorded and what waits](../business-model/areas/release-runs.md#what-is-recorded-and-what-waits) |
| AC16 | Members | Confirm or correct what a run assumed, and see what is unconfirmed. Only a signed-in person can | [Confirm or correct an assumption](../business-model/areas/release-runs.md#confirm-or-correct-an-assumption) |
| AC17 | Members | Report a run only with their own assistant or signed in. The product's own assistant, the server agent and build pipelines are refused | [Report a run from the command line or your assistant](../business-model/areas/release-runs.md#report-a-run-from-the-command-line-or-your-assistant) |
| AC18 | Members | Rely on a finished run not changing, and on a closed release's runs and files being read only | [A release is closed](../business-model/areas/release-runs.md#a-release-is-closed) |
| AC19 | Members | Keep runbook tests apart from test cases, which a test may name as links | [Read and correct a runbook](../business-model/areas/runbooks.md#read-and-correct-a-runbook) |
| AC20 | Members | Read a runbook and its runs, save notes and tests, and start, report and finish a run from the command line or an assistant | [Keep a runbook from the command line or your assistant](../business-model/areas/runbooks.md#keep-a-runbook-from-the-command-line-or-your-assistant) |
| AC21 | Members | Read a run's results and files on the issue page under a result that names the run, and have the assistant working the issue told them | [See what was run on an issue](../business-model/areas/release-runs.md#see-what-was-run-on-an-issue) |
| AC22 | Members | With AI on, have the writing of sheets given the area's runbook | [Entries are written at the cut](../business-model/areas/release-packs.md#entries-are-written-at-the-cut) |
| AC23 | Everyone | Be sure that nobody reads or changes a runbook, run or file of another company, or of a project they have no access to | [Runbooks](../business-model/areas/runbooks.md#rules-and-limits) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| The prompt | It told the assistant to take the part and report to the tester, who recorded each result | It starts a run and reports through the product. What passes is recorded by itself | Members |
| Who records a result | Only a signed-in person | Finishing a run also records passed and not tested, under the starter's name, "’s assistant, run n" | Members |
| Default test procedure | Seven steps | Nine steps, covering the run and the runbook. A stack's own procedure still replaces the steps, never the reporting part | Members, Managers |
| Cut release page | Owners, testing state and results | Also the waiting count and filters, a run's outcome on each row, and **Runbook** and **Runs** on an area | Members |
| What to check page | The sheet | Also each check line's tests, the part's runs and a **No screen shows it** switch | Members |
| Recording a result | Choose and write it | **Use this result** fills it from a run | Members |
| Release list | No runbooks | A **Runbooks** button | Members |
| Command line and assistants | No runbooks or runs | Six new commands and three new assistant tools; reading a sheet prints each check line's code | Members |
| Upgrading | — | One change, V41, is applied. It adds places for runbooks and runs, and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC9 | An issue passes only when no test carrying it was left out | A test reported "not run" holds the pass back. A carrying test the run never reports does not: if another passed test carries the same check lines, the issue passes |
| AC14 | The sheet page, like the release page, says which issues wait and why, counts them and filters them | Only the release page does. The sheet page shows test results and run links, not waiting marks |
| — | A finding from a run becomes a tracked issue to check, planned for a later feature | The assistant drafts findings for the tester to read and is told to create no issue |
| — | Runbook notes and test text written in the same editor as issues | A plain text box; no file can be pasted into it |
| — | A test pointed at a single check line in the web app | The web app adds a carried issue only as a whole, which proves none of its check lines. The command line and assistants can point at a line |
| — | A page listing a part's runs, and "running" leading to the run | **Runs** opens the What to check page, which lists them; "Run n running" is text only |
| — | A tester's typed result kept while reading the run | Following **From run n** leaves the panel and what was typed is lost. Accepted as minor |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, commands and assistant tools used against a running installation | Not done: each was tested against stand-ins, and the four tester journeys were never driven |
| A real assistant given the prompt and a runbook | Not done: the owner's first real release is the check |
| Whether a real AI model marks "No screen shows it" rightly | Not done: the prepared cases wait for the owner to run them |
| This delivery together with story refinement | The two were combined and built, and no test has run on them together |
| Two runs started or finished at the same moment, the operator measurements for saving, starting and finishing, and that a finish counts each issue once | No automated check |
| The product's installable image and the AI service's own build and checks | Not built or run |
| Other automated checks | Some from earlier deliveries fail and wait for the owner |
| Screenshots | **Screenshots:** pending |
| Runbooks a team keeps in files today | There is no import: paste the tests in by hand |

## Questions this raised

New questions for the product owner are in [Releases: runs of a part](../business-model/areas/release-runs.md#open-questions) and [Runbooks](../business-model/areas/runbooks.md#open-questions). Points from testing the design that nobody answered, as the product does them:

| Point | What happens today |
|---|---|
| A close-by-evidence issue a run carries, with no outcome given at the finish | It reads not tested |
| An issue named at the finish with no outcome, its tests passed | It reads not tested |
| One check line carried by a passed test and by one never reported | The line counts as passed |
| Which carried check lines a run uses | Those of the test text that was run, not of a later edit |
| Where waiting issues are counted and filtered | On the release page only |
| Which runbook tests the writing of sheets is given | Tests not retired, for the release's own stack or every stack |
| Who may write a runbook | The product's own assistant and the server agent are refused for runs, not for writing a runbook |

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 045 · source: documenter @ 4f341750 · spec: 2026-12-20-runbooks-and-runs-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23 · audience: shareable -->
