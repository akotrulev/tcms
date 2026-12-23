# Releases: planning work into each stack's open release

Plan the work of each part of your product into its open release, and see where every release stands.

> [!IMPORTANT]
> A stack always has exactly one open release. Nobody creates, deletes or publishes a release by hand: a stack brings its open release with it.

## In short

- Every issue except an epic can be tagged with a stack, planned for that stack's open release (targeting), and moved in when its work is in.
- A Member edits the open release's version, target date and description; the version only has to be unique within its stack.
- The release list groups releases by stack, and the timeline, calendar, burn-up and project overview follow the same releases.
- A release counts every issue targeting or in it once, and an issue whose parent is in the same release is not counted again.
- A Manager cuts the open release, which fixes its list for testing; a Member closes it once it has been in production.

## Who uses it

| Who | What they do here |
|---|---|
| Members | Tag issues with a stack, plan them for the open release, move them in, edit the open release, read the release list, timeline, calendar and burn-up. Their AI assistant can do the same for them. Managers and Company Admins can do all of it. |
| Build pipelines | Tag and move issues with a CI credential, and post test results that name a stack. They cannot read the release list or edit a release. |

## How it fits together

- **Stack** — one separately released part of a project's product: Backend, Frontend, Mobile. A Manager sets them up, see *Stacks: set up and retire*.
- **Open release** — the one release of a stack that is collecting work, with a version, an optional target date and a description.
- **Targeting** — an issue planned for the open release, not yet done in it. It counts towards the release's scope.
- **In the release** — an issue whose work is in the open release. It counts as done.
- **Cut** and **Closed** — the two later states of a release. Their list of issues is fixed.

```mermaid
flowchart LR
  member["Member tags an issue with a stack"] -->|"Target the open release"| target["Targeting"]
  target -->|"Move in"| inrel["In the release"]
  inrel -->|"Move out"| target
  target -->|"Shown on the release list"| seen["Everyone sees where it stands"]
  inrel -->|"Counted as done"| seen
```

## For Members

### See the project's releases

**Where:** **Releases**

1. Open **Releases**. Each stack is a group, in the order a Manager set, with its open release first, then Cut, then Closed, newest first.
2. To narrow the list, choose a stack in *Stack* or a state in *State*, and choose **Clear filters** to start again.
3. To see an archived stack's releases, choose **Archived stacks**. It is collapsed until you open it.
4. To open a release, choose its version.

**What happens next**

- Each row shows its version, state, target date, description, “1 in · 0 targeting” and its test-run result. An open release also shows its readiness; a cut or closed one shows what testers passed, failed and left.
- A cut release marked as deployed reads **In production**.
- **Runbooks** opens the [tests kept for each area](runbooks.md).
- There is no **New release** and no **Mark released**.
- If the project has no active stack, the list says “No stack, so no release”, with a link to **Settings → Stacks** for a Manager.

### Open a release

**Where:** **Releases** › a release

1. Read the header: its state and, for an open release, its readiness and target date.
2. Read the two lists of an open release, *In the release* and *Targeting*, and the readiness panels below them.
3. To see the release's burn-up, choose **Burn-up**.

**What happens next**

- The burn-up draws once the release has an issue, and reads “In the release” against “Total scope”.
- A Cut or Closed release shows no **Edit**, **Move in**, **Move out** or readiness panels. It lists its issues by audience and area, with their test results.

### Change the open release's version, date or description

**Where:** **Releases** › the open release › **Edit**

1. Choose **Edit**.
2. Change *Version*, *Target date* or *Description*.
3. Choose **Save**.

**What happens next**

- The release shows the new values, and the timeline and calendar follow.
- Clearing the target date takes the release off the dated timeline and calendar.
- Backend and Frontend may both have a release 2.4: they are two releases.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| *Version* is empty | “Give it a version.” | Type a version |
| The stack already has that version | “This stack already has a release called 2.4.0. Versions are matched without regard to case, so two that differ only in capitals would be one version twice. The same version in another stack is a separate release and is not affected.” | Choose another version |

### Tag an issue with a stack

An issue needs a stack before it can be planned for a release.

**Where:** **Work** › the issue › *Stack*

1. Choose a stack in *Stack*, or “— none —” to clear it. **Create** › **Issue** has the same field.
2. If the issue targets or is in an open release, it moves to the new stack's open release and keeps its state.

**What happens next**

- Clearing the stack takes the issue out of its release.
- The picker lists active stacks only; an archived stack an issue still carries shows as “Backend (archived)”.
- An epic has no *Stack* field.

**If it doesn't go through**

| Situation | What you see | What to do |
|---|---|---|
| The issue is an epic | “An epic spans stacks, so it carries neither a stack nor a release. Put the stack and the release on its stories and tasks.” | Set it on a story or task |
| The stack is archived | “That stack is archived, so nothing new is placed in it. Unarchive it in Settings → Stacks, or choose an active stack.” | Ask a Manager, or choose another stack |
| The issue is in a Cut or Closed release | “This issue is in release 2.4.0, which is cut. Its stack and release no longer change: what was cut is what testers and CI were told.” | Leave it as it is |

### Plan an issue for the open release

**Where:** **Work** › the issue › *Release*

1. Choose a stack first. Without one, the field says “Choose a stack to plan this into its open release.”
2. Choose **Target** followed by the stack and version, for example **Target Backend 2.5.0**.

**What happens next**

- The field reads **Targeting** with a link to the release, and the issue is listed under *Targeting* on the release.
- **Take out of the release** removes the plan.

### Move an issue in or out of the release

**Where:** **Work** › the issue › *Release*, or **Releases** › the open release

1. Choose **Move in** on an issue that is targeting. An issue with a stack and no release is targeted first.
2. To undo it, choose **Move out**.

**What happens next**

- The issue reads **In the release**; after **Move out** it is **Targeting** again.
- The release's counts and its burn-up change; see *What a release counts*.

**Example**

Backend 2.5.0 holds story A, with its task A1, a task B and a task C. A, A1 and C are moved in; B is targeting.

- The release counts three issues, and “2 in · 1 targeting” shows on the list.
- The burn-up reads “In the release” 2 against “Total scope” 3.

### See the open releases on the timeline, calendar and overview

**Where:** **Work** › **Timeline**, **Work** › **Calendar**, and **Overview**

1. On **Timeline**, read one lane per active stack. An open release is drawn on its target date and lists the epics with an issue targeting or in it; one without a date reads “no target date”.
2. On **Calendar**, find an entry such as “Backend 3.0.0 target” on its date.
3. On **Overview**, read **Open releases**: one line per stack with its version, target date and “1 in · 0 targeting”.

**What happens next**

- Epics none of whose issues is in a release sit under **Unscheduled**.

### Work with releases from the command line

**Where:** the product's command-line tool

1. List stacks, then the releases of one, and read a release by its stack and, if you like, its version.
2. Change the open release's version, date or description.
3. Tag an issue and place it, with *target*, *in* or *none* for the place.
4. Create an issue with a stack, and a run with a release and a stack.

```text
tcms stack list
tcms release list --stack Backend --state open
tcms release show Backend 2.4.0
tcms release edit Backend --version 2.5.0 --date 2027-01-15
tcms issue edit ACME-118 --stack Backend --release in
tcms run create --name Nightly --release 2.4.0 --stack Backend
```

**What happens next**

- A release is always named by its stack, never alone. The commands that made and published a release are gone.

### Have your assistant plan and read releases

**Where:** your own AI assistant, connected to the product

1. Ask it to list the project's stacks, show a stack's open release, or change its version, date or description.
2. Ask it to set an issue's stack, target the open release, move the issue in, or take it off.

**What happens next**

- It acts as you, with no more reach than a Member, and cannot manage stacks.

## For build pipelines

### Tag and move issues from a pipeline

**Where:** the pipeline's own steps, with the command-line tool

1. Set an issue's stack, target the open release or move the issue in, as in *Work with releases from the command line*.

**What happens next**

- The same rules apply as for a Member.
- A pipeline that edits a release is refused.

### Post test results that name a stack

**Where:** the pipeline's own steps

1. Post the results with the release version and the stack's name, for example version 2.4.0 and stack Backend.

**What happens next**

- The results count for that stack's release only, whatever the case of the name.
- Results with a version and no stack count for the one release of that version when a single stack has it, and for none when several do. The release list then says, for example, “3 results posted without a stack”.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Open releases per stack | Exactly one while the stack is active; none while it is archived | everywhere | no — fixed in the system |
| Release version | 1 to 40 characters of any text, unique within its stack without regard to capitals | *Change the open release's version, date or description* | on the release's **Edit** |
| Release states | Open, then Cut, then Closed | everywhere | no — fixed in the system |
| Who edits an open release | A Member, Manager or Company Admin; never a build pipeline | *Change the open release's version, date or description* | no — fixed in the system |
| Who reads the release list | A Member, Manager or Company Admin; a pipeline reads the stack list only | *See the project's releases* | no — fixed in the system |
| A Cut or Closed release | Its version and target date no longer change; its description still can | *Change the open release's version, date or description* | no — fixed in the system |
| An issue's stack | Any issue but an epic; active stacks only | *Tag an issue with a stack* | on the issue |
| An issue's release | Only the open release of its own stack, and only once it has a stack | *Plan an issue for the open release* | on the issue |
| A stack change | Moves an issue to the new stack's open release, keeping Targeting or In; clearing the stack clears the release | *Tag an issue with a stack* | no — fixed in the system |
| Frozen issues | An issue in a Cut or Closed release changes neither stack nor release, and cannot be deleted | *Tag an issue with a stack* | no — fixed in the system |
| Results naming a stack | Match the stack's name without regard to capitals | *Post test results that name a stack* | no — fixed in the system |

## How it is calculated

### What a release counts

```text
Scope = issues targeting + issues in the release
Done = issues in the release
```

Where: epics are not counted, and an issue whose parent is in the same release is not counted again. The release list, the readiness and the burn-up all use these figures.

### A release's readiness

For an open release. It counts the cases [linked to the issues](release-cases.md#link-test-cases-by-hand).

- **Ready** — every counted issue is in, tests ran against the release, and none failed, is blocked or has not run.
- **Not tested** — every counted issue is in and no test ran against the release.
- **Not ready** — anything else.

## Good to know

### Can I close a release here?

Yes. A cut release is closed from its page once it is in production; see *Releases: put a release into production and close it*. An import also makes closed releases.

### What happened to the releases that existed before stacks?

They were removed. Their issues fell to no release, and test runs kept their version text.

## See also

- [Releases: cut a release and share out its testing](release-testing.md) — what happens when a release is cut.
- [Releases: put a release into production and close it](release-shipping.md) — what comes after testing.
- [Stacks: set up and retire](stacks-setup.md) — adding, renaming and archiving the stacks the releases belong to.
- [Releases: issues that ship together](release-needs.md) — saying one issue needs another.
- [Work: descriptions, comments and files](work.md) — what an issue's description and comments hold.
- [Identity & Access](identity-access.md) — who is a Member or a Manager, and CI credentials.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | A Cut or Closed release freezes its version and target date but its description still changes. Is that intended? | The plan's summary says an edit is refused once a release is cut |  |
| Q2 | Release dates read 2027-01-15 on the screens. Is that the date style people should see? | The test cases for this feature wrote 15 Jan 2027 |  |
| Q3 | A build pipeline cannot read the release list, so it cannot ask for the open release's version. Is that intended? | A pipeline that names a version must be told it |  |
| Q4 | An archived stack with no release has no group, so **Archived stacks** appears only once one has a release. Is that intended? | A Manager may look for the archived stack there |  |
| Q5 | Results that name a version and no stack count for no release when two stacks share the version. Should the pipeline be warned? | Only the release list shows the count |  |

## About this document

**Created:** 2026-12-20
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — the lab runs the main line, which does not yet hold these screens

<!-- guide · id: AREA-009 · owner: product:doc-business-model · source: documenter @ e12dc2f2 · spec: 2026-12-20-stacks-and-open-releases-design, 2026-12-20-test-and-close-a-release-design, 2026-12-20-test-cases-by-area-design · audience: shareable -->
