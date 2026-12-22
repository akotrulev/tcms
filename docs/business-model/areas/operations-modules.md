# Operations modules: switch Time, Staffing, Clients and Billing on or off

A company administrator chooses which of these four parts of the product the company uses.

## In short

- Each company has four switches: Time, Staffing, Clients and Billing.
- A new company has all four off. A company that existed before the switches arrived has all four on.
- Billing can be on only while Time and Clients are on.
- Switching a module off hides it from everyone in the company and deletes nothing.
- A request to a module that is off is refused, whoever sends it.

## Who uses it

| Who | What they do here |
|---|---|
| Company Admins | Switch modules on and off. |
| Instance Admins | Switch modules on and off, as a Company Admin does. |
| Everyone | Work without the modules that are off, and read why an old link opens nothing. |

## How it fits together

- **Operations module** — Time, Staffing, Clients or Billing: a part of the product a company switches on or off for everybody in it.
- **Switched off** — nobody in the company sees or uses the module, and everything it holds is kept.

A switch is not a permission. It says whether the company has the module; roles still say who may use it.

```mermaid
flowchart LR
  admin["Company Admins"] -->|"Switch off"| off["Module hidden and refused"]
  admin -->|"Switch on"| on["Module shown again, as before"]
  everyone["Everyone"] -->|"Open an old link"| page["The module is switched off"]
  off --> page
```

## For Company Admins

### Switch a module on

Use this when the company wants to start using a module.

**Where:** **Administration** › **Modules**

1. Open **Modules**.
2. Turn on the switch for **Time**, **Staffing**, **Clients** or **Billing**.

**What happens next**

- The change is saved at once, with no confirmation.
- Its menu entries, panels and fields appear for you straight away.
- Everyone else gets them by their next page load.
- Records, project settings and each project's client are as they were before it was switched off.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Time or Clients is off | The **Billing** switch cannot be turned on. Its line reads "Rate cards, budgets and invoices. Needs Time and Clients." | Switch Time and Clients on first. |
| The change is not saved | "Your change did not save." and the reason. The switches show what is stored. | Try again. |

### Switch a module off

Use this when the company does not use a module.

**Where:** **Administration** › **Modules**

1. Open **Modules**.
2. Turn off the switch for the module.
3. Read the question. It says the module is hidden from everyone and that nothing is deleted.
4. Choose the button that names what is switched off, such as **Switch Time off**, or **Cancel**.

**What happens next**

- The module's menu entries, panels and fields disappear for you at once, and for everyone else by their next page load.
- If you switch Time or Clients off while Billing is on, Billing goes off too. The question says so first.
- Submitted timesheets, draft invoices and allocations stay as they are and come back with the module.
- The company's audit trail records who changed which switch, when, and what all four were before and after.

## For Instance Admins

An Instance Admin does the two tasks above for the company they have open: *Switch a module on* and *Switch a module off*.

## For everyone

### Work with a module switched off

| Module off | What is gone |
|---|---|
| Time | Timesheets and timesheet approvals; My work's **This period** panel and approvals link; logged time on an issue, an epic and the work table; estimate accuracy in analytics; the project's time setting. Capacity screens show no approved hours and no utilisation. |
| Staffing | **Capacity**, **Directory** and a project's **Team**; the capacity figure on My work and the timesheet. |
| Clients | **Clients** and each client's page; the client filter and client name on projects; the client field on a new project and in project settings. A project reads as having no client. |
| Billing | **Billing** and invoices; billing and rate cards on a client's page; the budget on a project's overview and settings. |

**What happens next**

- **Your access** lists nothing about a hidden entry.
- Estimates in hours on issues stay, as do teams, the org chart and people settings.
- Past audit entries, the in-app help and the company export are unchanged.
- The command line and assistants refuse the module too. An assistant is not offered its tools.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| You open a page of a module that is off | "Time is switched off" (with the module's name) and "Nothing was deleted: everything is here again when it is switched back on." | A Company Admin chooses **Manage modules**. Anyone else reads "Ask a company administrator." |
| A screen was open when the module was switched off, or you use the command line or an assistant | "Time is switched off for this company. A company administrator can switch it on under Administration → Modules." | Ask a Company Admin. |
| You create a project with a client while Clients is off, from outside the web app | "Clients is switched off for this company. A company administrator can switch it on under Administration → Modules." Nothing is created. | Create the project without a client. |

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Who switches modules | Company Admins and Instance Admins | *Switch a module on* | no — fixed in the system |
| New company | All four off | *Switch a module on* | on the **Modules** screen |
| Company that existed before the switches arrived | All four on | *Switch a module off* | on the **Modules** screen |
| Demo companies | Loading the demo data switches all four on for both | *Switch a module on* | on the **Modules** screen |
| Billing | On only while Time and Clients are on | *Switch a module on* | no — fixed in the system |
| Confirmation | Asked when switching off, not when switching on | *Switch a module off* | no — fixed in the system |
| Nothing is deleted | No record, setting or role changes with a switch | *Switch a module off* | no — fixed in the system |
| Who is refused | Every caller of a module that is off, administrators and access tokens included | *Work with a module switched off* | no — fixed in the system |
| Companies | One company's switches change nothing for another | everywhere | no — fixed in the system |
| Same switches saved again | Nothing is written, in the audit trail either | *Switch a module on* | no — fixed in the system |

## Good to know

### Does a company without Time still see capacity on My work?

No. The capacity figure sits in the **This period** panel, which goes with Time. Staffing's own screens stay while Staffing is on.

### What if two administrators save at the same time?

The later save wins. Each change is recorded in the audit trail.

## See also

- [Identity & Access](identity-access.md) — roles, which decide who may use a module that is on.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Should the question asked before switching off name the company, as well as the module? | It names the module only | |
| Q2 | Should the estimate field's help on a new issue drop its mention of budget and invoice while Billing is off? | It reads "In hours — the same unit the budget and any invoice use." | |
| Q3 | Should the command palette still offer its test case search when you type the name of a module that is off? | Typing "Timesheet" offers only the search row, which repeats the word | |

## About this document

**Created:** 2026-12-22
**Describes:** the product as it was on 2026-12-22
**Screenshots:** pending — no running environment was given, and the lab runs the main line, which does not yet hold this screen

<!-- guide · id: AREA-014 · owner: product:doc-business-model · source: documenter @ 116487d2 · spec: 2026-12-20-operations-modules-design · audience: shareable -->
