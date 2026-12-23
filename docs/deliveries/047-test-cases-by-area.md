# What was delivered — Test cases for each issue

A Member can now have test cases suggested or proposed for an issue, decide which belong to it, and test a release with their results beside it.

Nothing has been tried against a running installation or looked at in a browser, and no real AI model has written a suggestion.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | Ask for cases from a story's page, from a cut release's issue, or for a whole area of a release. Existing cases of the issue's area come back with a reason each | [Ask for test cases](../business-model/areas/release-cases.md#ask-for-test-cases) |
| AC2 | Members | Get a new case proposed where an acceptance criterion or a sheet check has none. It is not a test case until a person accepts it | [Decide what waits](../business-model/areas/release-cases.md#decide-what-waits) |
| AC3 | Members | Have it run on their own model key, or let their own assistant file the same. With AI off, linking, results, running and filling still work | [Read and file cases from the command line or your assistant](../business-model/areas/release-cases.md#read-and-file-cases-from-the-command-line-or-your-assistant) |
| AC4, AC6 | Members | Accept or reject each suggestion. Only a signed-in person can; assistants, pipelines and AI runs cannot | [Decide what waits](../business-model/areas/release-cases.md#decide-what-waits) |
| AC5 | Members | Accept a proposed case as filed, or edit it first. It becomes a draft case of the issue's area, linked to the issue | [Edit a proposed case before accepting it](../business-model/areas/release-cases.md#edit-a-proposed-case-before-accepting-it) |
| AC7 | Members | Keep the list short: a case already linked or decided is not suggested again, and an issue takes 20 waiting suggestions and 10 proposals | [Rules and limits](../business-model/areas/release-cases.md#rules-and-limits) |
| AC8, AC9 | Members | See on each issue of a cut release how many cases it has and how they did for that version and stack, a pipeline's results included | [See how the cases did in a release](../business-model/areas/release-cases.md#see-how-the-cases-did-in-a-release) |
| AC10 | Members | Fill the result of a done issue from its cases with **Use these results**, then choose what was checked and save | [Fill the result from the cases](../business-model/areas/release-cases.md#fill-the-result-from-the-cases) |
| AC11, AC12 | Members | Run an issue's or a part's cases as one test run for the release, continue an unfinished one, and override the approved-cases rule | [Run the linked cases](../business-model/areas/release-cases.md#run-the-linked-cases) |
| AC13 | Members | Test and close an issue with no case as before | [Testing a release](../business-model/areas/release-verdicts.md#record-a-result) |
| AC14 | Members | Read the cases and results of a closed release, where nothing can be suggested, run or filled | [See how the cases did in a release](../business-model/areas/release-cases.md#see-how-the-cases-did-in-a-release) |
| AC15, AC16 | Members | Have a run that is given only the means to read the issue, file suggestions and proposals, and search and open cases, under instructions that treat all text as data | [Ask for test cases](../business-model/areas/release-cases.md#ask-for-test-cases) |
| AC17 | Members | Reach suggestions, proposals and results only in their own company and projects | [Rules and limits](../business-model/areas/release-cases.md#rules-and-limits) |
| AC18 | Members | Read an issue's linked and waiting cases and a release issue's results from their assistant or the command line | [Read and file cases from the command line or your assistant](../business-model/areas/release-cases.md#read-and-file-cases-from-the-command-line-or-your-assistant) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| **Linked test cases** on an issue | Linked by hand only | Also **Suggest cases** and a **To review** list | Members |
| The result panel on a release | No test cases | A **Test cases** section, on the sheet page's panel too | Members |
| Rows of a closed release | A closed release offered nothing to open | A row with cases opens its list, to read only | Members |
| The page of a proposed case | Named no issue | Names the issue and why; accepting also links the case | Members |
| An assistant or pipeline trying to accept or reject a proposed case | Refused without saying why | Told that a signed-in person has to do it | Members |
| The command that lists an issue's cases | Its machine-readable output was a plain list of linked cases | It holds linked, waiting and proposed cases, and results when a release is named. A script that reads the old list stops working | Members, pipelines |
| Assistant tools | 59 | 61, listed in the in-app guide | Members |
| Downloading a company's data | No case suggestions | Includes them, with which token filed each | Operators |
| Upgrading | — | One change, numbered 42, is applied. It adds places for suggestions and for a proposal's issue, and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC1 | A Member asks from an issue's page | A sub-task's page has no list of linked cases and no **Suggest cases**. A sub-task listed on its own in a cut release has it in the result panel |
| AC3 | With no key the request waits and says why | It says so when asked. Later the page says only that it needs a person to run it |
| AC5 | A person can edit a proposed case before accepting it | If saving the decision fails half way, or a second reviewer accepts in between, the case is created as filed and the edit is lost |
| AC7 | A deprecated case is not suggested | It is not filed. A case deprecated after it was suggested stays waiting and can be accepted |
| AC7 | An issue never holds more than 20 waiting suggestions | A waiting suggestion of a case linked by hand takes no place. Unlinking that case brings it back, which can show more than 20 |
| AC9 | A result from before the issue was last done is not counted | When saving or clearing a result on the release moved the issue to done, such older results count |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistant tools used against a running installation | Not done: each was tested against stand-ins. No journey was driven against the server |
| Suggestions written by a real model, including planted instructions | Not done: 15 prepared examples wait for the owner to run them, then one real run |
| The signals operators get | No automated check |
| The reading of a release with many issues in a fixed number of steps | No automated check |
| The separate service that carries requests to the model provider, and the built product image | Its checks were not run here, and the image was not built |
| Failing: 18 older server checks | Recorded by earlier deliveries and waiting for the owner |
| Failing: one older screen check, AC7 TP-007 of an earlier delivery | Recorded by an earlier delivery |
| Screenshots | **Screenshots:** pending |

## Questions this raised

8 new questions for the product owner are in [Test cases for each issue](../business-model/areas/release-cases.md#open-questions). Four points from testing the design stay open.

| Point | What happens today |
|---|---|
| Should a suggestion whose case is deprecated after filing stay listed? | It stays listed and can be accepted. No automated check says which is wanted |
| Do the limits of 20 and 10, and the repeated title, hold when two file at once? | The issue is locked while filing. No automated check holds this |
| Is a suggestion run held to suggestions and proposals firmly enough? | It is held by the tools it is given. Its sign-in reaches as far in the project as the person who asked |
| Who is refused filing or deciding for lacking permission? | Every project role holds the right, so no role is ever refused it |

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 047 · source: documenter @ e12dc2f2 · spec: 2026-12-20-test-cases-by-area-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18 · audience: shareable -->
