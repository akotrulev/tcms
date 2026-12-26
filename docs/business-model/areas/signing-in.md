# Signing in and joining a company

Accept an invitation, sign in and out, and keep your password and sessions in your own hands.

## In short

- You join a company through an invitation link, which is valid for 7 days and used once.
- A password is 12 characters or more.
- A refused sign-in gives the same answer whatever the cause.
- An operator sets up a company and its first Company Admin.

## Who uses it

| Who | What they do here |
|---|---|
| Invited people | Accept an invitation and set a password |
| Everyone who signs in | Sign in and out, change a password, end other sessions |
| Operators | Set up a company and its first Company Admin |

## How it fits together

**Invitation link** — the emailed link that adds you to a company.

```mermaid
flowchart LR
  operator["Operator sets up the company"] --> invitee["Invited person accepts"]
  invitee --> signin["Signs in and out"]
  signin --> password["Changes the password or ends other sessions"]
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
| Invitation link | Valid 7 days, used once; a new one replaces the old | *Accept an invitation* | by a deployment setting |
| Password | 12 characters or more, 72 bytes at most | *Accept an invitation* | no — fixed in the system |
| A refused sign-in | Same answer, taking as long, whatever the cause | *Sign in and out* | no — fixed in the system |
| Company setup | Only by an operator; there is no self-service sign-up | *Set up a company* | no — fixed in the system |

## See also

- [Identity & Access](identity-access.md) — what you can do once you are in

## Open questions

Questions for the product owner.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Is there meant to be a "forgot my password"? | No screen for it was found | |

## About this document

**Created:** 2026-08-03
**Last updated:** 2026-12-26
**Describes:** the product as it was on 2026-12-20
**Screenshots:** pending — no environment serves this version of the product yet

<!-- guide · id: AREA-027 · owner: product:doc-business-model · source: documenter @ b4ecdae7 · models: FLOW-001 · audience: shareable -->
