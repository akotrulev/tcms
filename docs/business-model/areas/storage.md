# Disk space used by files

See how much disk the attached files take, and when uploads are refused.

## In short

- A Company Admin sees their company's total and the size for each project that holds files.
- An Instance Admin sees the server's total, used and free space, and each company's total.
- The page warns an Instance Admin when less than 10% of the disk is free.
- An upload that would leave less than 5% of the disk free is refused.

## Who uses it

| Who | What they do here |
|---|---|
| Company Admins | See what their company's files take, project by project. |
| Instance Admins | Watch the server's disk and each company's share of it, as well as what a Company Admin sees. |

## How it fits together

One disk holds the files of every company. Every upload is checked against its free space, and administrators read what the files take.

- **Disk reserve** — the share of the disk that uploads are to leave free.

```mermaid
flowchart LR
  upload["An upload"] -->|"Leaves at least 5% free"| stored["File stored"]
  upload -->|"Would leave less"| refused["Upload refused"]
  company["Company Admins"] -->|"See what your company's files take"| sizes["Sizes by project"]
  instance["Instance Admins"] -->|"Watch the server's disk"| disk["Disk and company totals"]
```

## For Company Admins

### See what your company's files take

**Where:** **Administration** › **Storage**

1. Open **Storage**.
2. Read your company's total and the size of each project under **Projects**.

**What happens next**

- Projects that hold files are listed, largest first. Sizes are shown in GB at most.
- A Member or a Manager who is not an administrator does not get this page in the menu.

## For Instance Admins

### Watch the server's disk

**Where:** **Administration** › **Storage**

1. Open **Storage**.
2. Read the total, used and free space under **Disk**.
3. Read each company's total under **Companies**.

**What happens next**

- With less than 10% of the disk free, the page warns you that the disk is running low.

**Example**

The disk holds 200 GB and has 10.05 GB free.

Warning level = 200 GB × 10% = 20 GB

Reserve for uploads = 200 GB × 5% = 10 GB

10.05 GB is below 20 GB, so the page shows the warning. A 20 MB file leaves 10.05 GB − 20 MB = 10.03 GB, so it is accepted.

A 60 MB file would leave 10.05 GB − 60 MB = 9.99 GB, so it is refused.

## Rules and limits

| Rule | Value | Where you meet it | Can it be changed? |
|---|---|---|---|
| Disk reserve | An upload that would leave less than 5% of the disk free is refused, and nothing of it is stored | *Watch the server's disk* | by a deployment setting |
| Low-space warning | Less than 10% of the disk free | *Watch the server's disk* | by a deployment setting |
| What counts | Files on issues, comments, test cases, run results, runbook run results, pages and artifacts, unsaved uploads included | *See what your company's files take* | no — fixed in the system |
| Who sees the figures | A company's sizes: its Company Admins and Instance Admins. The disk and all companies: Instance Admins | everywhere | no — fixed in the system |

## How it is calculated

### Whether an upload is accepted

Free afterwards = Free space − Size of what is sent

The upload is accepted when Free afterwards is at least Total space × 5%.

Where: the web app and the command line send a little wrapping with each file, and it is counted. A file over about 1 MB is also held in a temporary copy while it arrives. Where that copy is on the same disk, the file needs about twice its size above the reserve.

### What a project's files take

Project total = SUM(size of each of the project's files)

## See also

- [Work: descriptions, comments and files](work.md) — where people attach and remove files.

## Open questions

These are questions for the product owner that the code cannot answer. Write the answer in the last column.

| # | Question | Why it matters | Answer |
|---|---|---|---|
| Q1 | Should uploads that nothing has saved count in a company's and a project's size? | They count until they are deleted, a day or more later | |
| Q2 | Copying a test case copies its files without checking the reserve. Is that intended? | A copy can take the disk below the reserve | |

## About this document

**Created:** 2026-12-20
**Last updated:** 2026-12-23
**Describes:** the product as it was on 2026-12-23
**Screenshots:** pending — the lab runs the main line, which does not yet hold this screen

<!-- guide · id: AREA-008 · owner: product:doc-business-model · source: documenter @ 4f341750 · spec: 2026-12-12-media-on-issues-and-comments · audience: shareable -->
