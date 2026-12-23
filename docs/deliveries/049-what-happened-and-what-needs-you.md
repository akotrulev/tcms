# What was delivered — What happened and what needs you

Opening the product now shows Home: what waits on the reader, what is in progress and what was finished, and by whom. It also shows a short AI-written digest per project and the share of issue changes AI made.

Nothing has been seen working against a running installation: no screen, command or assistant tool, and no real model has written a digest.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Everyone on a project | Land on Home, with the list of projects one click away at Projects | [Home](../business-model/areas/home.md) |
| AC2 | Everyone on a project | See what is theirs and what is open to anyone, and not what waits on somebody else | [Clear what waits on you](../business-model/areas/home.md#clear-what-waits-on-you) |
| AC3 | Everyone on a project | Get a failed issue as its assignee, and a re-test as the owner of its release part | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC4 | Everyone on a project | Get run results to check and assumptions to confirm for their part, or for a run they started | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC5 | Everyone on a project | See their open findings, after the release closes too | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC6 | Everyone on a project | Pick up a part with no tester, or a release in production that cannot yet close | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC7 | Everyone on a project | See their blocked issues and merges that entered no release | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC8 | Managers | See areas AI proposed | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC9 | Everyone on a project | See proposed criteria, tasks and questions that wait on what they asked for | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC10 | Everyone on a project | See test cases to review, case proposals and reviews asked of them or their team | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC11 | Everyone on a project | See AI work that waits, with the reason, and AI work that failed in the last 7 days | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC12 | Everyone on a project | Rely on a row leaving once its cause is gone, with nothing to dismiss | [Clear what waits on you](../business-model/areas/home.md#clear-what-waits-on-you) |
| AC13 | Everyone | Rely on Home showing nothing from a project they cannot open, or an archived one | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC14 | Everyone on a project | See issues worked and in review, releases being tested, runs and AI work under way | [Look at what is in progress](../business-model/areas/home.md#look-at-what-is-in-progress) |
| AC15 | Everyone on a project | See what was finished today, in 7 or in 30 days, and who did it | [See what was done](../business-model/areas/home.md#see-what-was-done) |
| AC16 | Members | See which finished issues AI changed, without the audit trail | [See what was done](../business-model/areas/home.md#see-what-was-done) |
| AC17 | Everyone on a project | See AI, people and automatic changes counted, one per operation on an issue | [See what share AI did](../business-model/areas/home.md#see-what-share-ai-did) |
| AC18 | Everyone on a project | See the share for 30 days and 12 weeks, per project and together, with no figure per person | [See what share AI did](../business-model/areas/home.md#see-what-share-ai-did) |
| AC19 | Everyone on a project | See each project's baseline, or which day of its 30 it is on | [Baseline](../business-model/areas/home.md#baseline) |
| AC20 | Everyone on a project | Read a daily digest written on the server agent's key for a project that changed | [The daily digest](../business-model/areas/home.md#the-daily-digest) |
| AC21 | Members | Ask for a digest, which runs on their own key or waits for one | [Read a digest, or ask for one](../business-model/areas/home.md#read-a-digest-or-ask-for-one) |
| AC22 | Everyone on a project | Read one plain digest per project, marked as written by AI, for 7 days | [Read a digest, or ask for one](../business-model/areas/home.md#read-a-digest-or-ask-for-one) |
| AC23 | Everyone on a project | Rely on no typed text and no outside app replacing the digest | [Rules and limits](../business-model/areas/home.md#rules-and-limits) |
| AC24 | Managers | Switch a project's daily digest off | [Switch the daily digest off](../business-model/areas/home.md#switch-the-daily-digest-off) |
| AC25 | Everyone on a project | Ask their assistant what needs them, what was done and the AI share, or read the first two from the command line | [Read Home from your assistant or the command line](../business-model/areas/home.md#read-home-from-your-assistant-or-the-command-line) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| The screen after signing in | The list of projects | Home; the list of projects is at Projects | Everyone |
| My work | A strip of counts headed Awaiting you | No strip; Home lists what waits. The timesheet approvals link sits in This period, where Time is on | Everyone |
| Server agent settings | No daily setting | A Daily digest setting, on by default, for new and existing server agents | Managers |
| AI work | No digests | Also lists digests, daily and asked for | Members |
| A project's history | Not summarised outside the audit trail | Home shows finished work and who did it to everyone on the project | Members |
| Installing the version | No upgrade step for Home | One upgrade step, number 44, runs; each existing project starts its baseline on that day | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC9 | A proposal's questions are listed until a person comments on the issue | A comment typed in the product clears them. A person's comment sent from the command line or through their own token does not |
| AC10 | A requested review waits on the reviewer | Reviews of test cases, suites and plans are listed. A review of a documentation page is not |
| AC15 | Each line of what was done says when and who, AI work included | Finished AI work is one line per project and kind with a count, with no time and no person |
| AC20 | A project that changed gets a digest; one that did not gets none | A project gets none while someone's requested digest is waiting or running. A refused close or a merge left waiting counts as a change |
| AC25 | The command line reads what needs its owner, what was done and the AI share | It reads what needs them and what was done. It shows no AI share |
| AC26 | The digest instructions, on fixed examples, report only what the material holds | The examples are written and pass their own format check. No model has been run against them; that run is yours |

## Before this counts as finished

| Item | State | What is needed |
|---|---|---|
| Seen working | The screens, the command line and the assistant tools have only met stand-ins for the server. Layout, narrow screens, keyboard order and screen readers are unchecked | One walk through on a running installation |
| The digest | No model has read the instructions, and the service that runs AI work was not built or tried with the two new tools | Your run of the evaluation, then one **Summarise** on a real project |
| One failing check of this work | A check of the module switches still opens the list of projects at its old address, so it fails | Your yes to change the address in that check |
| Older failing checks | Checks left by earlier work still fail, so not every test group passes | Their owners' decisions |
| Untested behaviour | No check covers the refusals for a person without the right to contribute, the limit of 200 finished lines, or the daily choice of a project with only a changed release | A check for each |
| Run records | The new timing and counting records for Home and the digest are asserted by no check | A check, or a look on a running installation |
| The digest hour | Neither supplied deployment file passes the digest hour on to the product | One line in each file |
| Pictures in the guide | None | A running installation that holds these screens |

## Questions this raised

7 new questions for the product owner — in [Home](../business-model/areas/home.md#open-questions). Twelve more came from planning the checks, and the work was built as follows:

| Question | How it works today |
|---|---|
| Who does an open finding with no owner wait on? | Anyone |
| Who reviews test cases in a cut release whose part has no owner, when the issue has an assignee? | Anyone |
| Does a part whose issues all have results still need a tester? | No; only a part with issues to test or to re-test is listed |
| Where do re-test and not tested count in a release's passed, failed and to test? | Ready to re-test counts as to test; not tested counts in none of the three |
| What does "waiting since" measure where nothing records the start? | A re-test from when the issue was done again, a part with no tester from the cut, a waiting merge and a proposed area from the history entry, else the issue's last change |
| Is a digest written exactly 7 days ago shown? | No |
| Should someone's waiting digest stop the daily one? | It does, until that one is run or cancelled |
| Does a refused close or a merge left waiting count as a change for the daily digest? | Yes |
| Does an archived project get a daily digest? | No |
| Is a failed issue of a closed release listed? | No |
| Are imported releases listed as done? | No, when nobody is recorded as having cut or closed them |
| Is a finding logged when a run reported it, or when a person logged it? | When a person logged it |

One more: a digest asked for the last 30 days and run days later can miss its oldest days. The digest job reads back only 30 days from the day it runs.

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 049 · source: documenter @ 93956ae9 · spec: 2026-12-20-what-happened-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20, AC21, AC22, AC23, AC24, AC25, AC26 · audience: shareable -->