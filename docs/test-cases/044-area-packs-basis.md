# Test Basis — Area packs: what to check and a run prompt (044)

**Sources**: `docs/specs/2026-12-20-area-packs-design.md` (spec, sha256 `e18457ed04a7`);
`docs/plans/044-area-packs.md` §2, D1–D14; `docs/test-plans/044-area-packs.md` v1 (sha256 `a501d8949034`);
`docs/specs/openapi.yaml` (C1's operations and schemas, uncommitted when read); `#observed` code at `19fdb2af`:
`frontend/src/lib/labels.ts` (state words), `backend/src/Tcms.Auth/Oidc/OidcOptions.cs:13` (the public address).
**Scope**: the sheet entry and its hold rule, staleness, writing and its jobs, the material, the prompt, the stack's
procedure, the tester note, evidence only (entry, part, verdict), the screens S1–S4, the CLI and MCP surfaces.
Out: results reported by an assistant and runbooks (F16), a version history of an entry, performance.
**Analyzed**: 2026-12-22 · **Status**: draft — Q-1…Q-18 below wait for the spec owner.

## 1. Summary

A cut release gets one sheet entry per issue, grouped by area part, written by an AI job, a person or a tester's
assistant. A part has a tester note, and a prompt built on each read that sets the assistant to work on it. An entry
a person saved is held against every machine write until that person, or another, asks for a redraft.

The rules, tables, states, fields, error codes and journeys are the spec's `## Architecture`, `## Error handling`,
`## API surface`, `## Data model`, `## Experience` and plan §2. They are not copied here; the suite's Worked examples
W-2, W-3 and W-6 restate the writer table, the writing table and the default procedure as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member (tester, developer), Manager, Company Admin, Instance Admin (session) | read pack, material, prompt; save entries (held); set the note; ask for writing |
| Manager and above (session) | also set a stack's procedure |
| A person's assistant, the writing job, any API token | read pack, material, prompt; save entries not held; no note, no procedure, no asking |
| CI credential | `403` on reads and saves; `403 person-required` on note, procedure, asking |
| No grant · another company | `404` |

## 3. Risk

**H** (P1): a person's edit overwritten; a held entry released by the wrong write; text from an issue or comment
obeyed; the job changing more than sheets; a writing loop or an unasked spend of a key; isolation; the prompt leaving
out an issue, a re-test or a need. **M** (P2): screen states, surface convenience, field limits. **L** (P3): none
designed beyond error guessing.

## 5. Journeys

| # | Actor · goal | Business outcome, and where it shows | Source |
|---|---|---|---|
| J-1 | Tester · start testing a part with her assistant | the assistant has the prompt of that part | spec J1 |
| J-2 | Tester · read what to check and record verdicts | verdicts on the release page; open questions in one place | spec J2 |
| J-3 | Member · get the sheets written on their key | entries on the parts; the jobs name them as payer | spec J3 |
| J-4 | Member · correct an entry | the correction stands, marked "Edited by", against later redrafts | spec J4 |
| J-5 | Manager · set a stack's procedure | the stack's prompts carry it | spec J5 |
| J-6 | Nobody · a cut writes the sheets | every issue of every part has an entry | spec "Data flow" 1–4, AC1 |
| J-7 | Tester's assistant · follow the prompt | entries read and written, part taken, report to the tester | spec "The prompt", AC12 |
| J-8 | Developer and tester · fail, fix, re-test | the entry redrafted or kept, the issue listed to re-test | spec "Data flow" 6, AC9 |
| J-9 | Team with AI off · the same work by hand | entries by hand and by assistant; a complete prompt | AC3 |

## 8. Connections

**Built from:** docs and contract (thin): `docs/business-model/` has no events, shared-data or invariants files.
Ids `X-n` and `I-n` are local to this basis.

### Triggers and chains

| Id | Trigger | Reaction | On failure | Source |
|---|---|---|---|---|
| X-1 | release cut | `tracker.pack_write_requested` → one `pack.write` job per part → entries | job waits with a reason; written entries stay | plan §2 "When writing is asked for" |
| X-2 | failed issue reaches `DONE` again | its unheld entry marked; a job for its part | held entry kept, reads before the fix | plan §2 |
| X-3 | issue with no entry moves into a part | a job for that part | — | plan §2 |
| X-4 | a run ends | `assist.pack_job_finished` → next job while entries are missing or marked and ≥ 1 was written | wrote none: no job | plan §2 |
| X-5 | release closed | `tracker.pack_write_cancelled` → pending jobs cancelled | a running job: Q-16 | plan §2 |

### States this feature relies on

| Id | Entity · state | Other owners' triggers legal here | Source |
|---|---|---|---|
| X-6 | release `CUT`, in production | save, note, asking stay legal (still `CUT`) | contract `savePackEntry` |
| X-7 | release `CLOSED` | reads only; carried issues leave the release (Q-5) | AC18; plan 043 §2 "Close" |
| X-8 | issue in a cut release | verdict, status, text, comment, task, linked-page edits; move to another part or area | spec "Staleness", AC10 |

### Shared data

| Field / entity | Other writers | Other readers | Source |
|---|---|---|---|
| issue text, criteria, comments, tasks, linked excerpts, latest failed verdict | tracker, documentation | material version → `changedSince` | spec "Staleness" |
| status entry time, verdict time | plan 043 | `beforeFix`, `RETEST` | plan §2 |
| `release_area` (owner, started) | plan 041, 043; the prompt's `set-area` | pack header; the note lives on the same row (Q-6) | spec "Data model" |
| `release_check.checked` | plan 043 | gains `EVIDENCE`: drawer, contents, history, CLI | spec "Verdicts gain Evidence only" |
| `ai_job` | plan 039 | `listAiJobs` by kind and subject, the release page | spec "API surface" |

### Invariants

| INV | Statement | Threatened by | Enforced? | Source |
|---|---|---|---|---|
| I-1 | a held entry changes only by a session, or by a token after a redraft was asked | job, assistant, fix rejoining | yes (writer table) | plan §2 |
| I-2 | one entry per release and issue | two first writes | yes (unique key) | spec "Tables" |
| I-3 | a closed release's entries and note do not change | a running job | yes (`release-frozen`) | AC18 |
| I-4 | the writing job changes nothing but sheet entries | the job's Member-level credential | `?` — tool list only (Q-9) | AC19; test plan OQ2 |
| I-5 | no token sets a note or a procedure | assistant, CI, job | yes (`person-required`) | AC15 |
| I-6 | nothing crosses company or project | every new operation | yes (RLS) | plan §2; spec "Conventions" |

### KB candidates

The hold rule (I-1), the person-only note and procedure (I-5) and "the writing table" (X-1…X-5).

## Open questions & flags

| Id | Question | Designed against | TP |
|---|---|---|---|
| Q-1 | The prompt's wording and layout are not specified, nor the words for a state and the must-test mark | literals as substrings, case-insensitive; the web's state words; "must test" (`#assumption`) | — |
| Q-2 | Which page is "the connect page (F6)"? | `<public>/account/assistants` | — |
| Q-3 | Does "the release page's address for this part" select the part, and how? | only `<public>/projects/{projectId}/releases/{releaseId}` is asserted | — |
| Q-4 | How does the prompt name "the project": name, key or id? | its name (`Parcel`); its id is in the release page address | — |
| Q-5 | A close moves failed issues out of the release. Is a carried issue's sheet still readable in the closed release (AC18)? | `open question` | — |
| Q-6 | The note is on the part's row, which plan 041 removes when the part empties. Is the note meant to be lost? | `open question` | — |
| Q-7 | A held entry's issue is fixed and nothing else in the part is missing or marked: is a job still queued? | no case asserts a job | — |
| Q-8 | With AI off, is **Redraft** an "AI control"? | hidden | OQ3 |
| Q-9 | AC19 rests on the job's tool list; the server would accept another write by that credential | the tool list is the boundary | OQ2 |
| Q-10 | A token sends a stale `lockVersion` | `409 entry-changed` | OQ4 |
| Q-11 | "At most 10 entries a run" is an instruction only | unverified | OQ5 |
| Q-12 | A redraft asked while the part's job runs gets no second job; if the run writes nothing the mark waits | `open question` | OQ6 |
| Q-13 | The **Close by evidence** switch is a save, so it holds the whole entry | intended, by the writer table | OQ7 |
| Q-14 | A signed-in save that sends an old `materialVersion`: the spec says a signed-in save takes the current one; plan B2 and the contract say the passed one, else current | cases send none | — |
| Q-15 | Whose name is `writtenBy` for a server agent's job? | a user is named; which is not asserted | — |
| Q-16 | A job already running when the release closes: what state does it end in? | its writes are `422 release-frozen`; state `open question` | — |
| Q-17 | Test plan `TP-023` reads "no note section" for "No area", but the contract lets "No area" have a note | a note there shows; none set, none shown | TP-023 |
| Q-18 | A run that fails after writing: does it also queue the next run, or only a run that ends `DONE`? A retry of the failed job writes the rest either way | no case asserts a further job | TP-073 |
