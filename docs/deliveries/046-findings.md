# What was delivered — Findings verified before they are logged

What a test run saw is now kept in the cut release as a full report. A person who checked it turns it, with one confirmation, into a new bug, a failed result on an existing bug or a comment on an open issue.

Nothing has been seen working against a running installation: no screen, command or assistant tool, and no real assistant has followed the new instructions.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | Record a finding against a run of a cut release, themselves or through their assistant; it gets a number, names who recorded it and shows on the release and the issue it was found in | [Write a finding from a failed result](../business-model/areas/release-findings.md#write-a-finding-from-a-failed-result) |
| AC2 | Members | See which parts of a report are missing; an incomplete one cannot be verified | [When a report is complete](../business-model/areas/release-findings.md#when-a-report-is-complete) |
| AC3 | Members | Attach files of up to 100 MB from the web app, the command line or their assistant, and see the files of the cited test result with them | [Complete or change a report](../business-model/areas/release-findings.md#complete-or-change-a-report) |
| AC4 | Members | List a release's findings and filter by status, kind, owner, area and stack; each issue shows what was found in it | [See what a release found](../business-model/areas/release-findings.md#see-what-a-release-found) |
| AC5 | Members | Assign a finding and add notes, including that a later run saw it again; notes stay as written | [Add a note or pass it on](../business-model/areas/release-findings.md#add-a-note-or-pass-it-on) |
| AC6 | Members | Verify a finding and log it as a new bug that carries the report, the files and the chosen priority, stack and area | [Log it as a new bug](../business-model/areas/release-findings.md#log-it-as-a-new-bug) |
| AC7 | Members | Record that the bug a finding was found in still fails; it goes back to Working and no second bug is made | [Record that the found-in bug still fails](../business-model/areas/release-findings.md#record-that-the-found-in-bug-still-fails) |
| AC8 | Members | See similar issues and findings first, and add the finding to an open issue instead | [Link a finding to an issue already open](../business-model/areas/release-findings.md#link-a-finding-to-an-issue-already-open) |
| AC9 | Members | Rule a question: a bug, saying what now decides it, or not a bug, with a reason | [Rule a question](../business-model/areas/release-findings.md#rule-a-question) |
| AC10 | Members | Close a finding as not a bug, not reproducible or a duplicate, and reopen it; nothing is deleted | [Close or reopen a finding](../business-model/areas/release-findings.md#close-or-reopen-a-finding) |
| AC11 | Members | Keep every decision a person's: assistants record and complete only on their person's runs, and pipelines and the product's own assistants write nothing | [Rules and limits](../business-model/areas/release-findings.md#rules-and-limits) |
| AC12 | Members | Work on one finding with others: the second person is told what the first did, and one finding never makes two bugs | [Log it as a new bug](../business-model/areas/release-findings.md#log-it-as-a-new-bug) |
| AC13 | Members | Close a release with findings still open, told how many, and keep working them afterwards | [A release is closed](../business-model/areas/release-findings.md#a-release-is-closed) |
| AC14 | Members | Have their assistant record full reports and questions, note what was already found and leave verifying to people | [Have your assistant record findings](../business-model/areas/release-findings.md#have-your-assistant-record-findings) |
| AC15 | Members | List, read, record and complete findings, attach files and add notes from the command line or their assistant | [Record findings from the command line or your assistant](../business-model/areas/release-findings.md#record-findings-from-the-command-line-or-your-assistant) |
| AC16 | Members | Give their assistant a logged bug with the report and its files | [Read the report behind an issue](../business-model/areas/release-findings.md#read-the-report-behind-an-issue) |
| AC17 | Members | See a run's findings on its page and write one from a failed result, already filled in | [Write a finding from a failed result](../business-model/areas/release-findings.md#write-a-finding-from-a-failed-result) |
| AC18 | Everyone | Rely on findings and their files staying inside their company and their projects | [Rules and limits](../business-model/areas/release-findings.md#rules-and-limits) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| What the copied instructions ask of an assistant | Draft bugs for the tester to read | Record findings in the product, note what is already there, never verify or log | Testers |
| The default test procedure | Ended with a step for drafting bugs | That step is gone; a stack's own procedure still gets the findings part | Testers, Managers |
| The release page | No trace of what a run saw beyond results | A count of findings to verify, a findings list and findings under each issue | Members |
| The run page | Results only | Also the run's findings, and a way to write one from a failed result | Members |
| Closing a release | The window said nothing about what testing found | It counts findings still to verify and never stops the close | Members |
| A closed release | Nothing on it could be changed | Its findings can still be completed, ruled, closed and logged | Members |
| An issue's page | No link to what testing found | Shows the findings it came from and those found in it | Members |
| Removing a run's file | Whoever attached it, or a Manager, until the release closed | Also refused once a logged finding cites that result | Members |
| Installing the version | No upgrade step for findings | One upgrade step, number 43, runs | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC4 | Findings are filtered by the issue they were found in, among the other filters | The findings list has no such filter on screen, on the command line or for an assistant. Each issue's page shows what was found in it |
| AC16 | An assistant working an issue failed by a finding is given the report | It is given the finding's number, title and what happened. The issue lists the files, and the full report is there when the assistant asks for that finding |

An issue's page also still offers **Remove** on a logged finding's files, and choosing it is refused.

## Before this counts as finished

| Item | State | What is needed |
|---|---|---|
| Automated checks | Twelve checks fail: eleven still expect the old instructions, or an earlier list of commands, and one expects a failed result on a bug to name a run that never reported on it | Your decision: move the earlier expectations to the new text, or keep them |
| Reaching the test installation | Four of those twelve run before every delivery, so nothing from this work reaches it as they stand | The same decision |
| Seen working | Screens, commands, assistant tools and the instructions have not been tried on a running installation | One walk through with a real release and a real assistant |
| Pictures in the guide | None | A running installation that holds these screens |

## Questions this raised

7 new questions for the product owner — in [Releases: findings from testing](../business-model/areas/release-findings.md#open-questions). Five more came from planning the checks:

| Question | How it works today |
|---|---|
| When two people log one finding, should the second be told that it changed, or that it is already logged? | Told it is already logged, with the issue |
| Should logging a finding be open to fewer people than creating issues? | Every project role can do both |
| Is the person who closed a question as not a bug the one who ruled it? | Yes, the page names them as ruling it |
| Should files still be added to an open finding after its release closes? | They can be added and not removed |
| Should an assistant remove its person's own file on a finding of a run somebody else started? | It cannot |

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 046 · source: documenter @ e28afccf · spec: 2026-12-20-findings-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18 · audience: shareable -->
