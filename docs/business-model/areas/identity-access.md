# Identity & Access

Sign in, join a company, and decide who is on each project and what they, their assistants and their pipelines may do there.

> [!IMPORTANT]
> Belonging to a company shows you no project. You see a project only when somebody gives you, your team or everyone in your team a place on it.

## In short

- A project has two roles: Manager and Member.
- A Manager also runs the project's settings, people, CI credentials, releases, time approval and audit trail.
- Every project keeps at least 1 Manager, unless that person is removed from the company.
- An AI assistant can do no more than a Member, whoever connects it.
- A CI credential can post results and write issues, and cannot delete or edit a test case.

## Who uses it

| Who | What they do here |
|---|---|
| Invited people | Accept an invitation and set a password |
| Everyone who signs in | Sign in and out, change a password, connect an AI assistant |
| Members | See who is on a project |
| Managers | Add, invite, promote and remove a project's people, and manage its CI credentials |
| Company Admins | Invite and remove colleagues, create projects, manage teams and company-wide roles |
| Operators | Set up a company and its first Company Admin |

## How it fits together

**Company** — one client organisation, fully separated from every other. Account Manager and Finance are company roles that give no place on a project.

**Manager** — runs a project. Always a named person, never a team.

**Member** — works on a project. A person or a team can be a Member.

**Member on every project** — a Member role a Company Admin gives for all projects, including later ones.

**AI assistant** — your own AI app, acting as you through its own credential.

**CI credential** — what a build pipeline signs in with on one project.

```mermaid
flowchart LR
  operator["Operator sets up the company"] --> admin["Company Admin invites and creates projects"]
  admin --> manager["Manager adds and invites people"]
  manager --> invitee["Invited person accepts"]
  invitee --> member["Member works on the project"]
  member --> assistant["AI assistant works as them"]
  manager --> pipeline["CI credential for the pipeline"]
```

## For invited people

### Accept an invitation

You were emailed a link. It adds you to a company and, if a Manager invited you, to one project.

1. Open the link.
2. If you are new, type a password of at least 12 characters.
3. Choose **Accept invitation**, or **Create the account and sign in**.

**What happens next**

- You belong to the company and can sign in.
- If a Manager invited you from a project, you see that project as a Member and no other.
- If an administrator invited you to the company, you see no project until somebody adds you.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The link is used, expired or cancelled | "This link no longer works" | Ask whoever invited you to send a new one |
| The password is too short | "Use at least 12 characters." | Choose a longer one |
| You already have an account and typed a password | "This account already has a password. Accept without one, then sign in with your existing password." | Accept without a password |

## For everyone who signs in

### Sign in and out

**Where:** **Sign in**

1. Type your email address and password.
2. Choose **Sign in**.
3. To leave, choose **Sign out** in your user menu.

**What happens next**

- You land in your company.
- Signing out makes this browser forget you; see *Change your password and end other sessions* to end the others.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The password or address does not match an active account | "That email and password don't match an account." | Check both, or ask an administrator |
| Too many failed attempts | "Too many sign-in attempts. Wait {wait} and try again." | Wait the time shown |

### Change your password and end other sessions

**Where:** **Security**

1. Under **Change your password**, enter your *Current password* and *New password*, then choose **Change password**.
2. To end your other sessions, choose **Sign out other sessions** and confirm.

**What happens next**

- Changing a password signs nothing out.
- Ending other sessions signs you out of every other browser and device; this one keeps working.

### Connect an AI assistant

Use this to let your own AI app work in the product as you.

**Where:** **AI assistants** › **Connect an assistant**

1. Enter a *Name* and choose a *Scope*: **Every project I can see** or one project.
2. Choose **Create and show the snippet**.
3. Copy the setup command into your own tool.

**What happens next**

- The assistant can do what a Member can on the projects you are on, within the scope you chose.
- A Manager's or Company Admin's assistant is refused settings, people, CI credentials, releases marked released, time approval and the audit trail.
- When you lose a project, your assistant loses it too.
- The credential expires after 90 days, and you can revoke it sooner on the same screen.

## For Members

### See who is on a project

**Where:** **Settings** › **People**

1. Open the project's **Settings** and choose **People**.
2. Read each name, role and where the role comes from: **Direct**, **Team**, **The company** or **Company Admin**.

**What happens next**

- You see the list and nothing to change it with.
- A person marked **Invited** has not accepted yet.
- A company-wide role that a role on this project replaces is marked **replaced here**.
- If no person is named Manager on the project, you see "This project has no Manager. A Company Admin can make someone Manager."

## For Managers

A Company Admin can do these on every project.

### Add someone from the company

**Where:** **Settings** › **People** › **Add people**

1. Choose a person or a team that is not yet on the project.
2. Choose **Add**.

**What happens next**

- They join as Member.
- A person who is Member on every project can also be added here, and then made Manager.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| Somebody else added them with a different role in the meantime | "Already on this project as Manager." | Change their role from the list instead |

### Invite someone new by email

**Where:** **Settings** › **People** › **Invite by email**

1. Enter their *Email* and the *Name* your company uses for them.
2. Choose **Send invitation**.

**What happens next**

- They join the company and this project as Member, and see no other project.
- Nothing says whether the address already had an account elsewhere.
- Somebody already on the project keeps the role they have.
- Somebody removed from the company gets back every role they had, on this and other projects.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The address is not an email address | "Enter a valid email address." | Correct it |
| The name is missing | "Enter the name to show for this person." | Enter a name |

### Change a role or remove someone

**Where:** **Settings** › **People** › the person's menu

1. Choose **Make Manager** or **Make Member**, or choose **Remove** and confirm.

**What happens next**

- The new role applies to their next action, and to their assistants and pipelines.
- A removed person or team loses the project unless a team or the company also gives it.
- Rows marked **The company** or **Company Admin** have no menu.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| It would leave the project with no Manager | "<Name> is this project's only Manager. Make someone else Manager first." | Make another person Manager first |
| You remove your own place and nothing else lets you manage people | "This grant is what lets you manage access here, so removing it would lock you out. Ask another administrator to remove it." | Ask another Manager or a Company Admin |

### Create or revoke a CI credential

**Where:** **Settings** › **CI credentials** › **Create credential**

1. Enter a *Name*, and an *Expires* date and time if you want one.
2. Choose **Create**.
3. Copy the secret into your pipeline, then choose **Done**.
4. To end a credential, choose **Revoke** on its row, then **Revoke credential**.

**What happens next**

- The secret is shown once and cannot be shown again.
- It reads the project's cases, issues, board and documents, starts runs, sends results and evidence, adds test cases, and creates, edits, moves and comments on issues, with files.
- It cannot delete an issue, edit or delete a case, read reports or do anything only a Manager can.
- It keeps working while its creator is on the project, even if they are made Member.
- A revoked credential stops working at once.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| A date without a time | "Enter both a date and a time, or clear the field." | Complete it or clear it |
| The name is already in use | "This company already has a live token called \"Nightly regression\". Revoke it first, or choose another name." | Choose another name |
| You are not a Manager of this project | "Needs Manage project members, held by Manager and Company Admin." | Ask one of them |

> [!NOTE]
> The creation box says it "works while you can manage this project's people"; it works as long as its creator is on the project.

## For Company Admins

### Create a project with its first Manager

**Where:** **Projects** › **New project**

1. Fill in the project's details.
2. Leave yourself in *First Manager*, or choose another member of the company.
3. Choose **Create project**.

**What happens next**

- The chosen person is the project's Manager.
- A person who has been invited but not yet accepted can be chosen.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The person is not in the company | "Choose a member of this company." | Choose a member |

### Invite or remove a colleague

**Where:** **Teams & roles**

1. To invite, choose **Invite a person** and enter their email and name.
2. To remove, choose **Remove** on their row, then **Remove person**.

**What happens next**

- An invited colleague sees no project until somebody adds them.
- A removed person loses every project, and their sign-in sessions end.
- Removal is allowed even for a project's only Manager; that project then shows it has no Manager.
- Their roles return if they are invited again. You cannot remove yourself.

> [!TIP]
> The **API tokens** screen issues a token with a role; a token never does more than the person who issued it.

### Give a company-wide role

**Where:** **Teams & roles** › **Grant a role**

1. Choose **Company Admin**, **Account Manager**, **Finance** or **Member (on every project)**.
2. Choose a person or a team, then grant the role.
3. To take it back, choose **Revoke** on its row under **Role assignments**.

**What happens next**

- Member on every project covers every project, including ones created later.
- It shows on each project's **People** screen as **The company** and cannot be removed there.
- Manager is not offered here; it is given on one project at a time.

### Manage teams

**Where:** **Teams & roles** › **New team**

1. Create the team and add its members.
2. Give the team a place on a project from that project's **People** screen.

**What happens next**

- Everyone in the team, including later joiners, gets the team's role.

## For operators

### Set up a company

You do this from the server, not from a screen.

1. Run the company setup command with the company's name and its first administrator's email.
2. Hand over the invitation link it prints.

**What happens next**

- The company exists, with an invited Company Admin.
- Running the setup again adds only what is missing and renames nothing; a link already sent stays valid.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Company membership alone | Shows no project | *Accept an invitation* | no — fixed in the system |
| A Member's work | Test cases, suites, plans, runs, results, documents, artifacts and issues (approving and deleting included), backlog order, editing releases, importing issues, reports, their own time | everywhere | no — fixed in the system |
| Manager only | Project settings, board columns and workflow, people, CI credentials, marking a release released, approving and seeing others' time, staffing, project audit trail | everywhere | no — fixed in the system |
| One role per person or team on a project | 1 | *Add someone from the company* | no — fixed in the system |
| A role on one project and Member on every project | The project role replaces the company one there | *Add someone from the company* | on the People screen |
| Who can be Manager | A named person, on one project | *Give a company-wide role* | no — fixed in the system |
| Managers per project | At least 1; applies to Company Admins too; an invited Manager who has not accepted counts | *Change a role or remove someone* | no — fixed in the system |
| Removal from the company | Allowed for an only Manager | *Invite or remove a colleague* | no — fixed in the system |
| Inviting from a project | Always as Member | *Invite someone new by email* | on the People screen afterwards |
| First Manager of a new project | The person picked, otherwise the creator; none if the creator is not a member of the company | *Create a project with its first Manager* | on the People screen |
| Approving work you submitted | Refused while the switch is on and review is on for that work; review is off by default | everywhere | on the Review policy settings screen |
| Invitation link | Valid 7 days, used once; a new one replaces the old | *Accept an invitation* | by a deployment setting |
| Password | 12 characters or more, 72 bytes at most | *Accept an invitation* | no — fixed in the system |
| A refused sign-in | Same answer, taking as long, whatever the cause | *Sign in and out* | no — fixed in the system |
| A project you are not on | Looks as if it does not exist | everywhere | no — fixed in the system |
| AI assistant | A Member's reach, never more than its owner's; expires after 90 days | *Connect an AI assistant* | no — fixed in the system |
| CI credential | One project; optional expiry; stops when its creator loses the project | *Create or revoke a CI credential* | no — fixed in the system |
| Company setup | Only by an operator; there is no self-service sign-up | *Set up a company* | no — fixed in the system |

## Open questions

Questions for the product owner.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q2 | Is there meant to be a "forgot my password"? | No screen for it was found | |
| Q4 | Should a CI credential add cases only into a quarantine folder? | None exists, so it adds them anywhere | |
| Q5 | Should approving your own work be refused while review is off? | By default nothing refuses it | |
| Q6 | Should the refusal cover the author, not only the submitter? | An author can approve work a colleague submitted | |
| Q7 | Should an invitation give a returning person their old roles back? | They may return as Manager, and to other projects | |
| Q8 | Should a creator outside the company leave a project with no Manager? | Nobody can run it until one is named | |
| Q9 | Should a CI credential end when its creator stops being Manager? | The creation box says it does | |
| Q10 | Should an assistant be able to approve work? | Its reach allows it; the assistant tool offers no approval | |
| Q11 | Should the assistant screens say a Manager's assistant has a Member's reach? | They say "exactly what you can do" | |
| Q12 | Should an invited Manager count as the remaining Manager? | A project can be left with nobody able to act | |

## About this document

**Created:** 2026-08-03
**Last updated:** 2026-12-20
**Describes:** the product as it was on 2026-12-20
**Screenshots:** pending — no environment serves this version of the product yet

<!-- guide · id: AREA-001 · owner: product:doc-business-model · source: documenter @ b4ecdae7 · models: FLOW-001, DEC-001 · spec: 2026-12-12-two-project-roles · audience: shareable -->
