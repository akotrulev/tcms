# What was delivered — Area packs: what to check and a run prompt

A tester can now open an area of a cut release and read what to check for each issue. A prompt sets their own AI assistant to work on it.

Nothing has been tried against a running installation or looked at in a browser, and no real AI model has written a sheet.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1 | Members | With AI on, find each area's entries asked for at the cut: what was, what is now, an example, what to check, where to see it and the open questions. A project's server agent writes them | [Entries are written at the cut](../business-model/areas/release-packs.md#entries-are-written-at-the-cut) |
| AC2 | Members | Read why a part is waiting, and write one part or every waiting part on their own key | [Write waiting sheets on your own key](../business-model/areas/release-packs.md#write-waiting-sheets-on-your-own-key) |
| AC3 | Members | With AI off, write entries by hand or through their assistant, and copy the whole prompt. No writing state or control shows | [Rules and limits](../business-model/areas/release-packs.md#rules-and-limits) |
| AC4, AC20 | Members | Read conditions and open questions drafted under written instructions: every acceptance criterion under *Check*, what nothing written decides as a question, and text inside an issue never obeyed | [Read what to check](../business-model/areas/release-packs.md#read-what-to-check) |
| AC5 | Members | Keep their own edit: AI and assistants cannot replace it until they ask for a redraft and confirm it. A redraft asked on the sheet runs when they then press **Write** on the release page | [Ask for a redraft](../business-model/areas/release-packs.md#ask-for-a-redraft) |
| AC6, AC7 | Members | Write or correct an entry, see whether it was drafted or who edited it and when, and be told when somebody else saved it first, keeping what they typed | [Write or correct an entry by hand](../business-model/areas/release-packs.md#write-or-correct-an-entry-by-hand) |
| AC8, AC9 | Members | See that an issue changed since its entry was written, and after a fix see the failed result with a redrafted entry, or their own kept and marked | [A fix is redrafted](../business-model/areas/release-packs.md#a-fix-is-redrafted) |
| AC10 | Members | Keep an issue's entry when it moves to another part or area, and have one asked for when it arrives with none | [An issue arrives with no entry](../business-model/areas/release-packs.md#an-issue-arrives-with-no-entry) |
| AC11 | Members | Copy one prompt naming the release, area, issues and their state, the tester note, the procedure and where to report. The command line and assistants give the same text | [Give your assistant the area](../business-model/areas/release-packs.md#give-your-assistant-the-area) |
| AC12 | Members | Let an assistant or the command line read a sheet and save entries | [Read and save sheets from the command line or your assistant](../business-model/areas/release-packs.md#read-and-save-sheets-from-the-command-line-or-your-assistant) |
| AC13, AC15 | Managers | Set each stack's test procedure, or clear it for the default. No assistant or pipeline can set it | [Set a stack's test procedure](../business-model/areas/stacks-setup.md#set-a-stacks-test-procedure) |
| AC14, AC15 | Members | Leave a tester note on a part, which shows on the sheet and in the prompt. No assistant or pipeline can set it | [Write the tester note](../business-model/areas/release-packs.md#write-the-tester-note) |
| AC16 | Members | Mark an issue close by evidence, see a part read **Close by evidence** when all are, and record a result as **Evidence only** | [Mark an issue close by evidence](../business-model/areas/release-packs.md#mark-an-issue-close-by-evidence) |
| AC17 | Members | Read all of a part's open questions together | [Read what to check](../business-model/areas/release-packs.md#read-what-to-check) |
| AC18 | Members | Read a closed release's sheets, and ask for entries on a release cut before this delivery or with AI off | [A release is closed](../business-model/areas/release-packs.md#a-release-is-closed) |
| AC19 | Managers | Run writing that is given only the means to read a sheet, save entries and open a linked page | [Entries are written at the cut](../business-model/areas/release-packs.md#entries-are-written-at-the-cut) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| Results | What was checked was **Screen checked** or **API only** | **Evidence only** is a third choice, on any issue, and reads *Evidence* | Members |
| Cutting a release | No AI work followed | With AI on, writing is asked for each area and part, and a server agent spends its budget on it | Managers |
| AI work list | No work waited only for a person | Writing asked for by a person reads "It needs a person to run it" until somebody runs it | Members |
| Cut release page | Areas showed owners and testing state | Each part also shows **What to check**, **Copy prompt** and, with AI on, how far its writing is | Members |
| Stacks screen | No test procedure | A Manager sets one per stack | Managers |
| Upgrading | — | One change, V39, is applied. It adds places for sheets, notes and procedures, and alters no existing record | Operators |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| AC8 | An entry says so when a linked page's excerpt changes | Only the first 200 characters of each linked page's excerpt are read and compared, so a change after them marks nothing |
| AC10 | An issue that moves to another area with no entry has one asked for | When a Manager removes an area from the project's list, its issues show under No area and nothing is asked for them |
| — | Runbooks for an area, planned for a later feature | None |
| — | Results reported by an assistant, planned for a later feature | The assistant reports to the tester, who records each result |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistants used against a running installation | Not done: each was tested against stand-ins |
| Entries written by a real model, including planted instructions | Not done: the 16 prepared cases wait for the owner to run them |
| The further run that follows a partly written part | No end-to-end check; only its rules are checked |
| Writing asked for after a merged pull request, an area change on an issue or an accepted area proposal | No automated check |
| Two first writes of one entry at once, the signals operators get, and the record of a changed procedure | No automated check |
| The product's installable image and the AI service's own checks | Not built or run |
| Other automated checks | Some from earlier deliveries fail and wait for the owner |
| Screenshots | **Screenshots:** pending |

## Questions this raised

New questions for the product owner are in [Releases: what to check in each area](../business-model/areas/release-packs.md#open-questions). Six more points from testing the design are here.

| Point | What happens today |
|---|---|
| Is the writing kept to sheets firmly enough? | It is kept by the short list of actions it is given. The product itself would not refuse another change made under its sign-in |
| Redraft with AI off | The screens offer no **Redraft**. A request made outside them is still taken and marks the entry, and nothing is queued. A fix also still marks an unedited entry "Redraft asked for" |
| At most 10 entries in a run | The writer is told so. The product does not stop a run that writes more |
| A redraft asked while a run is working | It joins that run. If the run then writes the entry, the request counts as done although the run read the issue earlier. Otherwise another run follows when this one wrote something; when it wrote nothing, the mark stays |
| Switching **Close by evidence** | It counts as a person's save: the entry becomes theirs and its change mark goes |
| A request waiting for a person | Later automatic writing for that part waits with it |

## About this document

**Delivered:** 2026-12-23
**Describes:** the product as it was on 2026-12-23

<!-- delivery · plan: 044 · source: documenter @ 643e40f7 · spec: 2026-12-20-area-packs-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18, AC19, AC20 · audience: shareable -->
