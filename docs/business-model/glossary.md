# Glossary

**Created:** 2026-08-03 · canonical terms for the business model.
Authoritative source for names/scopes: `docs/specs/2026-07-30-tcms-roles-permissions-naming.md`
— referenced here rather than restated in full.

- **Instance** — one deployment of the product, run by an operator.
- **Company** — a separate client organisation; the hard isolation boundary. Never call this a
  "tenant" in business-facing text — the product's own vocabulary is "company."
- **Project** — one whole client product or engagement under test. **Not** a feature area — a
  common misreading the spec explicitly warns against. "Payments" is a Feature or a suite
  folder, never a project.
- **Suite** — a folder in a project's test-case tree.
- **Feature (classification)** — a project-owned, hierarchical classification axis, distinct
  from a suite folder, e.g. `Payments › Refunds › Partial refund`.
- **Test Type / Test Level / Execution Phase** — company-wide classification vocabularies,
  shared across a client's projects so they stay comparable to each other.
- **Display key** (`TC-1`, `TS-1`, `TP-1`, `TR-1`, `DOC-1`) — a human-facing, company-scoped
  sequential id. Never appears in an API path (only the UUID does), specifically so it can't be
  used to guess or enumerate content.
- **Lifecycle status** (of a case or a suite) — DRAFT / IN_REVIEW / APPROVED / DEPRECATED. See
  ENT-001.
- **Plan status** — DRAFT / IN_REVIEW / APPROVED / ACTIVE / CLOSED. See ENT-002. Distinct from a
  case/suite's lifecycle status — a plan additionally has an *execution* phase the others don't.
- **Run status** — NOT_STARTED / IN_PROGRESS / COMPLETED / ABORTED. See ENT-003. "Closed" means
  COMPLETED or ABORTED; there is deliberately no separate "CLOSED" value.
- **Review standing** — OUTSIDE_REVIEW / IN_REVIEW / APPROVED; the review record's own read on a
  subject, derived from (not independent of) the subject's own lifecycle/plan status. See
  ENT-004.
- **Grant** — a role assignment to a user or a team, at SYSTEM, COMPANY, or PROJECT scope. See
  DEC-001.
- **Qualifier** (ALL / OWN / PLAN_SCOPE) — restricts *which rows* a held permission covers, not
  whether it's held.
- **Company Member baseline** — the automatic, non-assignable, non-revocable `company:read`
  every member gets on joining a company.
- **Automation Service** — the non-human role attached to a CI/API token, never a person. Shown as
  **CI credential** on screens, except the **API tokens** screen, which shows the code name.
- **Evidence** — a file (typically a screenshot) attached to a recorded execution result.
- **Artifact** — a registered reference to an external document relevant to a project or one
  plan (not a document store in itself — see AREA-006's open question).

## Settled 2026-11-28 — system plan 024 interview

Each term was stated or chosen by the product owner in the `/product:plan-system` interview of
2026-11-28. Built so far: the two project roles (plan 034, 2026-12-20). The rest is not built yet.

- **Manager** — the person on a project who changes its settings and adds or removes its people.
  One of the two project roles. Called `Manager` in code (role; `Role.ManagerId`). Avoid: Project
  Manager, Test Lead, project admin.
- **Member** — anyone on a project. A Member may do everything in the project except what is a
  Manager's. One of the two project roles. Called `Member` in code (role; `Role.MemberId`). Avoid:
  Test Engineer, Viewer, contributor.
- **Area** — one of a project's functional areas (`Payments`, `Onboarding`). One list per project,
  used by issues, test cases and the sections of a cut release, so the three line up.
  ~~Feature (classification)~~ → Area: the existing case classification becomes this list.
  Avoid: Feature (classification), functional area, component, section.
- **Audience** — who a change reaches: customer facing, operator facing or internal. Carried by an
  issue and used to group a cut release. Avoid: level.
- **Stack** — one separately released part of a project's product (`Backend`, `Frontend`,
  `Mobile`). A project configures its own list; every buildable issue carries exactly one, and
  each stack has exactly one open release at a time. Avoid: component, platform, track.
- **Release state** — Open (collecting issues as their work merges; on the dev environment) →
  Cut (list fixed; tested on stage) → Closed (in production and its smoke test passed).
  Avoid: Planned, Released (the two states the code has today).
- **Release cut** — the moment one stack's open release has its list of issues fixed and is handed
  to testing; the stack's next release opens at the same moment.
  ~~The list is the issues assigned beforehand plus the finished ones a person confirms~~ →
  the list is whatever the open release holds, because an issue joins it when its work merges.
  Avoid: release freeze, code freeze.
- **Ships together** — a dependency between issues of different stacks: one cannot work on an
  environment without the other, so their releases are cut and closed together.
- **Verdict** — a tester's pass or fail on one issue in a cut release, with a note and evidence.
  Not an execution result (a test case's outcome in a run) and not release readiness, which the
  code calls `ReleaseVerdict` today.
- **Own key** — a person's own model-account key. AI actions that person triggers run on it.
- **Server agent** — the AI a Manager configures for a project. It does the AI work nobody is at
  the keyboard for. Avoid: bot, system agent.
- **Assistant** — a person's own AI app connected to the product, acting as that person and never
  with more reach than they have; since 2026-12-20 never more than a Member's. Called `Agent` (token
  role) in code. Avoid: agent account, bot user.

## Settled 2026-12-12 — plan 024 F1 interview (two project roles)

Settled by the product owner in the `/product:plan-feature` interview for F1 on 2026-12-12; ~~not built
yet~~ → built by plan 034, read in code on 2026-12-20; spec
`docs/specs/2026-12-12-two-project-roles-design.md`.

- **Manager** (sharpened) — called `Manager` in code. Always a named person, never a team. Every project keeps at least one,
  except when the only Manager is removed from the company.
- **Member on every project** — a Member grant a Company Admin gives a person or a team for every
  project of the company, present and future. Only a Company Admin gives or removes it; a project's
  Manager cannot take that person off their project. There is no "Manager on every project".
  Called a `Member` grant with no project (`projectId` null) in code; shown as **The company** on
  People. Avoid: company-wide role, inherited role.
- **CI credential** — the token a build pipeline uses on one project: it reads the project's cases,
  issues and board, posts results and evidence, adds cases ~~only to the quarantine folder~~ →
  anywhere in the project (no quarantine folder exists, 2026-12-20), and creates, edits, moves and
  comments on issues; it never deletes. A project's Manager or a Company Admin creates it. Called
  `Automation Service` (token role) and `CiCredential` in code. Avoid: automation token, service
  account.

## Settled 2026-12-12 — plan 024 F2 interview (media on issues and comments)

Settled by the product owner in the `/product:plan-feature` interview for F2 on 2026-12-12; ~~not built
yet~~ → built by plan 035, read in code on 2026-12-20; spec
`docs/specs/2026-12-12-media-on-issues-and-comments-design.md`.

- **File** — what a person pastes, drops or picks onto an issue, a comment, a test case, run
  evidence or a doc page: a screenshot, a screen recording or anything else, up to 100 MB. Shown
  inside the text where it was pasted; a file the text no longer shows stays listed under it until
  its uploader or a Manager removes it. Called `Attachment` in code (`Tcms.Storage`; owner types
  `ISSUE`, `ISSUE_COMMENT` and `DRAFT` for one not yet saved). Avoid: media item, asset,
  upload (as a noun).
- **Upload link** — a one-time address, valid 15 minutes, that an assistant on the hosted
  connection sends one file to. It belongs to the person who asked for it and to one issue. ~~Sending
  the file puts it on the issue~~ → the sent file is held unsaved until it is attached, and may be
  attached to any issue of the project (open question). Called `UploadLink` in code
  (`Tcms.Tracker/Attachments`). Avoid: signed URL, presigned link.
- **Edited** (comment) — a comment its author changed after posting; it shows the time of the last
  change and keeps no earlier version. Called `editedAt` (`IssueComment`) in code.
