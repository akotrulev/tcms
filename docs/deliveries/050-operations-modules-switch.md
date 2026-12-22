# What was delivered — Operations modules a company can switch off

A company administrator can now switch Time, Staffing, Clients and Billing on or off for the whole company.

A new company starts with all four off. A company that already existed keeps all four on. Nothing has been tried against a running installation or in a browser.

## New — what people can do now

| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC1, AC3, AC4 | Company Admins, Instance Admins | Switch each of the four on or off on one screen. Switching off asks first and says nothing is deleted. Billing needs Time and Clients | [Switch a module off](../business-model/areas/operations-modules.md#switch-a-module-off) |
| AC5 | Company Admins | See in the audit trail who changed a switch, when, and what all four were before and after | [Switch a module off](../business-model/areas/operations-modules.md#switch-a-module-off) |
| AC6, AC14, AC15 | Everyone | Get a plain "switched off" answer from the web app, the command line and assistants. Assistants are not offered the tools of a module that is off | [Work with a module switched off](../business-model/areas/operations-modules.md#work-with-a-module-switched-off) |
| AC7, AC8, AC9, AC10, AC11, AC12 | Everyone | Work without meeting a module the company does not use, and read why an old link opens nothing | [Work with a module switched off](../business-model/areas/operations-modules.md#work-with-a-module-switched-off) |
| AC13, AC17 | Company Admins | Switch a module back on and find everything as it was. The change shows at once for the person who made it and by the next page load for others | [Switch a module on](../business-model/areas/operations-modules.md#switch-a-module-on) |
| AC2, AC16, AC18 | Company Admins | Rely on each company having its own switches, and on the demo companies having all four on | [Rules and limits](../business-model/areas/operations-modules.md#rules-and-limits) |

## Changed — what works differently

| What | Before | Now | Who notices |
|---|---|---|---|
| A new company | Time, Staffing, Clients and Billing were available to it | All four are off until an administrator switches them on | New companies, operators setting one up |
| The command line, assistants and pipelines | A request to any of the four was answered by the person's permissions alone | A request to a module that is off is refused first, with the sentence naming it, whatever the caller's permissions | Anyone scripting against a new company |

## Not delivered

| Criterion | What was planned | What the product does today |
|---|---|---|
| — | The question asked before switching off names the company and the module | It names the module and not the company |

## Before this counts as finished

| Check | State |
|---|---|
| The screens, the command line and the assistants are used against a running installation | Not done: each was tested against stand-ins |
| The screens are looked at in a browser, with a module off | Not done |
| One automated check of the Time screens passes | It fails: typing "Timesheet" in the command palette offers the test case search row, which repeats the word. No Time entry is offered. The owner decides whether the check or the palette changes |
| Screenshots | Still to be taken |

## Questions this raised

3 new questions for the product owner — in [Operations modules](../business-model/areas/operations-modules.md#open-questions).

## About this document

**Delivered:** 2026-12-22
**Describes:** the product as it was on 2026-12-22

<!-- delivery · plan: 050 · source: documenter @ 116487d2 · spec: 2026-12-20-operations-modules-design · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC12, AC13, AC14, AC15, AC16, AC17, AC18 · audience: shareable -->
