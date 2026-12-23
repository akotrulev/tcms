## Test Cases: Findings verified before they are logged

**Source**: `docs/specs/2026-12-20-findings-design.md` AC1–AC18, J1–J4 — basis `docs/test-cases/046-findings-basis.md`
**Test plan**: `docs/test-plans/046-findings.md` v1 (`TP-` rows in Source)
**Coverage**: full
**Techniques applied**: use-case (J1–J4 and five more goals), decision tables (complete 3/3, logging 6/6, outcomes
3/3), state transition (finding lifecycle, release state), role × action, EP, 2-value BVA on every limit, invariant
attack, concurrent pairs
**Balance**: journeys 12 · rules and calculations 25 · states and permissions 14 · data, interaction, temporal,
concurrency 20 · field 5 (76 cases; field 7 %); P1 67, P2 9; positive 46, negative 30
**Generated**: 2026-12-23 (written before the behaviour; nothing was run)

### Setup (shared preconditions — run once before the suite)

- **Environment**: a local stack from the commit under test (plan 046 complete), `$API=http://localhost:8080/api/v1`,
  web `$WEB=http://localhost:5173`; `curl`, `jq`, `psql`, `tcms` and the MCP server built from `packages/`. AI is
  off: a token with a script plays the assistant.
- **People**: **Mara** (Manager), **Milo** (Member), **Nora** (Member, tester), **Zed** (same company, no grant on
  the project), **Uma** (Manager in company **Umbra**).
- **Credentials**: `Nora-A`, `Milo-A` (their own assistant tokens, purpose `API`); `Nora-APP`, `Nora-SRV` (further
  tokens of Nora, `purpose` set by SQL to `IN_APP_ASSISTANT`, `SERVER_AGENT`); `CI` (a CI credential of the
  project). "Session" is a signed-in person.
- **Project `FI`** — a project of the case's own (a cut is final): stacks **Backend** (release `2.4.0`, then open
  `2.5.0`) and **Frontend**, areas **Payments**, **Accounts**. Keys below are names; a run uses the keys the
  project gave.

| Key | What it is | In `2.4.0` |
|---|---|---|
| FI-10 | epic *Refund approvals* | — |
| FI-12 | story *Refund a card payment*, Payments, epic FI-10 | yes, for testing |
| FI-13 | task of FI-12, *Refund endpoint* | under FI-12 |
| FI-14 | **Bug** *Split payment refund total is wrong*, Payments | yes, for testing |
| FI-15 | **Bug** *Refund rounding on partial amounts*, child of FI-12 | under FI-12, not an issue for testing |
| FI-16 | story *Email the receipt*, Accounts, no epic | yes, for testing |
| FI-20 | *Payment confirmation is slow*, open | no |
| FI-21 | *Second approver is skipped for transfers*, open | no |
| FI-22 | *Second approver banner overlaps the total*, **Done** | no |
| FI-23 | *Export payments as CSV*, open | no |

- **CUT** — FI-12, FI-13, FI-14, FI-15, FI-16 are moved to Done and Mara cuts Backend `2.4.0` (release `R`).
- **RUN1** — CUT; `Nora-A` starts run 1 of Payments with `build:"2.4.0+318"`, `environment:"stage"`. Test **T4**
  *Refund above the limit* carries FI-12; its result is **failed**, surface screen, seen `The refund is sent at
  once; no second approver is asked.`, file `refund-total.png` (image). `R2` is a second run of Payments started
  by Milo.
- **The findings** (recorded in this order, so the numbers are 1–4; `Nora-A` records F1–F3, Milo F4):

| Id | Kind, severity, found in | Report | Files |
|---|---|---|---|
| F1 | BUG, HIGH, FI-12, cites T4 | **W-T1** | T4's `refund-total.png`; own `api.log` (uploaded after it) |
| F2 | QUESTION, MEDIUM, FI-12 | title `A refund of 0.00 EUR is accepted`, steps `1. Refund 0.00 EUR on PAY-881.`, actual `The refund is accepted.`, account `tester.anna, payment PAY-881`, noFileReason `The API answers 200 with an empty body.` | none |
| F3 | BUG, LOW, no found-in | **W-T2** | none |
| F4 | BUG, MEDIUM, FI-14, `stillFails` | title `Split payment refund total is wrong`, steps `1. Refund a split payment of 90.00 EUR.`, expected `The total reads 90.00 EUR.`, decidedBy `FI-14`, actual `The total reads 45.00 EUR.`, account `tester.anna, payment PAY-902`, noFileReason `Seen on screen.` | none |

- **Recipes** — **REC(body)** = `POST /releases/{R}/findings` · **GET(n)** = `GET …/findings/{id of n}` ·
  **LIST(query)** = `GET /projects/{FI}/findings` · **LOG(n, body)** = `POST …/log` · **CLOSE(n, body)** =
  `PUT …/closure` · **REOPEN(n)** = `DELETE …/closure?rowVersion=` · **READ** = `GET /releases/{R}/contents`.
  Every write sends the `rowVersion` last read unless the case says otherwise.
- **"Nothing changes"** after a refusal: GET(n), READ, the issues' comments and verdicts and the issue count read
  as before, and no audit event.
- **Environment needs**: SQL as the Postgres superuser (token purpose, schema case); files of 104 857 600 and
  104 857 601 bytes.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|---|---|---|---|---|---|---|---|---|---|
| TC-FND-001 | A Member verifies a finding and it becomes a linked bug | P1 | positive | use-case (main, J1) | AC6 · AC8 · AC2 · TP-001 | RUN1, F1–F4 | 1. Milo opens the release page → `4 findings to verify`; FI-12's row lists findings 1 and 2<br>2. He opens finding 1 → report, `refund-total.png`, `api.log`; **Verify and log**<br>3. The dialog shows similar; nothing is preselected<br>4. **New bug**: title as F1, priority `High`, stack `Backend`, area `Payments` → confirm<br>5. **Record a verdict on FI-12** is offered | One Bug exists with the W-T1 description, priority HIGH, stack Backend, area Payments, epic FI-10. Finding 1 reads **Logged**, the bug's key, Milo and the time; FI-12's row shows the key; the header reads `3 findings to verify`; FI-12 has no new verdict | W-NB |
| TC-FND-002 | An incomplete finding names its parts, is completed in place and then logged | P1 | positive | use-case (exception, J1) | AC2 · AC6 · TP-001 · TP-031 | RUN1; F3 recorded with title and kind only | 1. Milo opens it → **Not complete**, naming Steps, What happened, Account, Evidence, Expected result, Decided by; **Verify and log** cannot log it<br>2. He fills steps, actual, account, noFileReason, expected, decided by as W-T2 → **Save**<br>3. **Verify and log** → New bug | Not complete is gone after step 2; step 3 creates the bug with the W-T2 text | W-T2 |
| TC-FND-003 | A second person's edit is shown to the first, whose typed text stays | P1 | negative | use-case (exception, J1) | AC12 · TP-001 · TP-041 | RUN1, F1 open in Milo's and Mara's browsers | 1. Mara changes actual to `Sent with no approver.` → **Save**<br>2. Milo, not reloaded, types `No approver dialog.` in actual → **Save** | Milo is told the finding changed, sees Mara's `Sent with no approver.`, and his `No approver dialog.` is still in the field; the stored actual is Mara's | — |
| TC-FND-004 | A bug that still fails gets a Failed verdict and no second bug | P1 | positive | use-case (main, J2) | AC7 · TP-002 | RUN1, F4 | 1. Milo opens finding 4 → **Verify and log**<br>2. **FI-14 still fails** is preselected; neither **Screen checked** nor **API only** is selected<br>3. Choose **Screen checked** → confirm<br>4. Open the release page | FI-14's row reads **Failed**; its card is back in Working; no issue was created; finding 4 reads Logged, `FI-14` | — |
| TC-FND-005 | A question is ruled a bug and becomes verifiable | P1 | positive | use-case (main, J3) | AC9 · TP-003 · TP-020 | RUN1, F2 | 1. Milo opens finding 2 → **Verify and log** is not offered<br>2. **It is a bug** → expected `A refund of 0.00 EUR is refused.`, decided by `Ruling by Milo, 2026-12-23` → **Save**<br>3. Open FI-12's comments | Finding 2 is a Bug, shows Milo as who ruled and when, offers **Verify and log**; FI-12 holds one new comment as W-R1 | W-R1 |
| TC-FND-006 | A question ruled not a bug is closed with its reason | P1 | positive | use-case (alternate, J3) | AC9 · AC10 · TP-003 · TP-046 | RUN1, F2 | 1. Milo opens finding 2 → **Not a bug**<br>2. Reason `A zero refund voids the authorisation; that is intended.` → confirm | Finding 2 is Closed as not a bug, shows Milo (`closedBy`) and the reason; FI-12 holds one new comment as W-R2; the count to verify drops by 1 | W-R2 |
| TC-FND-007 | A finding is written from a failed result and saved | P1 | positive | use-case (main, J4) | AC17 · AC2 · TP-004 · TP-005 · TP-006 | RUN1, no findings | 1. Milo opens run 1's page<br>2. On T4's failed result → **Write finding**; the address ends `findings/new?runId=<run 1>&testId=<T4>`<br>3. The form holds title `Refund above the limit`, actual as seen, environment `stage`, build `2.4.0+318`<br>4. Account `tester.anna, payment PAY-881` → **Save**<br>5. Open the run page | The finding exists on run 1 citing T4, numbered 1; the run page lists it with a link to it; `#assumption` for the title (Q-2) | — |
| TC-FND-008 | From a failed run to a fix tested in the next release | P1 | positive | use-case (long) | AC1 · AC4 · AC6 · AC9 · TP-007 · TP-035 · TP-053 | RUN1, F1, F2 | 1. READ → FI-12 lists 1 and 2; `openFindingCount` 2<br>2. Milo logs F1 as a new bug B, records **Failed** on FI-12<br>3. He closes F2 as not a bug<br>4. B is fixed, merged into `2.5.0`, cut and passed | READ(`2.4.0`): finding 1 Logged `B`, 2 Closed, `openFindingCount` 0. B's page reads **Found by testing** finding 1, `2.4.0`, FI-12. B is for testing in `2.5.0` and its verdict there is Passed | — |
| TC-FND-009 | A finding already described by an open issue is linked to it | P1 | positive | use-case (alternate, J1) | AC8 · TP-037 | RUN1, F1 | 1. Milo → **Verify and log** → **Already known**, pick FI-21 → confirm<br>2. Open FI-21 | No issue is created; FI-21 holds one new comment starting `Seen again by testing in Backend 2.4.0 (finding 1).` followed by the W-T1 text; finding 1 reads Logged, `FI-21` | W-EX |
| TC-FND-010 | A developer's assistant working the logged bug reads the report and its files | P1 | positive | use-case | AC16 · AC3 · TP-043 · TP-060 | TC-FND-001 done, bug B | 1. `Milo-A` reads B → description is W-T1, and `attachments` lists `refund-total.png` and `api.log`, `commentId` null, each `url` on B's own path (plan D17)<br>2. It downloads each attachment through B's `GET …/content` | Both files answer `200` with the bytes uploaded; `Range: bytes=0-9` answers `206` | — |
| TC-FND-011 | An assistant records a finding from the shell and reads it back | P1 | positive | use-case | AC15 · AC3 · TP-062 · TP-063 · TP-064 · TP-065 · TP-066 · TP-067 · TP-068 · TP-069 | RUN1; `TCMS_TOKEN=Nora-A` | 1. `tcms release finding-save` with F1's report and `api.log` by path<br>2. `tcms release findings Backend 2.4.0`<br>3. `tcms release finding Backend 2.4.0 1`<br>4. `finding-save` of the whole report with a new actual<br>5. `tcms release finding-note` `seen again in run 1` | Step 2 lists finding 1 with its title, as still to verify; step 3 prints the report, `api.log` and its similar issues; step 4 changes the actual and leaves the other parts as sent; step 5's note is under the finding, `byAssistant` true | Q-9 |
| TC-FND-012 | A release closes with findings open, and they stay workable | P1 | positive | use-case | AC13 · TP-042 · TP-057 | RUN1, F1–F4 open; release ready to close | 1. Mara opens the close dialog → `4 findings still to verify` with a link to the list<br>2. She closes `2.4.0`<br>3. Milo rules F2 a bug, logs F1 as a new bug, F4 as already known on FI-20, closes F3 | The release closes; all four steps succeed; `openFindingCount` goes 4 → 1 (F2, ruled and still open) | — |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|---|---|---|---|---|---|---|---|---|---|
| TC-FND-013 | An empty or blank required part is named missing | P1 | positive | decision table, "Complete" row 1 | AC2 · TP-010 · TP-073 | RUN1 | REC, then update as each row of W-C1 | `201`/`200`; `missing` is exactly the row's array, in that order; the report is saved | W-C1 |
| TC-FND-014 | Evidence is missing only with no file, no cited file and no reason | P1 | positive | decision table, row 2 | AC2 · TP-011 · TP-073 | RUN1 | REC a complete bug as each row of W-C2 | `missing` as the row says | W-C2 |
| TC-FND-015 | Expected and decided by are asked of a bug only | P1 | positive | decision table, row 3 | AC2 · TP-012 · TP-073 | RUN1 | REC as each row of W-C3 | `missing` as the row says | W-C3 |
| TC-FND-016 | Environment and build left out on create are the run's; sent ones are kept | P1 | positive | EP | AC2 · TP-013 | RUN1 | 1. REC without `environment`, `build`<br>2. REC with `"prod-like"`, `"2.4.0+999"`<br>3. REC with `"  "` in both | 1: `stage`, `2.4.0+318` · 2: `prod-like`, `2.4.0+999` · 3: `stage`, `2.4.0+318` (blank is absent) | — |
| TC-FND-017 | A finding that is not open cannot be logged, edited or closed | P1 | negative | decision table "Logging" row 1; state | AC12 · AC10 · TP-029 · TP-075 | F1 logged, F3 closed | LOG, update and CLOSE on each | `422 finding-not-open` six times; nothing changes | W-L |
| TC-FND-018 | A complete question cannot be logged | P1 | negative | decision table row 2 | AC9 · TP-030 · TP-075 | F2 (complete) | LOG(2, `NEW_BUG`) | `422 finding-question`; nothing changes | W-L |
| TC-FND-019 | An incomplete report cannot be logged and the refusal names the parts | P1 | negative | decision table row 3 | AC2 · TP-031 · TP-075 | F1 updated without `account` and `decidedBy` | LOG(1, `NEW_BUG`) | `422 finding-incomplete`; `detail` names both missing parts, the account and what decides it (wording not specified); nothing changes | W-L |
| TC-FND-020 | "Still fails" is not available once the release closed | P1 | negative | decision table row 4 | AC7 · AC13 · TP-032 · TP-075 | F4; Mara closes `2.4.0` | LOG(4, `RETURNED`, `checked:"SCREEN"`) | `422 release-frozen`; no verdict; the finding stays open; `returnable` false | W-L |
| TC-FND-021 | "Still fails" needs a found-in bug counted for testing | P1 | negative | decision table row 5 (EP) | AC7 · TP-033 · TP-075 | RUN1; one complete bug each found in: nothing, FI-13 (Task), FI-12 (Story), FI-15 (bug, not counted) | GET then LOG `RETURNED` on each | Each reads `returnable` false; each `422 not-returnable`; no verdict. F4 (FI-14) reads `returnable` true | W-L |
| TC-FND-022 | "Already known" needs an open, non-epic issue of the project | P1 | negative | decision table row 6 (EP) | AC8 · TP-034 · TP-075 | F1; a second project with issue X | LOG `EXISTING` with FI-10, FI-22, X, `FI-999` | `422 issue-not-open` (FI-10 epic, FI-22 done); `404` (X, `FI-999`); nothing changes | W-L |
| TC-FND-023 | With two refusals possible the earlier row answers | P2 | negative | decision table (precedence) | AC7 · AC9 · TP-075 | as W-LP | Each LOG of W-LP | The problem type of the row | W-LP |
| TC-FND-024 | A new bug is a defect with the chosen fields, linked, and recorded once | P1 | positive | use-case; outcome `NEW_BUG` | AC6 · TP-035 · TP-072 | RUN1, F1 | LOG(1, `{outcome:"NEW_BUG", stackId:Backend, areaId:Payments}`) | `200`, `status` LOGGED, `outcome` NEW_BUG, `issueKey` = a new issue: type **Bug**, title `Refund above the limit asks no second approver`, priority HIGH, stack Backend, area Payments (confirmed, not suggested), parent FI-10, no assignee, no release, must-test false, description W-T1; no verdict on FI-12; `verifiedBy` Milo, `verifiedAt` set; history on FI-12 and the bug; audit `release.finding_logged` | W-NB |
| TC-FND-025 | The bug takes what was sent, else the finding's title and severity; no stack or area when none is sent | P1 | positive | EP | AC6 · TP-035 | RUN1; complete findings as W-NB | LOG each row | The bug's fields are the row's | W-NB |
| TC-FND-026 | The bug reads as the report with an image shown and a log linked | P1 | positive | calculation (composed text) | AC6 · TP-038 · TP-076 | TC-FND-024 done | Read the bug's description | Equals W-T1 (ids: those the finding's `attachments` read) | W-T1 |
| TC-FND-027 | With no file the bug says why, and with no found-in issue the last line names none | P1 | positive | calculation | AC6 · TP-038 · TP-076 | RUN1, F3 | LOG(3, `NEW_BUG`); read the description | Equals W-T2; no image or link line; no `Found while testing FI-` | W-T2 |
| TC-FND-028 | The composer leaves out a section whose field is empty | P2 | positive | EP (unit level only, Q-5) | AC6 · TP-076 | the composer alone | Compose W-T1 with each of `steps`, `expected`+`decidedBy`, `actual` empty | The heading and its body are absent; the other sections are as in W-T1 | — |
| TC-FND-029 | "Still fails" records a Failed verdict on the found-in bug and sends it back | P1 | positive | outcome `RETURNED` | AC7 · TP-036 | RUN1, F4; run 1 finished, FI-14 reported in it | LOG(4, `{outcome:"RETURNED", checked:"SCREEN", replaces:<FI-14's current verdict or absent>}`) | FI-14's verdict: FAIL, SCREEN, note holding `Finding 4: Split payment refund total is wrong` and `The total reads 45.00 EUR.`, `findingId` F4, `findingNumber` 4, run 1; card in Working; no issue created; F4 `outcome` RETURNED, `issueKey` FI-14 | — |
| TC-FND-030 | A verdict recorded meanwhile stops the return | P1 | negative | error guessing | AC7 · AC12 · TP-036 | F4; Mara records a verdict on FI-14 after Milo read it | LOG `RETURNED` with the old `replaces` | `409 check-changed`; Mara's verdict stands; F4 open; nothing changes | — |
| TC-FND-031 | "Already known" comments the report on the issue and creates nothing | P1 | positive | outcome `EXISTING` | AC8 · TP-037 | RUN1, F1 | LOG(1, `{outcome:"EXISTING", issueKey:"FI-21"}`) | FI-21's one new comment is W-EX; the issue count is unchanged; F1 `issueKey` FI-21, `verifiedBy` Milo | W-EX |
| TC-FND-032 | Similar lists what may be the same defect, in order, once each, five at most | P1 | positive | EP + BVA | AC8 · TP-039 · TP-077 | RUN1; W-S | `GET …/similar` | As W-S, row by row | W-S |
| TC-FND-033 | Ruling a question a bug records who and comments on the found-in issue | P1 | positive | decision table | AC9 · TP-020 | F2; one more question with no found-in | 1. Milo's session updates F2 `kind:"BUG"` with expected and decided by<br>2. The same without `expected`, without `decidedBy`, on the other question with both | 1: BUG, `ruledBy` Milo, `ruledAt` set, one comment W-R1 · 2: the first two `400`, nothing changes; the third rules it, no comment anywhere | W-R1 |
| TC-FND-034 | Closing a question as not a bug comments the reason; closing a bug so does not | P1 | positive | decision table | AC9 · AC10 · TP-046 | F2, F3 | 1. CLOSE(2, `NOT_A_BUG`, note W-R2)<br>2. CLOSE(3, `NOT_A_BUG`, note `By design.`) | 1: one comment W-R2 on FI-12, `closedBy` Milo · 2: no comment on any issue | W-R2 |
| TC-FND-035 | A duplicate names another finding that is not itself a duplicate | P1 | negative | decision table | AC10 · TP-048 | F1–F4 open | CLOSE(3, `DUPLICATE` of 1) then CLOSE(4) as duplicate of: 4, 3, 1 | F3 closed, `duplicateOf` number 1; of 4 and of 3 `422 not-a-duplicate-target`, F4 still open; of 1 closes | — |
| TC-FND-036 | The prompt has the assistant record findings and never decide | P1 | positive | EP | AC14 · TP-058 · TP-078 | a Backend pack with no own procedure | `GET /releases/{R}/pack/prompt?areaId=…&part=1` | The **## Report** section holds the W-P substrings; the whole prompt has no `Draft bugs` | W-P |
| TC-FND-037 | A stack with its own procedure keeps the report instructions | P1 | positive | decision table | AC14 · TP-059 | Backend `testProcedure` = `1. Only smoke test.` | The same read | The procedure is the stack's; **## Report** still holds the W-P substrings | W-P |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|---|---|---|---|---|---|---|---|---|---|
| TC-FND-038 | A closed finding reopens, keeps its notes and can be logged | P1 | positive | state transition 0-switch, 1-switch | AC10 · TP-049 | F3 with a note, closed `CANNOT_REPRODUCE` | 1. REOPEN(3)<br>2. LOG(3, `NEW_BUG`) | 1: OPEN; `closeReason`, `closedBy`, `closedAt`, `closeNote` null; the note stands; audit `release.finding_reopened` · 2: LOGGED | — |
| TC-FND-039 | Only an already-known or a deleted-bug finding reopens from Logged | P1 | positive | state transition (all cells) | AC10 · TP-050 | F1 `EXISTING` on FI-21; F3 `NEW_BUG` (live); F4 `RETURNED`; one more `NEW_BUG` whose bug is deleted | REOPEN each | EXISTING and deleted-bug: OPEN, `outcome`, `issueKey`, `verifiedBy`, `verifiedAt` null, FI-21's comment stays · live `NEW_BUG` and `RETURNED`: `422 finding-not-open`, nothing changes; REOPEN of an OPEN one the same | — |
| TC-FND-040 | A finding is recorded only on a cut release | P1 | negative | state transition | AC13 · TP-022 | one open release `2.5.0`; `2.4.0` closed | REC on each | `422 release-not-cut`; `422 release-frozen`; no finding, no number spent | — |
| TC-FND-041 | After the close an open finding is completed and noted, but no file is removed | P1 | positive | state transition | AC13 · AC3 · TP-023 | F1; `2.4.0` closed | 1. Update F1's actual<br>2. Add a note<br>3. Delete `api.log` | 1, 2 succeed · 3 `422 release-frozen`; the file is still served | — |
| TC-FND-042 | After the close a finding is ruled, logged, closed, reopened and noted | P1 | positive | state transition | AC13 · AC5 · TP-042 · TP-052 | F2, F3; `2.4.0` closed | Rule F2, LOG it `NEW_BUG`; CLOSE F3 and REOPEN it; note on closed and on logged | All succeed; LOG `RETURNED` alone is refused (TC-FND-020) | — |
| TC-FND-043 | An assistant records and edits only on its person's runs, and notes any finding | P1 | negative | role × action | AC11 · TP-024 | R2 is Milo's run; one finding of R2 | As `Nora-A`: REC on R2; update Milo's finding; add a note to it | `403`, `403`, `201` (`byAssistant` true); only the note is new | — |
| TC-FND-044 | No token assigns, rules or changes a kind | P1 | negative | role × action | AC11 · TP-025 | RUN1, F2 | As `Nora-A`, `Nora-APP`, `Nora-SRV`, `CI`: assign F2; update `kind:"BUG"` with expected and decided by | `Nora-A`: `403 person-required` · the others `403`; nothing changes | — |
| TC-FND-045 | No token verifies, closes or reopens | P1 | negative | role × action | AC11 · TP-045 · TP-051 | F1 open, F3 closed | The four credentials each: LOG(1), CLOSE(1), REOPEN(3) | `Nora-A`: `403 person-required` · the others `403`; nothing changes | — |
| TC-FND-046 | The product's own AI and CI write nothing about findings | P1 | negative | role × action | AC11 · TP-026 | RUN1, F1 | `Nora-APP`, `Nora-SRV`, `CI`: REC, update, note, remove file | `Nora-APP`, `Nora-SRV`: `403 assistant-not-allowed` · `CI`: `403`; nothing changes | — |
| TC-FND-047 | The recorder owns a finding until a person assigns another or nobody | P1 | positive | state transition | AC5 · TP-018 | F1 (owner Nora) | 1. Milo assigns Mara<br>2. assigns `null`<br>3. with the old `rowVersion`<br>4. assigns Zed | owner Mara, `rowVersion` +1 · owner null · `409 finding-changed` · `400`, owner unchanged | — |
| TC-FND-048 | Notes are added in order, name a later run, and are never changed | P1 | positive | EP | AC5 · TP-019 | F1; R2 | 1. `Nora-A` notes `seen again` naming R2<br>2. Milo notes `confirmed`<br>3. A note naming a run of another release | GET: two notes oldest first, `runNumber` of R2, `byAssistant` true then false · 3: `404` · no operation edits or removes a note | — |
| TC-FND-049 | Another company sees and changes nothing | P1 | negative | invariant attack | AC18 · TP-027 · TP-045 · TP-051 | RUN1, F1 | Uma: all twelve operations with the real ids, and the file through `getFindingFile` and a logged bug's attachment path | `404` each; nothing changes | — |
| TC-FND-050 | A person with no grant on the project sees and changes nothing | P1 | negative | invariant attack | AC18 · TP-028 · TP-045 · TP-051 | RUN1, F1 | Zed: the same | `404` each; nothing changes | — |
| TC-FND-051 | Assistants are offered no way to decide | P1 | negative | EP | AC11 · AC15 · TP-070 · TP-079 | — | List the MCP tools and `tcms help` | `tcms_write_finding` has `create`, `update`, `note`, `upload-link` only; no log, close, reopen or assign tool arm or command. The tool descriptions say one finding per fault, read the list first, never a password, PIN or token; no AI job's tool list holds either tool | — |

#### Data, interactions, temporal and concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|---|---|---|---|---|---|---|---|---|---|
| TC-FND-052 | A recorded finding has a number and shows who recorded it, person or assistant | P1 | positive | CRUD consistency (create → read) | AC1 · TP-007 · TP-008 | RUN1 | 1. Milo's session records<br>2. `Nora-A` records on run 1<br>3. GET both, LIST, READ | Numbers 1, 2; owner and `createdBy` the caller (Nora for the token); `byAssistant` false, true; both in LIST and under FI-12 in READ; audit `release.finding_recorded` | — |
| TC-FND-053 | Two records at once get different numbers | P1 | positive | concurrent pair | AC1 · TP-007 | RUN1 | Two REC at the same instant | Both `201`, numbers 1 and 2 | — |
| TC-FND-054 | A repeated record with the same key is one finding | P1 | positive | delivery (duplicate) | AC1 · TP-009 | RUN1 | REC twice with `Idempotency-Key: k-46`; then REC without | `201`, then `200` with the same id; the next is number 2 | — |
| TC-FND-055 | A bad found-in, run or cited test is refused | P2 | negative | EP | AC1 · AC3 · TP-007 · TP-015 | RUN1 | REC with: `foundInKey:"FI-20"`; a run of another release; a `testId` with no result | `422 not-a-release-issue`; `404`; `422 not-a-run-result`; no finding | — |
| TC-FND-056 | The release page lists each issue's findings, a task's under its story | P1 | positive | def-use | AC1 · AC4 · TP-053 · TP-084 | RUN1, F1, F2; one found in FI-13 | READ and the release page | FI-12's `findings` holds 1, 2 and FI-13's: number, title, kind, status, `issueKey` null; `openFindingCount` 3; page header `3 findings to verify` and **Findings** link | — |
| TC-FND-057 | The list filters by status, kind, owner, area, stack and found-in issue | P1 | positive | EP + use-case | AC4 · TP-017 · TP-080 | RUN1, F1–F4; F3 closed; F4 logged; F1 assigned to Mara, F2 to nobody | LIST with each query of W-F | The numbers of W-F, `total` matching | W-F |
| TC-FND-058 | A finding's own drafts become its files by all three routes | P1 | positive | def-use | AC3 · TP-014 | RUN1 | REC with: `draftIds`; an `attachment:<draft>` reference in steps; a draft uploaded through the project upload link and sent in `draftIds` | Each file is listed on the finding and served `200`/`206`. Another person's draft: `409 not-your-draft`, nothing claimed | — |
| TC-FND-059 | A cited result's files show with the finding's own | P1 | positive | def-use | AC3 · TP-015 | RUN1, F1 | GET(1); download each | `attachments`: `refund-total.png`, then `api.log`, both `url` under `…/findings/{id}/attachments/` and served | — |
| TC-FND-060 | A finding's own file is removed by its uploader or a Manager only | P1 | negative | role × action | AC3 · TP-016 | F1 with `api.log` uploaded by Nora | 1. Milo removes it<br>2. Nora (or Mara) removes it<br>3. Remove T4's `refund-total.png` through the finding | `403` · `204`, gone · `404`, the file still served | — |
| TC-FND-061 | A run file cited by a logged finding cannot be removed | P1 | negative | decision table; def-use | AC3 · TP-061 | RUN1; one finding citing T4 open, then logged | 1. Remove `refund-total.png` on run 1 while the finding is open<br>2. (fresh) log it, then remove | 1: removed · 2: `422 finding-logged`, the bug still shows the image | — |
| TC-FND-062 | The issue a finding was logged to serves its files and cannot remove them | P1 | positive | def-use; invariant I-4 | AC16 · AC3 · TP-043 · TP-044 | F1 logged `NEW_BUG`; F4 `RETURNED`; one `EXISTING` on FI-21 | 1. Read each file through the bug's, FI-14's and FI-21's `GET …/content`<br>2. Delete one there<br>3. Delete FI-21's own file, then re-read the finding's | 1: listed in each issue's `attachments` with `commentId` null (plan D17) and served · 2: `422 finding-logged` · 3: the finding's files still served | — |
| TC-FND-063 | The run lists its findings and no other run's | P1 | positive | EP | AC17 · TP-054 | F1 on run 1; one on R2 | `GET …/runbook-runs/{run 1}`, then R2 | run 1: finding 1 only · R2: the other only | — |
| TC-FND-064 | Both issues' pages show the link, and a verdict made from a finding names it | P1 | positive | def-use | AC6 · AC7 · TP-055 · TP-056 · TP-084 | F1 logged `NEW_BUG`; F4 `RETURNED`; one ordinary verdict on FI-16 | Read the bug, FI-12, FI-14, FI-16 (API and page) | The bug's `loggedFrom` holds finding 1 (**Found by testing**, `2.4.0`, FI-12); FI-12's `findings` holds 1; FI-14's verdict reads `findingId`, `findingNumber` 4 with a link; FI-16's reads null | — |
| TC-FND-065 | The agent context of a failed issue carries the finding | P1 | positive | EP | AC16 · TP-060 | F4 `RETURNED`; FI-16 failed with no finding | Agent context of FI-14 and FI-16 | FI-14 `failedVerdict.finding`: title, steps, expected, actual, files · FI-16 `finding` null | — |
| TC-FND-066 | Two logs of one finding at once make one bug | P1 | negative | concurrent pair; invariant I-1 | AC12 · TP-040 | F1; both held behind the finding's row | Two `LOG NEW_BUG` with the same `rowVersion` | One `200`, one `422 finding-not-open`; exactly one new Bug; F1 LOGGED to it | — |
| TC-FND-067 | A log from a stale reading writes nothing | P1 | negative | concurrent pair | AC12 · TP-041 | F1 updated after Milo read it | LOG with the old `rowVersion` (`NEW_BUG`, then `EXISTING` FI-21, then F4 `RETURNED`) | `409 finding-changed` each; no issue, comment or verdict | — |
| TC-FND-068 | Two updates from one reading: the first stands | P1 | negative | concurrent pair | AC12 · TP-021 | F1 | Two updates with one `rowVersion`, actual `A` then `B` | `200`, `409 finding-changed`; actual `A` | — |
| TC-FND-069 | The schema refuses a finding in a state it cannot be in | P1 | negative | invariant attack | AC18 · TP-071 · TP-072 · TP-088 | fresh database migrated | SQL: `LOGGED` with no `issue_id`; `CLOSED` with no reason; `DUPLICATE` with no target; select types `is_defect` | Three CHECK refusals; `is_defect` true for `Bug` only, in existing and new projects; both tables forced RLS | — |
| TC-FND-070 | The screens show status, kind and Not complete as text with an icon, and every region state | P2 | positive | state transition (screen) | AC4 · AC2 · TP-080 · TP-081 · TP-082 | F1 open, F3 closed, F4 logged, one incomplete | Open the list; filter to nothing; empty release; fail the read; open each finding | List opens on **To verify**; filters are in the address; `Nothing found yet` when empty; nothing-matches and error-with-retry; each mark is text and icon; logged and closed reports are read-only with notes open | — |
| TC-FND-071 | The verify dialog offers what the finding allows and preselects only a real "still fails" | P1 | positive | decision table | AC6 · AC7 · AC8 · TP-083 · TP-085 | F1, F4, a returnable finding with `stillFails` false | Open the dialog on each; the settings page's procedure | F1: New bug, Already known · F4: also **FI-14 still fails**, preselected · `stillFails` false: offered, not preselected · **Not sure** sends no `stackId`; a refusal after another's log reloads the finding · the built-in procedure has no `Draft bugs` step | OQ1 |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|---|---|---|---|---|---|---|---|---|---|
| TC-FND-072 | Every text holds its limit and no more | P2 | negative | 2-value BVA | AC2 · TP-074 | RUN1 | Send each of W-B at the limit and one over | At: accepted and returned whole · over: `400`, nothing saved | W-B |
| TC-FND-073 | A title is required; kind and severity take their values only; severity defaults to Medium | P2 | negative | EP | AC1 · TP-074 | RUN1 | title absent, `"  "`; kind `"TASK"`; severity `"URGENT"`; no severity | `400` four times; the last reads `MEDIUM`; an update without `severity` keeps it, an update without `steps` clears them | — |
| TC-FND-074 | A finding holds 20 files of 100 MB | P2 | negative | 2-value BVA | AC3 · TP-074 · TP-087 | F1 | 19 → 20 files of its own, then one more; a file of 104 857 600 and 104 857 601 bytes | 20th accepted, 21st `400`; size at the limit accepted, over `413` | — |
| TC-FND-075 | Closing needs its note or its target and nothing else | P2 | negative | EP | AC10 · TP-046 · TP-047 · TP-048 | F1, F3 | CLOSE: `NOT_A_BUG` no note; `CANNOT_REPRODUCE` blank note; `DUPLICATE` no target; `NOT_A_BUG` with `duplicateOfId`; `CANNOT_REPRODUCE` with a note | `400` ×4; the last closes, finding, files and notes still read, audit `release.finding_closed` | — |
| TC-FND-076 | A log takes `checked` only for a return and `issueKey` only for an existing issue | P2 | negative | EP | AC7 · AC8 · TP-083 | F1, F4 | LOG: `RETURNED` without `checked`; `NEW_BUG` with `checked`; `EXISTING` without `issueKey`; `NEW_BUG` with `issueKey` | `400` each; nothing changes | — |

### Package arms (part of TC-FND-011 for the CLI)

| Case | Surface | Call | Expected |
|---|---|---|---|
| TC-FND-011 (a), TP-066 | MCP `tcms_read_findings` | `view` `list` · `finding` · `similar` | the list, the finding, at most 5 issues and 5 findings |
| TC-FND-011 (b), TP-067 | MCP `tcms_write_finding` | `create` · `update` · `note` | `POST …/findings` · `PUT …/findings/{id}` · `POST …/notes`, bodies as F1's report |
| TC-FND-011 (c), TP-068 | MCP `--http` | `upload-link` | a project upload link and its `curl` line; no file path is read |
| TC-FND-011 (d), TP-069 | MCP stdio, CLI | a file path | the file is uploaded and its draft id sent in `draftIds` |

### Worked numbers

**W-C1 — "Complete", row 1** (bug with expected, decided by, noFileReason `Seen on screen.`)

| Input | `missing` |
|---|---|
| title and kind only, environment and build copied from the run, no expected, decided by or reason | `["STEPS","ACTUAL","ACCOUNT","EVIDENCE","EXPECTED","DECIDED_BY"]` |
| steps `"   "` | `["STEPS"]` |
| actual `""` | `["ACTUAL"]` |
| account `"\n\t"` | `["ACCOUNT"]` |
| update leaving out `environment` | `["ENVIRONMENT"]` |
| update leaving out `build` | `["BUILD"]` |
| update leaving out steps, actual, environment, build, account | `["STEPS","ACTUAL","ENVIRONMENT","BUILD","ACCOUNT"]` |
| all present | `[]` |

**W-C2 — row 2**, a bug complete but for evidence:

| Own file | Cited result's file | noFileReason | `missing` |
|---|---|---|---|
| no | no | absent | `["EVIDENCE"]` |
| no | no | `"  "` | `["EVIDENCE"]` |
| yes | no | absent | `[]` |
| no | yes | absent | `[]` |
| no | no | `Seen on screen.` | `[]` |

**W-C3 — row 3**

| Kind | expected | decidedBy | `missing` |
|---|---|---|---|
| BUG | absent | present | `["EXPECTED"]` |
| BUG | present | absent | `["DECIDED_BY"]` |
| BUG | absent | absent | `["EXPECTED","DECIDED_BY"]` |
| QUESTION | absent | absent | `[]` |

**W-L — "Logging"**, one literal per row of plan §2:

| Row | State | Outcome asked | Answer |
|---|---|---|---|
| 1 | F1 already LOGGED; F3 CLOSED | `NEW_BUG` | `422 finding-not-open` |
| 2 | F2 OPEN, QUESTION, complete | `NEW_BUG` | `422 finding-question` |
| 3 | F1 without account and decidedBy | `NEW_BUG` | `422 finding-incomplete` |
| 4 | F4 complete, `2.4.0` closed | `RETURNED` | `422 release-frozen` |
| 5 | complete bug found in FI-12 (Story), FI-13, FI-15, or nothing | `RETURNED` | `422 not-returnable` |
| 6 | F1; issue FI-10 (epic) or FI-22 (Done) | `EXISTING` | `422 issue-not-open` |
| — | F4 complete, FI-14, `2.4.0` cut | `RETURNED` | `200` |

**W-LP — precedence**: CLOSED question → `finding-not-open` · incomplete question → `finding-question` ·
incomplete bug, `RETURNED`, closed release → `finding-incomplete` · complete bug on FI-12, `RETURNED`, closed
release → `release-frozen` · `EXISTING` FI-22 on a closed release → `issue-not-open`.

**W-NB — the new bug's fields** (API: what is sent; dialog: what is shown first)

| Finding | Sent | Bug |
|---|---|---|
| F1 (HIGH, FI-12) | `stackId` Backend, `areaId` Payments | title of F1, HIGH, Backend, Payments, epic FI-10 |
| F1 | `title:"Second approver missing"`, `priority:"CRITICAL"` | `Second approver missing`, CRITICAL, no stack, no area, epic FI-10 |
| one found in FI-13 (task of FI-12) | nothing | severity, no stack, no area, epic FI-10 |
| one found in FI-16 (no epic) | nothing | no parent |
| F3 (no found-in) | nothing | priority LOW, no stack, no area, no parent |

Dialog defaults: F1 (no fix side) → stack **Backend** (FI-12's), area **Payments** · a finding with fix side
Frontend → **Frontend** · F3 → stack **Not sure**, area **Payments** (the run's).

**W-T1 — F1's bug description**, in full. The ids are stand-ins: a test substitutes the ids the finding reads and
its own issue keys, nothing else.

```markdown
## Steps to reproduce
1. Sign in as tester.anna and open payment PAY-881.
2. Refund 512.00 EUR.
3. Press Confirm.

## Expected result
A refund above 500.00 EUR asks for a second approver before it is sent.

Source: FI-12 acceptance criterion 1

## Actual result
The refund is sent at once; no second approver is asked.

## Environment
stage · build 2.4.0+318 · account: tester.anna, payment PAY-881

## Evidence
![refund-total.png](attachment:0198f000-0000-7000-8000-000000000001)
[api.log](attachment:0198f000-0000-7000-8000-000000000002)

Found while testing FI-12 in Backend 2.4.0 (finding 1).
```

F1's report: title `Refund above the limit asks no second approver`, severity HIGH, steps, expected, decidedBy,
actual and account as in the block; environment `stage` and build `2.4.0+318` from run 1.

**W-T2 — F3's bug description**, in full:

```markdown
## Steps to reproduce
1. Sign in as tester.anna.
2. Open the refunds page and scroll to the foot.

## Expected result
The footer shows the year 2026.

Source: Brand rules, section Footer

## Actual result
The footer shows the year 2025.

## Environment
stage · build 2.4.0+318 · account: tester.anna

## Evidence
No file: Seen on screen; the run keeps no screenshot.

Found while testing Backend 2.4.0 (finding 3).
```

F3's report: title `The footer shows last year`, severity LOW, the texts as in the block, noFileReason `Seen on
screen; the run keeps no screenshot.`

**W-EX — the `EXISTING` comment**: first line `Seen again by testing in Backend 2.4.0 (finding 1).`, then the W-T1
text, unchanged (Q-4: the line break between them is not asserted).

**W-R1 — ruled a bug** (comment on FI-12), these lines in order: `Finding 2 of Backend 2.4.0 ruled a bug.` ·
`A refund of 0.00 EUR is refused.` · `Source: Ruling by Milo, 2026-12-23`.

**W-R2 — ruled not a bug**, in order: `Finding 2 of Backend 2.4.0 ruled not a bug.` · `A zero refund voids the
authorisation; that is intended.`

**W-S — similar for F1** (found in FI-12, `sameAsKey` FI-20). Before F1, one finding found in FI-12 was logged as
bug B1 (`Refund above the limit is sent twice`, open); F2 is open on FI-12.

| Expected `issues`, in order | `reason` | Why |
|---|---|---|
| B1 | `SAME_SOURCE` | logged from a finding with the same found-in issue; also matches the title, listed once |
| FI-20 | `REPORTER` | `sameAsKey`; shares no title word |
| FI-21 | `TITLE` | shares `second`, `approver` |

Absent: FI-22 (Done), FI-10 (epic, shares `refund`), FI-23 (no shared word). `findings`: F2 only (not F1).
Cap: add seven open issues titled `Second approver case 1`…`7` → `issues` holds 5, B1 and FI-20 first (order among
`TITLE` not asserted, Q-7). Harmless operators: a finding titled `a & | ! ( ) :* 'refund` answers `200`. A title
of words under three letters (`Is it on`) gives no `TITLE` row. Six other open findings on FI-12 → `findings` holds 5.

**W-F — list queries** (F1 open owner Mara, F2 open unowned, F3 closed, F4 logged; F4 found in FI-14)

| Query | Numbers |
|---|---|
| `releaseId` | 1, 2, 3, 4 |
| no query | 4, 3, 2, 1 |
| `status=OPEN` · `LOGGED` · `CLOSED` | 2, 1 · 4 · 3 (newest first) |
| `kind=QUESTION` | 2 |
| `ownerId=Mara` · `unowned=true` | 1 · 2 |
| `issueKey=FI-12` | 2, 1 |
| `areaId=Payments` · `noArea=true` | 4, 3, 2, 1 · none |
| `stackId=Backend` after F1's fix side is set to Backend | 1 |
| `page=1&size=2` | 2 rows, `total` 4 |

**W-P — the prompt**, inside **## Report**, case-insensitive: `seen again` · `question` · `verify, log, rule or close`
· `closed` (the area's closed findings are read first). Absent from the whole prompt: `Draft bugs`. The wording
itself is not specified (Q-1).

**W-B — limits**: title 200 · steps 10 000 · actual 10 000 · expected 4 000 · decidedBy 2 000 · environment 60 ·
build 100 · account 500 · noFileReason 500 · note body 10 000 (empty note `400`) · close note 2 000.

### Cleanup (always runs — restore starting state)

- Nothing to clean: every case runs in a project of its own on a disposable stack; drop it with
  `docker compose down -v`.

## Coverage Summary

Built from the Source column; `001` is `TC-FND-001`.

### Journeys

| Journey | Cases |
|---|---|
| J1 | 001, 002, 003, 009 |
| J2 | 004 |
| J3 | 005, 006 |
| J4 | 007 |
| Basis J-5…J-9 | 008, 009, 010, 011, 012 |

### AC → TC

| AC | Cases | Covered |
|---|---|---|
| AC1 | 008, 052, 053, 054, 055, 056, 073 | ✅ |
| AC2 | 001, 002, 007, 013, 014, 015, 016, 019, 070, 072 | ✅ |
| AC3 | 010, 011, 041, 055, 058, 059, 060, 061, 062, 074 | ✅ |
| AC4 | 008, 056, 057, 070 | ✅ |
| AC5 | 042, 047, 048 | ✅ |
| AC6 | 001, 002, 008, 024, 025, 026, 027, 028, 064, 071 | ✅ |
| AC7 | 004, 020, 021, 023, 029, 030, 064, 071, 076 | ✅ |
| AC8 | 001, 009, 022, 031, 032, 071, 076 | ✅ |
| AC9 | 005, 006, 008, 018, 023, 033, 034 | ✅ |
| AC10 | 006, 017, 034, 035, 038, 039, 075 | ✅ |
| AC11 | 043, 044, 045, 046, 051 | ✅ |
| AC12 | 003, 017, 030, 066, 067, 068 | ✅ |
| AC13 | 012, 020, 040, 041, 042 | ✅ |
| AC14 | 036, 037 | ✅ |
| AC15 | 011, 051 | ✅ |
| AC16 | 010, 062, 065 | ✅ |
| AC17 | 007, 063 | ✅ |
| AC18 | 049, 050, 069 | ✅ |

### TP → TC

| TP | Cases |
|---|---|
| TP-001 | 001, 002, 003 |
| TP-002 | 004 |
| TP-003 | 005, 006 |
| TP-004 | 007 |
| TP-005 | 007 |
| TP-006 | 007 |
| TP-007 | 008, 052, 053, 055 |
| TP-008 | 052 |
| TP-009 | 054 |
| TP-010 | 013 |
| TP-011 | 014 |
| TP-012 | 015 |
| TP-013 | 016 |
| TP-014 | 058 |
| TP-015 | 055, 059 |
| TP-016 | 060 |
| TP-017 | 057 |
| TP-018 | 047 |
| TP-019 | 048 |
| TP-020 | 005, 033 |
| TP-021 | 068 |
| TP-022 | 040 |
| TP-023 | 041 |
| TP-024 | 043 |
| TP-025 | 044 |
| TP-026 | 046 |
| TP-027 | 049 |
| TP-028 | 050 |
| TP-029 | 017 |
| TP-030 | 018 |
| TP-031 | 002, 019 |
| TP-032 | 020 |
| TP-033 | 021 |
| TP-034 | 022 |
| TP-035 | 008, 024, 025 |
| TP-036 | 029, 030 |
| TP-037 | 009, 031 |
| TP-038 | 026, 027 |
| TP-039 | 032 |
| TP-040 | 066 |
| TP-041 | 003, 067 |
| TP-042 | 012, 042 |
| TP-043 | 010, 062 |
| TP-044 | 062 |
| TP-045 | 045, 049, 050 |
| TP-046 | 006, 034, 075 |
| TP-047 | 075 |
| TP-048 | 035, 075 |
| TP-049 | 038 |
| TP-050 | 039 |
| TP-051 | 045, 049, 050 |
| TP-052 | 042 |
| TP-053 | 008, 056 |
| TP-054 | 063 |
| TP-055 | 064 |
| TP-056 | 064 |
| TP-057 | 012 |
| TP-058 | 036 |
| TP-059 | 037 |
| TP-060 | 010, 065 |
| TP-061 | 061 |
| TP-062 | 011 |
| TP-063 | 011 |
| TP-064 | 011 |
| TP-065 | 011 |
| TP-066 | 011 |
| TP-067 | 011 |
| TP-068 | 011 |
| TP-069 | 011 |
| TP-070 | 051 |
| TP-071 | 069 |
| TP-072 | 024, 069 |
| TP-073 | 013, 014, 015 |
| TP-074 | 072, 073, 074 |
| TP-075 | 017, 018, 019, 020, 021, 022, 023 |
| TP-076 | 026, 027, 028 |
| TP-077 | 032 |
| TP-078 | 036 |
| TP-079 | 051 |
| TP-080 | 057, 070 |
| TP-081 | 070 |
| TP-082 | 070 |
| TP-083 | 071, 076 |
| TP-084 | 056, 064 |
| TP-085 | 071 |
| TP-086 | no case: G1's whole-set run |
| TP-087 | 074 |
| TP-088 | 069 |
| TP-089 | no case: automation only, `ExportTablesTests` |
| TP-090 | no case: automation only, `AttachmentOwnerTests` |
| TP-091 | no case: automation only, `toolScopes.test.ts` |

### Connection → TC

| §8 | Cases |
|---|---|
| X-1 new bug chain | 001, 024, 026, 066, 067 |
| X-2 returned chain | 004, 029, 030 |
| X-3 already known chain | 009, 031 |
| X-4 ruling comment | 005, 006, 033, 034 |
| X-5 release closed | 012, 020, 040, 041, 042 |
| X-6 found-in issue moves under a finding | 030, 020, 021 |
| X-7 logged bug deleted or done | 039 |
| X-8 run finished | 029, 061 |
| X-9 finding files, their other readers | 059, 060, 061, 062, 010 |
| X-10 `finding_id` on a verdict | 064, 065 |
| X-11 `is_defect` | 021, 069 |
| I-1 never two bugs | 066 |
| I-2 only a person decides | 043–046, 051 |
| I-3 isolation | 049, 050, 069 |
| I-4 evidence kept | 061, 062 |
| I-5 two returns to one issue | ⚠️ none: Q-8, deferred by test plan §3 |

### Assumptions and questions for the author

`#assumption` in the cases: TC-FND-007 (Q-2, which field takes what), 036 and 037 (Q-1, the substrings), 009 and 031
(Q-4, separators), 071 (OQ1, the reload after another's log). Not asserted: Q-7, Q-8, test plan OQ3, OQ7, OQ11. Basis
Q-3, Q-5 and Q-6 are findings for the spec and plan owners.

### Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | The prompt's wording is not specified, and Q3 and B4 must agree on it | major | substrings only (W-P), taken from the spec and the contract; Q-1 |
| 2 | TP-038 asks for empty sections through the API, which refuses such a report | minor | TC-FND-028 at unit level; Q-5 |
| 3 | `missing` order: the contract enum and plan §2 differ | minor | plan §2 asserted; Q-3 |
| 4 | Two findings returned to one issue at once: not locked (I-5) | major | open question Q-8, deferred by the test plan |
| 5 | A title match on short common words such as "the" shows unrelated issues | minor | designed as written; Q-6 |
| 6 | Depth gate: every goal has a journey; §8 entries have cross-feature cases; every "Complete", "Logging" and outcome row has a literal; no P1 case asserts only a message; the one `?` is an open question | — | clean |
