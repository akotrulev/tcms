# What was delivered — Two project roles

A project now has a Manager and Members. Its Manager can bring people in, change their role and issue credentials for pipelines without asking a Company Admin.

## New — what people can do now
| Criterion | Who | What they can do now | Read more |
|---|---|---|---|
| AC3, AC4 | Managers | Add a colleague or a team as Member, make a person Manager or Member again, and remove them | [Change a role or remove someone](../business-model/areas/identity-access.md#change-a-role-or-remove-someone) |
| AC5 | Managers | Invite somebody new by email straight onto the project; they see no other | [Invite someone new by email](../business-model/areas/identity-access.md#invite-someone-new-by-email) |
| AC6 | Managers, Company Admins | Rely on a project keeping a Manager: removing or demoting the only one is refused | [Change a role or remove someone](../business-model/areas/identity-access.md#change-a-role-or-remove-someone) |
| AC7 | Company Admins | Remove from the company a project's only Manager; its People screen then says it has none | [Invite or remove a colleague](../business-model/areas/identity-access.md#invite-or-remove-a-colleague) |
| AC8 | Company Admins | Pick a new project's first Manager, prefilled with themselves | [Create a project with its first Manager](../business-model/areas/identity-access.md#create-a-project-with-its-first-manager) |
| AC9, AC10 | Company Admins | Make a person or team Member on every project; Manager is given on one project only | [Give a company-wide role](../business-model/areas/identity-access.md#give-a-company-wide-role) |
| AC13 | Managers | Create, list and revoke the project's CI credentials, seeing each secret once | [Create or revoke a CI credential](../business-model/areas/identity-access.md#create-or-revoke-a-ci-credential) |
| AC12 | Build pipelines | Create, edit, move and comment on issues, as well as send results | [Create or revoke a CI credential](../business-model/areas/identity-access.md#create-or-revoke-a-ci-credential) |
| AC17 | Members | See who is on the project and who manages it | [See who is on a project](../business-model/areas/identity-access.md#see-who-is-on-a-project) |

## Changed — what works differently
| What | Before | Now | Who notices |
|---|---|---|---|
| Project roles | Viewer, Test Engineer, Test Lead and Project Manager | Manager and Member, one per person or team on a project | Everyone |
| Existing project roles | Held by people and teams | Removed with the old roles, and tokens carrying them stop working; an existing installation is set up again | Everyone |
| Approving, publishing documents, closing runs, deleting anybody's test case or a suite tree | Test Lead | Any Member | Members |
| Project settings, people, releases marked released, time approval, staffing, audit trail | Spread over Test Lead and Project Manager | Manager (and Company Admin) | Managers, Members |
| Reading a project without changing it | Viewer | No project role does; every Member can change | Former Viewers |
| The project's access screen | **Access & roles** | **People** under Settings; the old address leads there | Everyone |
| The company's **Teams & roles** screen | Granted any role, on a project too | Company roles and Member on every project only | Company Admins |
| An AI assistant | A Test Engineer's reach | A Member's reach, approving included | People with assistants |
| A CI credential and issues | Could read them | Can also create, edit, move and comment on them | Pipeline owners |
| An expiry with a date and no time, on either credential form | The credential never expired | The form asks for both or neither | Managers, Company Admins |

## Not delivered
| Criterion | What was planned | What the product does today |
|---|---|---|
| AC12 | A CI credential adds test cases to a quarantine folder only | There is no such folder; it adds test cases anywhere in its project |
| AC16 | With the project's "no approving your own work" switch on, which is the default, a Member cannot approve work they wrote | Review is off by default, and then nothing refuses it. With review on, the refusal covers whoever submitted the work, so a writer can approve their own work that a colleague submitted |
| AC11 | An assistant can do what a Member can | Its connected tools submit work for review and withdraw it, and do not approve; the same credential can approve outside those tools |

## Questions this raised
9 new questions for the product owner — in [Identity & Access](../business-model/areas/identity-access.md#open-questions).

## About this document
**Delivered:** 2026-12-20
**Describes:** the product as it was on 2026-12-20

<!-- delivery · plan: 034 · source: documenter @ 5639f258 · spec: 2026-12-12-two-project-roles · criteria: AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC13, AC14, AC15, AC17 · audience: shareable -->
