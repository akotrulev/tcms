## Test Cases: Test and close a cut release

**Source**: `docs/specs/2026-12-20-test-and-close-a-release-design.md` AC1–AC23, J1–J4 — basis `docs/test-cases/043-test-and-close-a-release-basis.md`
**Test plan**: `docs/test-plans/043-test-and-close-a-release.md` v1; the behaviour rows `TP-001`–`TP-080` are cited, `TP-081`–`TP-085` are G1's measurements and have no case
**Coverage**: full
**Techniques applied**: use-case (J1–J4 and two more goals: main, alternate, exception), decision tables (test state,
area state, status effect, close blockers, unmet, `replaces`), calculation (counts, filters, key lists, carry-over),
state transition (release steps, undo, 1-switch across two cuts), role × action, EP, BVA on the note and file
limits, foreign state, concurrent pairs
**Balance**: journeys 11 · rules and calculations 21 · states and permissions 10 · data, interaction, concurrency 15 · field 3 (60 cases; field 5 %); P1 53, P2 6, P3 1; positive 35, negative 25
**Generated**: 2026-12-22 (written before the behaviour; nothing was run)

### Setup (shared preconditions — run once before the suite)

- **Environment**: a local stack from the commit under test (plan 043 complete): `docker compose up --build`, API
  `$API=http://localhost:8080/api/v1`, web `http://localhost:5173` (`npm run dev`), `curl`, `jq`, `psql`, `tcms` and the
  MCP server built from `packages/`, an MCP client.
- **People**: **Mara** (Manager), **Milo** (Member, developer), **Nora** (Member, tester), **Cora** (Company Admin),
  **Zed** (in the company, no grant on the project); **Uma**, Manager of a second company **Umbra**.
- **Credentials**: `Milo-A` and `Mara-A` (assistant tokens), `CI` (a CI credential of the case's project). "Session" is
  a signed-in browser or its cookie.
- **SHIP** — a project **of the case's own** (a close is final), key `STK` (`#assumption`: a fresh key or stack per
  case; keys are written `STK-n`). Stacks **Backend** (open `2.4.0`) and **Frontend** (open `3.1.0`); no area limit.
  Audiences **Customer**, **Staff**; areas **Payments**, **Accounts**.

| Key | Type, stack | Area · audience | Assignee | Title |
|---|---|---|---|---|
| STK-1 | task, Backend | Payments · Customer | Milo | API: refunds |
| STK-2 | task, Backend | Payments · Customer | Milo | API: receipts |
| STK-3 | task, Backend | Payments · Staff | Nora | Staff refund list |
| STK-4 | task, Backend | Accounts · Customer | Milo | API: password reset |
| STK-5 | story, Backend | Accounts · Customer | — | Order history |
| STK-6, STK-7 | tasks of STK-5 | — | — | History query · History export |
| STK-8 | task, Backend | — · — | — | Nightly cleanup |
| STK-9 | task, Backend | Accounts · Staff | Milo | Lock after five tries |
| STK-10 | task, Backend | Accounts · Staff | Milo | Session timeout |
| STK-11 | task, Frontend | Payments · Customer | — | Web: refund button |
| STK-12 | task, Frontend | — · — | — | Web: history list |
| STK-13 | epic | — | — | Orders |
| STK-14 | task, Backend, To do, in no release | — | — | API: currency |
| STK-15 | task, Backend, To do, in no release | — | — | API: export |

  STK-1…STK-12 are moved to **Done** before any cut, so STK-1…10 are in Backend `2.4.0` and STK-11, 12 in Frontend
  `3.1.0`.
- **R-CUT** — Mara cuts Backend `2.4.0`. Its issues for testing are the **8**: STK-1, 2, 3, 4, 5 (tasks 6, 7), 8, 9, 10.
  Areas: Payments (1, 2, 3), Accounts (4, 5, 9, 10), No area (8). The next open release is Backend `2.5.0`, empty.
  **R-CUT-FE** — the same for Frontend `3.1.0` (STK-11, 12; next open `3.2.0`).
- **R-OWN** — Payments owner Nora, Accounts owner Milo, No area nobody.
- **V-PLAIN** (after R-CUT) — Passed: STK-1, 3, 4, 5, 8. Failed, Screen checked, note `Receipt total is wrong`: STK-2
  (it moves to Working). STK-9, 10: nothing.
- **V-STATES** (after R-CUT, in this order, by Nora unless said) — STK-1 Passed, Screen checked · STK-2 Failed, Screen
  checked, `Receipt total is wrong` · STK-3 Passed, API only · STK-4 Failed, API only, `Reset link is dead`, **then Milo
  moves it to Done** · STK-5 Not tested, `No test account` · STK-8 Passed, Screen checked (Milo) · STK-9, 10: nothing.
- **Recipes** (web or API, a session unless a case names a credential). **REC(k, result)** =
  `PUT /releases/{r}/issues/STK-k/verdict` with `replaces` = the id of the `verdict` the contents show (absent when
  none); Passed and Failed send `checked: SCREEN` unless said; Failed and Not tested send a note.
  **CLR(k)** = `DELETE …/verdict?replaces=` · **HISTV(k)** = `GET …/issues/STK-k/verdicts` · **READ(r)** =
  `GET /releases/{r}/contents` · **UNPASSED(r)** = the keys of READ(r) whose `testState` is not `PASSED`, taken just
  before the step · **PROD(r)** = `PUT /releases/{r}/production` with `unpassedKeys` = UNPASSED(r) · **UNPROD(r)** =
  `DELETE`, same path · **SMOKE(r, result)** = `POST /releases/{r}/smoke-tests` · **CLOSE(r)** =
  `POST /releases/{r}/close` with `unpassedKeys` = UNPASSED(r) · **NEED(a→b)** = `PUT /issues/STK-a/needs/STK-b` ·
  **MUST(k)** = `PATCH /issues/STK-k {mustTest:true}` · **ISSUE(k)** = `GET /issues/STK-k` · **CARDS** = the board's
  cards · **HIST(k)** = the issue's history · **AUDIT** = the project's audit events, read as Cora.
- **"Nothing changes"** after a refusal means: READ(r) is as before, every named release keeps its status, mark and
  smoke test, no issue moved release or status, and HIST and AUDIT gained no row.
- **Environment needs** (SQL as the Postgres superuser; never count as `tcms_owner`): **E-MERGE** write
  `issue.merge_waiting = NEEDS_SECOND_PERSON` (or deliver a real merged pull request to a review-to-close project) ·
  **E-NOMOVE** a project workflow with no move from Done to Working · **E-REVIEW** the project's review on, authors may
  not approve their own work · **E-IMPORT** a release `CLOSED` with `closed_at` and no production mark or checks ·
  **E-HOLD** `BEGIN; SELECT id FROM release WHERE id='<r>' FOR UPDATE;`, send the requests (they wait), then `COMMIT`.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta from Setup) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|----------------------------------|-------|-----------------|-----------|
| TC-CLOSE-001 | A tester records results on her area and the release shows where it stands | P1 | positive | use-case (J1 main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC1` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC10` · TP-001 · TP-011 | R-CUT; Payments owner Nora; Nora | 1. Release page, presses **Mine** → STK-1, 2, 3; header To test 8<br>2. STK-1 **Record** → Passed, **Screen checked**, **Save** → row "Passed · Screen checked", Nora, time; Payments chip **In test**<br>3. STK-2 **Record** → Failed, Screen checked, types `Receipt total is wrong`, pastes a screenshot, **Save**<br>4. STK-3 **Record** → Passed, **API only**, **Save**<br>5. Opens STK-3 again, presses **Clear**<br>6. Records STK-3 Passed, API only, again | After 4: header Passed 2, Failed 1, To test 5; Payments **Tested**; areas tested 1 of 3; STK-2 is in **Working**, still listed in `2.4.0`, its screenshot shown in the note where it was pasted. After 5: STK-3 reads To test, Payments **In test**, the drawer's history still lists her Passed. After 6: Passed 2, Payments **Tested** | W-3 |
| TC-CLOSE-002 | Two testers on one issue: the second is shown the first's verdict and keeps her typing | P1 | negative | use-case (J1 exception) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-001 · TP-015 | R-CUT; Nora has STK-1's drawer open; Milo | 1. Milo records STK-1 Failed, `Refund is doubled`<br>2. Nora picks Passed, Screen checked, types `Works for me`, **Save** → refused<br>3. Reads the drawer<br>4. **Save** again | 2: nothing is recorded. 3: the drawer says somebody else recorded, shows Milo's Failed with his note, and Nora's `Works for me` is still in the editor. 4: STK-1 reads Passed by Nora; HISTV lists her Passed above Milo's Failed | — |
| TC-CLOSE-003 | A developer sees what failed and why, fixes it, and the tester passes it | P1 | positive | use-case (J2 main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC5` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC6` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC7` · TP-002 · TP-003 | R-CUT; Nora failed STK-1 (Done before), `Refund is doubled`, one screenshot | 1. Milo opens the board → STK-1's card is in Working and says **Failed in Backend 2.4.0**, icon and words<br>2. Opens STK-1 → **Testing** section: Backend 2.4.0, Failed, Screen checked, Nora, the note and the screenshot<br>3. Moves STK-1 to Done (his fix merged)<br>4. Nora opens the release page<br>5. **Record** → Passed, Screen checked, **Save** | 3: the card loses the failed mark and STK-1 is still in Backend `2.4.0`. 4: the row reads "Fix merged, ready to re-test"; header Ready to re-test 1, Failed 0. 5: the row reads Passed; Testing on STK-1 lists Passed above Failed, both under `2.4.0` | — |
| TC-CLOSE-004 | A fix held for a second person, or a failure the workflow cannot send back, is told apart | P1 | positive | use-case (J2 alternates) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC5` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC6` · TP-002 · TP-026 · TP-030 | R-CUT per row. (a) Nora failed STK-1; E-MERGE on STK-1 (b) E-NOMOVE; STK-1 Done | (a) Open the release page, then STK-1's card (b) Nora records STK-1 Failed, then opens the page and the board | (a) row: Failed, "Fix merged, waiting for a second person"; the card keeps **Failed in Backend 2.4.0** (b) `200`, the verdict is recorded; STK-1 stays **Done**; row: Failed, "still marked done"; the card has no failed mark | 2 rows |
| TC-CLOSE-005 | A Member ships a release: production, smoke test, close, and what failed goes to the next one | P1 | positive | use-case (J3 main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC13` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC14` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · TP-004 · TP-042 | R-CUT; V-PLAIN; R-OWN; Milo | 1. Release page → **Mark in production** → the dialog lists Failed: STK-2; To test: STK-9, STK-10 → confirms<br>2. **Record smoke test** → Passed, **Save**<br>3. **Close release** → the dialog: nothing under **Stops closing**; STK-2 "moves to Backend 2.5.0"; STK-9, STK-10 "stays, unverified" → confirms<br>4. Reads the page<br>5. Opens the board and Backend `2.5.0` | 1: header **In production** since now by Milo; the primary action is **Record smoke test**. 2: smoke Passed by Milo; primary action **Close release**. 4: **Closed** by Milo at that time; STK-2 under **Carried to the next release** with its Failed verdict; STK-1, 3, 4, 5, 8, 9, 10 stay listed; no Record, Start testing, Must test or step control. 5: STK-2 is in Working, **targeting** `2.5.0`; its card still says **Failed in Backend 2.4.0** | W-7 |
| TC-CLOSE-006 | Closing is refused in the dialog, says why, and reloads a list that moved | P1 | negative | use-case (J3 exception) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · TP-004 · TP-049 | R-CUT; V-PLAIN; MUST(2); PROD; Milo | 1. **Close release** before any smoke test<br>2. Closes the dialog, records smoke Passed, opens **Close release**<br>3. Mara unmarks **Must test** on STK-2; Milo reopens the dialog<br>4. With it open, Nora records STK-9 Passed<br>5. Milo confirms<br>6. Confirms again | 1: **Stops closing**: the smoke test has not passed, STK-2 must-test not passed; confirm disabled. 2: only STK-2; disabled. 3: nothing stops it. 5: refused `release-changed`; the dialog stays open and reloads; STK-9 is gone from its list; nothing is closed. 6: Closed | — |
| TC-CLOSE-007 | Undoing production discards the smoke test, and the release needs a new one | P1 | positive | use-case (J3 alternate), state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC13` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC14` · TP-004 · TP-044 | R-CUT; V-PLAIN; Milo | 1. **Mark in production**, record smoke Passed<br>2. **Undo production**<br>3. **Mark in production** again<br>4. **Close release**<br>5. Records smoke Passed, closes | 2: header **Cut**, no production time, no smoke test; primary action **Mark in production**. 3: no current smoke test; primary **Record smoke test**. 4: **Stops closing**: smoke test not passed. 5: Closed. HISTORY of smoke tests holds both | — |
| TC-CLOSE-008 | A Manager closes the web and the API it needs in one confirmation | P1 | positive | use-case (J4 main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-005 · TP-060 | R-CUT, R-CUT-FE; NEED(11→2); STK-2, 11, 12 Passed; PROD Backend first, then Frontend (so the mark asks nothing); both smoke Passed; Mara | 1. Frontend `3.1.0` → **Close release** → **Needs**: STK-11 needs STK-2, in Backend 2.4.0<br>2. Presses **Close Backend 2.4.0 too** → Backend's list joins: To test STK-1, 3, 4, 5, 8, 9, 10, each "stays, unverified"<br>3. Confirms | Both releases read **Closed** by Mara; no need had to be ticked; AUDIT holds a close for each; open releases are Backend `2.5.0` and Frontend `3.2.0` | — |
| TC-CLOSE-009 | A Manager goes on without the needed release, and a need added meanwhile must be agreed to again | P1 | negative | use-case (J4 alternate + exception) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-005 · TP-059 | R-CUT, R-CUT-FE; NEED(11→2); Frontend PROD (the mark acknowledging 11→2) and smoke Passed; Backend not in production; Mara on Frontend's close dialog | 1. Reads **Needs**<br>2. Ticks **Go on without them**<br>3. Milo does NEED(12→15)<br>4. Confirms<br>5. Ticks again, confirms | 1: STK-11 needs STK-2; no "Close Backend 2.4.0 too" (it is not in production); confirm disabled. 4: refused `release-needs-unmet`; the dialog reloads with both pairs and the tick cleared; Frontend is still in production. 5: Frontend Closed; Backend `2.4.0` still Cut | — |
| TC-CLOSE-010 | A Member sees where the release stands, by person and area, and takes the key lists | P1 | positive | use-case (main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC8` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC9` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC11` · TP-006 · TP-007 · TP-008 · TP-009 | R-CUT; V-STATES; R-OWN; Milo | 1. Release page: header and **By person**<br>2. Presses Nora's row under By person<br>3. Sets result **Failed**<br>4. Copies the address into a new tab<br>5. **Copy passed**, pastes; **Copy failed**, pastes | 1: Passed 3, Failed 1, Ready to re-test 1, Not tested 1, To test 2; areas tested 2 of 3; By person lists Nora (Payments, Tested), Milo (Accounts, In test) and nobody (No area, Tested). 2: STK-1, 2, 3. 3: STK-2. 4: the same one row, filters set. 5: `STK-1, STK-3, STK-8` and `STK-2, STK-4`, though only STK-2 is shown | W-3, W-6 |
| TC-CLOSE-011 | A Member's assistant reads the release, marks must-test and starts an area, and records nothing | P1 | positive | use-case (main) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC21` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC4` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC10` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC12` · TP-062 · TP-063 · TP-064 · TP-065 · TP-066 · TP-067 · TP-068 · TP-070 | R-CUT; V-STATES; STK-10 Passed; `Milo-A`; Accounts owner nobody, name `Sign-in` | 1. `tcms release show` for `2.4.0`<br>2. `--passed-keys`, `--failed-keys`<br>3. `tcms issue edit STK-9 --must-test`, then `tcms issue show`<br>4. `tcms release area … Accounts --start`<br>5. MCP `tcms_read_release`; `tcms_write_issue` `mustTest` on STK-1; `tcms_write_release` `set-area` `started` on No area<br>6. Lists the MCP tools and `tcms release --help` | 1: each of the 8 issues with its state and result. 2: `STK-1,STK-3,STK-8,STK-10` and `STK-2,STK-4` in number order (separator spacing: Q-6). 3: STK-9 is must-test. 4: Accounts is started, its name stays `Sign-in`, and Milo, who had nobody to replace, is its owner. 5: states, verdicts and both lists; STK-1 must-test; No area started, owner Milo. 6: nothing records a verdict, marks production, records a smoke test or closes | W-6 |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CLOSE-012 | An issue's test state follows its latest check and its status, in every row | P1 | positive | decision table (all rows) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC1` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC6` · TP-031 · TP-071 | R-CUT per row; the rows of W-1 | Bring the issue to the row's state, then READ | `testState`, the row's words on the page, and `status` are as W-1 says for each of the 8 rows; the latest `verdict` is in the contents without its files and with `fileCount` | W-1 |
| TC-CLOSE-013 | Failing a done issue sends it back to Working; failing one not done moves nothing | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC5` · TP-025 · TP-026 | R-CUT per row. (a) STK-1 Done (b) STK-1 moved to Working (c) STK-1 moved to In review | REC(1, FAIL); READ, ISSUE(1) | (a) status Working (b) Working (c) In review. All: `testState` `FAILED`, STK-1 still in Backend `2.4.0`. Only (a) has a status change in HIST | 3 rows |
| TC-CLOSE-014 | Passing moves an unfinished issue to Done, unless review-to-close refuses it | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC6` · TP-027 | R-CUT per row. (a) STK-1 in Working, Nora (b) E-REVIEW, STK-3 (Nora's) moved to Working by Milo, Nora (c) the same, Milo records | REC(k, PASS); READ, ISSUE | (a) Done, in `2.4.0`, Passed (b) `200`: Passed recorded, status **stays Working** (why it is not shown anywhere: Q-7) (c) Done, Passed | 3 rows |
| TC-CLOSE-015 | Clearing, or changing to not tested, takes back only the move the failure made | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC6` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-028 | R-CUT per row; STK-1 Done. (a) FAIL, CLR (b) FAIL, NOT_TESTED (c) FAIL, FAIL again, CLR (d) FAIL, Milo moves it to In review, CLR (e) STK-1 in Working first: FAIL, CLR (f) FAIL, Milo moves it to Done, CLR (g) PASS on STK-1 in Working, then CLR | Run the row; ISSUE(1), READ, HISTV(1) | (a) Done, To test (b) Done, Not tested (c) **Done**, To test; HISTV lists CLEARED, FAIL, FAIL (d) stays In review, To test (e) stays Working, To test (f) Done, To test (g) stays Done, To test | 7 rows |
| TC-CLOSE-016 | An area or part reads To do, In test or Tested from its issues and whether it was started | P1 | positive | decision table (all rows) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC10` · TP-037 · TP-072 | R-CUT per row; the rows of W-2 | Bring the area to the row, READ, open the page | `releaseAreas[].testState` and the chip are as W-2 says for each row | W-2 |
| TC-CLOSE-017 | The counts add up by state, audience, area and person | P1 | positive | calculation | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC8` · TP-036 · TP-006 · TP-077 | (a) R-CUT, V-STATES, R-OWN, MUST(2), MUST(7) (b) R-CUT, V-PLAIN, R-OWN | READ; open the page | (a) `testing`: passed 3, failed 1, retest 1, notTested 1, toTest 2, `mustTestBlocking` `[STK-2, STK-5]`; page totals, per audience and per area as W-3; areas tested 2 of 3. (b) By person as W-4 | W-3, W-4 |
| TC-CLOSE-018 | Filters by owner, area state, result and must-test combine and live in the address | P1 | positive | pairwise, forced rows | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC9` · TP-007 | R-CUT; V-STATES; R-OWN; MUST(2), MUST(7); Nora | Apply each row of W-5; reload the page on the last row; open its address in a new tab | Exactly W-5's rows are listed; the empty row shows the empty state, not the whole list; the address restores every filter | W-5 |
| TC-CLOSE-019 | Copy gives every passed key, and every failed or ready-to-re-test one, whatever is filtered | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC11` · TP-009 · TP-063 | (a) R-CUT; V-STATES; STK-9, 10 Passed (b) R-CUT, nothing recorded | (a) Filter to result Not tested; press each button (b) press each | (a) passed: STK-1, 3, 8, 9, 10, with `-9` before `-10`; failed: STK-2, 4; STK-5 in neither. Both comma-separated (b) each list is empty (Q-6 on what the button says) | W-6 |
| TC-CLOSE-020 | A story is must-test when it or one of its tasks is, and the close says so by the story | P1 | negative | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC12` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · TP-034 · TP-048 | R-CUT; all 8 Passed except STK-5; PROD; smoke Passed; MUST(7) only | 1. READ<br>2. Page: STK-5's row, header<br>3. CLOSE<br>4. REC(5, PASS), CLOSE | 1: STK-5 `mustTest` false, its `tasks[]` STK-7 `mustTest` true, STK-6 false; `mustTestBlocking` `[STK-5]`. 2: STK-5 shows **Must test**. 3: `422 release-must-test-unpassed` naming STK-5; nothing changes. 4: Closed | — |
| TC-CLOSE-021 | Closing is refused for the first thing missing, in a fixed order | P1 | negative | decision table (ordered blockers) | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · TP-043 · TP-048 · TP-073 | R-CUT per row; STK-1, 3…10 Passed; MUST(2) and STK-2 as the row says | CLOSE per row of W-8 | Each row answers as W-8; nothing changes in any refused row. After Mara unmarks STK-2 in rows 4–7, CLOSE answers `200` | W-8 |
| TC-CLOSE-022 | Marking in production warns, never refuses, and compares the keys it showed | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC13` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · TP-045 | R-CUT per row; V-PLAIN; MUST(2) (failed). Unpassed: STK-2, 9, 10 | PROD with `unpassedKeys`: (a) `[2,9,10]` (b) `[10,2,9]` (c) `[2,9]` (d) `[2,9,10,1]` (e) `[]` | (a), (b) `200`, `productionAt` and `productionBy` set, release still `CUT` (c)–(e) `409 release-changed`, no mark. On a release with every issue Passed, `[]` is `200` | 6 rows |
| TC-CLOSE-023 | One smoke test counts; recording again replaces it and keeps both | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC14` · TP-046 | R-CUT; all Passed; PROD | 1. SMOKE Failed, no note<br>2. `NOT_TESTED`<br>3. Failed, `Login page 500`<br>4. CLOSE<br>5. Passed, `replaces` absent<br>6. Passed, `replaces` = step 3's id, no note<br>7. `GET …/smoke-tests`, READ, CLOSE | 1, 2: `400`, nothing recorded. 3: `201`, current. 4: `422 release-smoke-not-passed`. 5: `409 check-changed`. 6: `201`. 7: newest first: Passed, then Failed with its note; `smokeTest` is the Passed one; `200` Closed | — |
| TC-CLOSE-024 | Closing carries what fails to the next release and leaves what was not verified | P1 | positive | calculation, state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · TP-050 · TP-076 | R-CUT; V-STATES; STK-10 Passed; PROD; smoke Passed | 1. Dialog: read the list<br>2. CLOSE<br>3. READ `2.4.0`; ISSUE(2, 4, 5, 9); `2.5.0` | 1: STK-2 (Failed), STK-4 (Ready to re-test) "moves to Backend 2.5.0"; STK-5 (Not tested), STK-9 (To test) "stays, unverified". 2: `unpassedKeys` `[2,4,5,9]`, `200`. 3: exactly W-7 | W-7 |
| TC-CLOSE-025 | A failed story moves with its tasks, and leaves its part behind | P1 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · TP-050 · TP-076 | R-CUT; STK-5 moved to part 2 of Accounts; REC(5, FAIL); all others Passed; PROD; smoke | CLOSE; ISSUE(5, 6, 7); READ both | STK-5 (Working) targets `2.5.0`, not in it; STK-6, 7 (Done) are **in** `2.5.0`; all three have no part in `2.5.0`; `2.4.0` lists STK-5 as carried and Accounts part 2 is no longer listed | — |
| TC-CLOSE-026 | An issue carried over and failed again is carried again, and both closed releases tell it | P1 | positive | state transition 1-switch | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC7` · TP-051 | R-CUT; V-STATES; STK-10 Passed; PROD; smoke; CLOSE `2.4.0` (W-7) | 1. Milo moves STK-2 to Done<br>2. Mara cuts Backend `2.5.0`<br>3. READ `2.5.0`<br>4. Nora REC(2, FAIL) `Still wrong`<br>5. PROD, smoke Passed, CLOSE `2.5.0`<br>6. READ both closed releases; ISSUE(2) | 3: STK-2 and STK-4 are To test, `verdict` null. 5: STK-2 Working targets `2.6.0`; STK-4 (To test) stays in `2.5.0`. 6: `carried` of `2.4.0` lists STK-2 (note `Receipt total is wrong`, now `2.6.0`) and STK-4; `carried` of `2.5.0` lists STK-2 (note `Still wrong`, `2.6.0`); STK-2's `verdicts` are `2.5.0`'s then `2.4.0`'s | — |
| TC-CLOSE-027 | Marking in production names each need that would be left behind | P1 | negative | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-058 · TP-074 | R-CUT-FE per row, plus the row of W-9 (a)–(g) | PROD(Frontend, or as the row says) without `acknowledgedNeeds`; then with the named pairs | As W-9 rows (a)–(g). Every `409 release-needs-unmet` names both keys and marks nothing; acknowledged, `200` | W-9 |
| TC-CLOSE-028 | Closing asks again for a need whose other half is only in production | P1 | negative | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-059 | R-CUT-FE, PROD, smoke Passed per row (a mark that asks is acknowledged; row k leaves Frontend open), plus the row of W-9 (h)–(k) | CLOSE without acknowledgment, then with | As W-9 rows (h)–(k); a refusal closes nothing | W-9 |
| TC-CLOSE-029 | A joint step takes both releases or neither | P1 | negative | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-060 | R-CUT, R-CUT-FE; NEED(11→2); STK-2, 11, 12 Passed; per row; for (b)–(h) both marked jointly first, as (a) | (a) PROD(Frontend, `also` Backend) (b) CLOSE jointly, both smoked (c) only Backend's smoke missing (d) only Frontend's smoke missing (e) `also`'s `unpassedKeys` short by one (f) `also` names the path release (g) `also` names a release of another project (h) `also` release already closed | (a) `200`, both marked, no need asked, `releases` = Frontend then Backend (b) `200`, both Closed (c) `422 release-smoke-not-passed` naming Backend `2.4.0` (d) the same naming Frontend `3.1.0` (e) `409 release-changed` (f) `400` (g) `404` (h) `422 release-frozen`. (c)–(h): nothing changes in **either** release | 8 rows |
| TC-CLOSE-030 | A failed needed issue is behind and asks at the cut; carried over, its lower stage speaks | P1 | negative | state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC19` · TP-061 · TP-075 | R-CUT (Frontend not cut); NEED(11→2) | 1. REC(2, FAIL); ISSUE(11)<br>2. Cut Frontend with no acknowledgment<br>3. REC(2, PASS); ISSUE(11)<br>4. REC(2, FAIL); PROD(Backend), smoke, CLOSE; ISSUE(11); cut Frontend | 1: need STK-2: `failed` true, `behind` true, `stage` `CUT`. 2: `409 release-needs-unmet`. 3: `failed` and `behind` false. 4: `stage` `NOT_IN_RELEASE`, `failed` false, `behind` true; `409` again | — |
| TC-CLOSE-031 | The release list shows In production and the testing counts in place of readiness | P1 | positive | EP | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC20` · TP-010 · TP-038 · TP-056 | R-CUT; V-PLAIN | 1. Releases list<br>2. PROD(Backend); list and `GET /releases/{r}`<br>3. UNPROD; list<br>4. PROD, smoke, CLOSE; list | 1: Backend `2.4.0` **Cut**, "5 passed · 1 failed · 2 left", no readiness meter; open `2.5.0` keeps readiness and has `testing` null. 2: **In production**, `productionAt` and `By`. 3: **Cut**, both null. 4: Closed, `closedBy` set; `testing` passed 5, failed 0, toTest 2 (Q-5) | W-4 |
| TC-CLOSE-060 | A failure recorded on an issue the dialog already listed as not passed does not move it unannounced | P1 | negative | state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · TP-049 | R-CUT; all but STK-9 Passed; PROD; smoke; Milo on the close dialog (STK-9 "stays, unverified") | 1. Nora records STK-9 Failed<br>2. Milo confirms | `open question: Q-12` — AC16 refuses a close whose list changed, and STK-9 now "moves to Backend 2.5.0"; the contract compares only the keys that have not passed, which are the same, so it closes and carries STK-9 | — |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CLOSE-032 | Each step is refused in the states it does not belong to | P1 | negative | state transition, invalid cells | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC13` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-043 · TP-017 | One SHIP release in each state: open, cut, in production, closed; a current verdict where the state allows one | REC, CLR, SMOKE, PROD, UNPROD, CLOSE on each | **Open**: all six `422 release-not-cut`. **Cut**: REC, CLR, PROD `200`; SMOKE, UNPROD, CLOSE `422 release-not-in-production`. **In production**: PROD `422 release-already-in-production`; the others follow their rules (REC, CLR, SMOKE, UNPROD succeed). **Closed**: all six `422 release-frozen`. Every refusal: nothing changes | 6 × 4 |
| TC-CLOSE-033 | Only an issue for testing in this release takes a verdict | P1 | negative | EP | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC1` · TP-017 | R-CUT, R-CUT-FE | REC on `2.4.0` for STK-6 (a story's task), STK-13 (epic), STK-11 (other release), STK-14 (no release) | Each `422 not-a-release-issue`; no verdict, no status move | 4 rows |
| TC-CLOSE-034 | Only a signed-in person records, marks, smoke tests or closes | P1 | negative | role × action | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC4` · TP-018 · TP-053 · TP-070 | R-CUT per action at the state that allows it; rows `Milo-A`, `Mara-A`, `CI`; control: Milo's session | REC, CLR, PROD, UNPROD, SMOKE, CLOSE | Tokens: `403 person-required` every time (CI: Q-2), nothing changes. Session: each succeeds | 6 × 4 |
| TC-CLOSE-035 | Assistants and CI read the verdicts | P1 | positive | role × action | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC4` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC7` · TP-040 | R-CUT; V-STATES; `Milo-A`, `CI` | READ, HISTV(2), ISSUE(2) | `Milo-A`: all three `200` with the verdicts. `CI`: ISSUE(2) `200` with `verdicts`; READ and HISTV `403` (Q-1) | 3 × 2 |
| TC-CLOSE-036 | Anyone marks must-test; only a person unmarks it on a cut release | P1 | negative | role × state | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC12` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC4` · TP-032 · TP-033 | R-CUT; rows: Milo, Mara, `Milo-A`, `CI`; STK-1 (cut) and STK-14 (no release) | 1. Mark each; HIST<br>2. Unmark STK-1<br>3. Unmark STK-14<br>4. Create an issue with `mustTest: true` as `CI` | 1: every row marks, on the issue or the release page, with `issue.must_test_changed`. 2: Milo, Mara `200`; `Milo-A`, `CI` `403 person-required`, still marked. 3: every row `200`. 4: filed must-test | 4 × 3 |
| TC-CLOSE-037 | Start testing marks the area and makes a person the owner only of an unowned one | P1 | positive | role × state | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC10` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC21` · TP-035 · TP-008 · TP-064 · TP-067 | R-CUT; Payments owner Mara; Accounts and No area unowned | 1. Nora presses **Start testing** on Accounts<br>2. Nora starts Payments<br>3. `Milo-A` sends `started: true` for No area<br>4. `CI` sends it<br>5. The same on an open and a closed release | 1: Nora is Accounts' owner, chip **In test**, the button is gone. 2: Mara stays owner, In test. 3: `200`, started, Milo its owner. 4: `403`. 5: `422 release-not-cut`; `422 release-frozen` | — |
| TC-CLOSE-038 | A failed issue stays in its release: its stack and release cannot be changed | P1 | negative | state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC5` · TP-029 | R-CUT; REC(1, FAIL) (STK-1 now Working) | Change STK-1's stack; clear it; set its target release; `release/include`; `release/exclude`; delete it | Each refused `422` (`release-frozen`); STK-1 stays in `2.4.0`, Backend, not deleted | 6 rows |
| TC-CLOSE-039 | A closed release is read-only and still reads | P1 | negative | state transition, invalid | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · TP-052 · TP-023 | R-CUT; STK-2 failed with a screenshot; a smoke test with a file; all else Passed; PROD; CLOSE | REC(1); CLR(1); SMOKE; UNPROD; PROD; `setReleaseArea`; move an issue to another part; delete STK-2's verdict file; delete the smoke file; then READ, HISTV, both files | Each write `422 release-frozen`; the reads are `200`, both files still download. The page has no action control | 9 writes |
| TC-CLOSE-040 | The page offers only what the release's state allows, and nothing testing for an imported close | P2 | positive | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC15` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC20` · TP-078 | One release each: Cut, In production without smoke, with failed smoke, with passed smoke, Closed, E-IMPORT | Open each page | Cut: **Mark in production**. Production, none or failed smoke: **Record smoke test**, **Undo production**, close blocked. Passed smoke: **Close release**, Undo. Closed: by and when, no action. Imported: Closed, no testing summary, no counts, no Carried list, no readiness panel | 6 rows |
| TC-CLOSE-041 | Nobody outside the company or without a grant reads or changes a release, verdict or file | P1 | negative | role × action | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC22` · TP-019 · TP-022 · TP-024 · TP-047 · TP-054 · TP-080 | R-CUT; STK-2 failed with a file; PROD; smoke with a file. Rows: Zed, Uma (with Acme's ids), no session | READ, HISTV, REC, CLR, smoke list and record, PROD, UNPROD, CLOSE, both file downloads and removals, must-test, Start testing; then as Milo, `also` with Umbra's release id | Zed and Uma: `404` each; no session: `401`; the joint step: `404`. Nothing changes; Umbra's lists never show an Acme release, verdict or file | 3 rows |

#### Data, interactions and concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CLOSE-042 | Every earlier verdict stays with its note and files | P1 | positive | CRUD consistency | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-014 | R-CUT | 1. REC(1, FAIL) `Refund is doubled` with a file<br>2. REC(1, PASS), no note<br>3. CLR(1)<br>4. REC(1, NOT_TESTED) `Env down`<br>5. HISTV(1) | 5: newest first Not tested, Cleared, Passed, Failed; each with who and when; Failed keeps its note and file. After 3 the row read To test; 4 was accepted with `replaces` = the cleared row's id | — |
| TC-CLOSE-043 | A verdict is added only over the one the caller saw | P1 | negative | decision table | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-015 | R-CUT per row | (a) stale `replaces` (b) none, a verdict exists (c) one given, none exists (d) CLR, nothing recorded (e) CLR twice (f) `replaces` of another issue | Each `409 check-changed`; HISTV unchanged, status unchanged | 6 rows |
| TC-CLOSE-044 | Files in a note belong to the verdict and are served through the issue | P1 | positive | use-case | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · TP-021 · TP-077 | R-CUT; Nora on STK-1's drawer | 1. Pastes a screenshot, drops a recording, picks `log.txt` (two paragraphs apart)<br>2. **Save**<br>3. Downloads each; asks `Range: bytes=0-9`<br>4. ISSUE(1) | 2: each shows where it was put, listed in the verdict's `attachments`, oldest first; the contents give `fileCount` 3. 3: `200`; `206` with the 10 bytes. 4: `verdicts[0].attachments` has 3; the issue's own `attachments` has none of them | — |
| TC-CLOSE-045 | A note cannot claim somebody else's draft | P1 | negative | EP | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC22` · TP-022 | R-CUT; a draft of Milo's, a draft of Nora's in another project | Nora REC(1, FAIL) with a note naming both ids | `200`; `attachments` is empty; both stay drafts of their uploaders and are not served on STK-1 | — |
| TC-CLOSE-046 | The uploader and a Manager remove evidence; another Member cannot; a closed release keeps it | P1 | negative | role × state | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · TP-023 | R-CUT; Nora's verdict with three files | (a) Nora removes one (b) Mara one (c) Milo one (d) after PROD, smoke and close, Nora removes it | (a), (b) `204`, gone; the verdict and note stay (c) `403` (d) `422 release-frozen`, still served | 4 rows |
| TC-CLOSE-047 | A smoke test has its own files | P1 | positive | use-case | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC14` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC22` · TP-047 | R-CUT; PROD | 1. SMOKE Failed with a screenshot<br>2. Download it<br>3. Milo removes Nora's file, then Nora<br>4. Ask for it under another release's id | 2: `200` from the smoke test's `url`. 3: Milo `403`, Nora `204`. 4: `404` | — |
| TC-CLOSE-048 | The issue page shows verdicts per release, and the assistant working the issue is told why it failed | P1 | positive | scenario | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC7` · TP-040 · TP-041 · TP-069 | R-CUT; REC(1, FAIL) `Refund is doubled` with a file | 1. ISSUE(1) and its agent context<br>2. Move STK-1 to Done<br>3. REC(1, PASS)<br>4. REC(1, FAIL) again, then CLR | 1: context `failedVerdict` with `Refund is doubled` and the file. 2: none (done). 3: none; the issue's `verdicts` lists Passed, Failed. 4: the context carries it after the fail and not after the clear; `verdicts` keeps the Cleared row | — |
| TC-CLOSE-049 | The board card says Failed in the release only while the failure stands | P1 | positive | state transition | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC5` · TP-039 | R-CUT; STK-1 Done | CARDS after each: REC(1, FAIL) · move to In review · move to Done · move to Working · REC(1, PASS) · REC(1, FAIL) · CLR | `Failed in Backend 2.4.0` after: the first fail, In review, Working again, the second fail. None after: Done, the pass, the clear. A carried-over STK-2 keeps it on the next release's card (TC-CLOSE-005) | 7 checks |
| TC-CLOSE-050 | History and audit name who did each thing | P1 | positive | CRUD consistency | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC23` · TP-020 · TP-055 | R-CUT | Nora REC(2, FAIL), CLR(2), REC(2, FAIL); Mara MUST(14); Milo PROD, UNPROD, PROD, smoke, CLOSE; HIST(2, 14), AUDIT | HIST(2): `issue.tested` three times by Nora, `issue.carried_over` by Milo. HIST(14): `issue.must_test_changed` by Mara. AUDIT: `release.verdict_recorded` × 3 (Nora), `release.marked_in_production` × 2, `release.production_unmarked`, `release.smoke_test_recorded`, `release.closed` (Milo). A refused step adds no row | — |
| TC-CLOSE-051 | Correcting a tested issue's area moves its result with it | P2 | positive | def-use | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC8` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC10` · TP-036 | R-CUT; V-PLAIN | Change STK-2 (Failed) to area Accounts; READ | STK-2 keeps `FAILED`; Payments (1, 3) stays Tested; Accounts holds 2, 4, 5, 9, 10, In test; totals unchanged: 5, 1, 2 | — |
| TC-CLOSE-052 | A carried issue may be deleted; its checks stay with the closed release, hidden | P2 | positive | CRUD consistency | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · TP-050 | TC-CLOSE-005 done | Delete STK-2; READ `2.4.0` | `204`; `carried` is empty; `2.4.0` is still Closed and its other rows unchanged (Q-9) | — |
| TC-CLOSE-053 | Two testers saving at the same instant: one verdict is added | P1 | negative | concurrent pair | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC3` · TP-016 | R-CUT; E-HOLD | Nora and Milo send REC(1) with no `replaces`, held, released together | One `200`, one `409 check-changed`; HISTV(1) holds one row, and the status follows that one only | — |
| TC-CLOSE-054 | A verdict racing a close lands before it or is refused | P1 | negative | concurrent pair | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC18` · TP-057 | R-CUT; all but STK-9 Passed; PROD; smoke; E-HOLD | Send CLOSE (with STK-9 unpassed) and REC(9, PASS), released together; repeat on fresh releases in the other send order | Either the verdict is `200` and the close is `409 release-changed`, or the close is `200` and the verdict `422 release-frozen`. Never a Closed release with a later check | — |
| TC-CLOSE-055 | Closing the same release twice at once closes it once | P2 | negative | concurrent pair | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC16` · TP-073 | R-CUT; V-PLAIN; PROD; smoke; E-HOLD | Two CLOSE requests together | One `200`, one `422 release-frozen`; STK-2 carried once; one `release.closed` (`#assumption` Q-8) | — |
| TC-CLOSE-056 | A carried issue is never lost to a cut of the next release at the same moment | P2 | positive | concurrent pair | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC17` · TP-050 | R-CUT; V-STATES; PROD; smoke | Send CLOSE(`2.4.0`) and the cut of `2.5.0` together | The close is `200`. STK-2 and STK-4 each sit in or target exactly one of `2.5.0` or `2.6.0`, never `2.4.0`, and `2.4.0` lists both as carried. A cut refused because its list moved leaves `2.5.0` Open | — |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CLOSE-057 | A verdict needs what was checked and, unless it passed, why | P1 | negative | EP, BVA 2-value | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC1` · TP-012 · TP-013 · TP-046 | R-CUT | REC(1) per row | `400`, nothing recorded and no status move: FAIL no note · FAIL note `''` · FAIL note `'   '` · NOT_TESTED no note · PASS no `checked` · FAIL no `checked` · NOT_TESTED with `checked` · result `CLEARED` · note of 20001 characters. `200`: PASS with a note (kept) · FAIL note of 20000 characters | 11 rows |
| TC-CLOSE-058 | The drawer preselects nothing and waits for uploads | P2 | positive | EP | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC1` · `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · TP-077 | R-CUT; Nora | Open STK-1's drawer; choose Passed; choose Screen checked; start a large upload | Neither Screen checked nor API only is preselected; **Save** is not usable until one is chosen for Passed; **Save** is disabled while the upload runs | — |
| TC-CLOSE-059 | A verdict's file is accepted up to 100 MB | P3 | negative | BVA 2-value | `docs/specs/2026-12-20-test-and-close-a-release-design.md AC2` · TP-021 | R-CUT | Attach files of 104857600 and 104857601 bytes to STK-1's note | The first is accepted and served; the second is refused and the note names no file for it (the limit is F2's, proven there) | 2 rows |

### Worked numbers

**W-1 — test state** (TC-CLOSE-012; release `2.4.0`)

| Row | Latest check | Issue now | State | On the page | How to reach it |
|---|---|---|---|---|---|
| 1 | none | Done | `TO_TEST` | no result | STK-9 at R-CUT |
| 2 | Cleared | Done | `TO_TEST` | no result | STK-10: PASS, CLR |
| 3 | Passed | Working | `PASSED` | Passed | STK-1: PASS, then moved to Working by hand |
| 4 | Not tested | Working | `NOT_TESTED` | Not tested | STK-3: NOT_TESTED, then moved to Working |
| 5 | Failed | Working | `FAILED` | Failed | STK-2: FAIL |
| 6 | Failed | Done, since before the check | `FAILED` | Failed, "still marked done" | E-NOMOVE; FAIL a Done issue |
| 7 | Failed | Done, entered after the check | `RETEST` | ready to re-test | STK-4: FAIL, then moved to Done |
| 8 | Failed | In review, after a fix started | `FAILED` | Failed | STK-8: FAIL, moved to In review |

**W-2 — area state** (TC-CLOSE-016). `To do` ← no verdict and not started; `Tested` ← every issue Passed, Failed or Not
tested; otherwise `In test`.

| Row | Area | What was done | State |
|---|---|---|---|
| 1 | Accounts (4, 5, 9, 10) | nothing | To do |
| 2 | Accounts | started only | In test |
| 3 | Accounts | REC(4, PASS), not started | In test |
| 4 | Payments (1, 2, 3) | 1 Passed, 2 Failed, 3 Not tested | Tested |
| 5 | Payments, as row 4 | STK-2 moved to Done (ready to re-test) | In test |
| 6 | Accounts | REC(4, PASS), CLR(4), never started | To do |
| 7 | Accounts | started, REC(4, PASS), CLR(4) | In test |
| 8 | No area (8) | STK-8 Failed | Tested |
| 9 | Accounts part 1 (4, 5), part 2 (9, 10) | 9, 10 moved to part 2; 4 and 5 Passed | part 1 Tested, part 2 To do |

**W-3 — counts** (V-STATES; 8 issues; tasks 6, 7 not counted)

| Group | Passed | Failed | Ready to re-test | Not tested | To test | Area state |
|---|---|---|---|---|---|---|
| Total | 3 (1, 3, 8) | 1 (2) | 1 (4) | 1 (5) | 2 (9, 10) | 2 of 3 tested |
| Customer (1, 2, 4, 5) | 1 | 1 | 1 | 1 | 0 | |
| Staff (3, 9, 10) | 1 | 0 | 0 | 0 | 2 | |
| No audience (8) | 1 | 0 | 0 | 0 | 0 | |
| Payments (1, 2, 3) | 2 | 1 | 0 | 0 | 0 | Tested |
| Accounts (4, 5, 9, 10) | 0 | 0 | 1 | 1 | 2 | In test |
| No area (8) | 1 | 0 | 0 | 0 | 0 | Tested |

TC-CLOSE-001 after step 4: STK-1, 3 Passed, STK-2 Failed, the other 5 To test; Payments alone Tested (1 of 3).

**W-4 — by person and list** (V-PLAIN: passed 5 = 1, 3, 4, 5, 8; failed 1 = 2; left 2 = 9, 10)

| Person | Areas | Passed | Failed | Left |
|---|---|---|---|---|
| Nora | Payments, Tested | 2 (1, 3) | 1 (2) | 0 |
| Milo | Accounts, In test | 2 (4, 5) | 0 | 2 (9, 10) |
| Nobody | No area, Tested | 1 (8) | 0 | 0 |

After the close, STK-2 has left `2.4.0`: passed 5, failed 0, to test 2 (contract `testing`; Q-5).

**W-5 — filters** (V-STATES, R-OWN, must-test on STK-2 and on STK-7, so STK-5 counts)

| Filters | Rows |
|---|---|
| owner Mine (Nora) | 1, 2, 3 |
| owner Nobody | 8 |
| owner Milo | 4, 5, 9, 10 |
| area state Tested | 1, 2, 3, 8 |
| area state In test | 4, 5, 9, 10 |
| area state To do | none (empty state) |
| result Failed · Ready to re-test · Not tested · To test · Passed | 2 · 4 · 5 · 9, 10 · 1, 3, 8 |
| must-test | 2, 5 |
| owner Milo + result To test + audience Staff | 9, 10 |
| owner Mine + result Passed + audience Customer | 1 |
| owner Mine + must-test | 2 |
| area Accounts + result Passed | none (empty state) |
| search `password` | 4 |

**W-6 — key lists.** V-STATES: passed 1, 3, 8; failed and re-test 2, 4. Plus STK-10 Passed: passed 1, 3, 8, 10. Plus 9
and 10 Passed: passed 1, 3, 8, 9, 10. STK-5 (Not tested) is in no list.

**W-7 — where each issue ends** (close of `2.4.0` after V-STATES + STK-10 Passed)

| Issue | State at close | Status | Ends |
|---|---|---|---|
| STK-2 | Failed | Working | **targeting** `2.5.0`, not in it; carried |
| STK-4 | Ready to re-test | Done | **in** `2.5.0`; carried |
| STK-5 | Not tested | Done | stays in `2.4.0` |
| STK-9 | To test | Done | stays in `2.4.0` |
| STK-1, 3, 8, 10 | Passed | Done | stay in `2.4.0` |

`2.4.0` after: 6 issues (1, 3, 5, 8, 9, 10); `testing` passed 4, failed 0, retest 0, notTested 1, toTest 1; `carried`
STK-2 and STK-4, each with its Failed verdict and version `2.5.0`. In TC-CLOSE-005 (V-PLAIN) only STK-2 moves.

**W-8 — close blockers** (STK-2 must-test)

| Row | Mark | Smoke | STK-2 | Sent `unpassedKeys` | Answer |
|---|---|---|---|---|---|
| 1 | none | none | To test | correct | `422 release-not-in-production` |
| 2 | yes | none | To test | correct | `422 release-smoke-not-passed` |
| 3 | yes | Failed | To test | correct | `422 release-smoke-not-passed` |
| 4 | yes | Passed | To test | correct | `422 release-must-test-unpassed` (STK-2) |
| 5 | yes | Passed | Not tested | correct | the same |
| 6 | yes | Passed | Failed | correct | the same |
| 7 | yes | Passed | Ready to re-test | correct | the same |
| 8 | yes | Passed | To test | `[]` | `422 release-must-test-unpassed`, not `release-changed` |
| 9 | yes | Passed | Passed | `[STK-2]` | `409 release-changed` |
| 10 | yes | Passed | Passed, with NEED(8→12) | `[]` and no acknowledgment | `409 release-needs-unmet` |
| 11 | yes | Passed | Passed | `[]` | `200`, Closed |

**W-9 — needs at a step.** Unmet: the needed issue failed; or it is not in a release taking the step and its stage is
below the step (production: none, open, cut; close: also in production).

| Row | Need | Where the needed issue is | Step | Unmet? |
|---|---|---|---|---|
| a | 11→14 | no release | mark Frontend | yes |
| b | 11→15, STK-15 moved to Done | open `2.5.0` | mark Frontend | yes |
| c | 11→2, Passed | cut `2.4.0` | mark Frontend | yes |
| d | 11→2, Passed | `2.4.0` in production | mark Frontend | no, `200` |
| e | 11→2, Passed | `2.4.0` closed | mark Frontend | no, `200` |
| f | 11→2, **Failed** | `2.4.0` in production | mark Frontend | yes |
| g | 6→12 (a story's task needs) | open `3.1.0` | mark Backend `2.4.0` | yes, names STK-6 and STK-12 |
| h | 11→2, Passed | cut `2.4.0` | close Frontend | yes |
| i | 11→2, Passed | `2.4.0` in production | close Frontend | yes |
| j | 11→2, Passed | `2.4.0` closed | close Frontend | no, `200` |
| k | 11→2 | `2.4.0` in production and smoked, Frontend open | close **Backend** | no: only the needing side asks, `200` |

For row g, Frontend is not cut.

### Cleanup (always runs — restore starting state)

- Roll back any open E-HOLD session. A close is not undone: archive or delete the case projects, with Umbra's (on a
  local stack `docker compose down -v` is the reset).
- Revoke `Milo-A`, `Mara-A` and `CI`; turn `tcmsFaults.off()`.

## Coverage Summary

### Journeys

| Line | Cases | Covered? |
|---|---|---|
| J1 | TC-CLOSE-001, 002 | ✅ |
| J2 | TC-CLOSE-003, 004 | ✅ |
| J3 | TC-CLOSE-005, 006, 007 | ✅ |
| J4 | TC-CLOSE-008, 009 | ✅ |

### AC → TC

| AC | Cases | Covered? |
|---|---|---|
| AC1 | TC-CLOSE-001, 012, 033, 057, 058 | ✅ |
| AC2 | TC-CLOSE-001, 039, 044, 045, 046, 047, 058, 059 | ✅ |
| AC3 | TC-CLOSE-001, 002, 015, 032, 042, 043, 053 | ✅ |
| AC4 | TC-CLOSE-011, 034, 035, 036 | ✅ |
| AC5 | TC-CLOSE-003, 004, 013, 038, 049 | ✅ |
| AC6 | TC-CLOSE-003, 004, 012, 014, 015 | ✅ |
| AC7 | TC-CLOSE-003, 026, 035, 048 | ✅ |
| AC8 | TC-CLOSE-010, 017, 051 | ✅ |
| AC9 | TC-CLOSE-010, 018 | ✅ |
| AC10 | TC-CLOSE-001, 011, 016, 037, 051 | ✅ |
| AC11 | TC-CLOSE-010, 019 | ✅ |
| AC12 | TC-CLOSE-011, 020, 036 | ✅ |
| AC13 | TC-CLOSE-005, 007, 022, 032 | ✅ |
| AC14 | TC-CLOSE-005, 007, 023, 047 | ✅ |
| AC15 | TC-CLOSE-005, 006, 020, 021, 032, 040 | ✅ |
| AC16 | TC-CLOSE-005, 006, 022, 024, 060, 055 | ✅ |
| AC17 | TC-CLOSE-005, 024, 025, 026, 060, 052, 056 | ✅ |
| AC18 | TC-CLOSE-005, 032, 039, 040, 046, 054 | ✅ |
| AC19 | TC-CLOSE-008, 009, 027, 028, 029, 030 | ✅ |
| AC20 | TC-CLOSE-031, 040 | ✅ |
| AC21 | TC-CLOSE-011, 037 | ✅ |
| AC22 | TC-CLOSE-041, 045, 047 | ✅ |
| AC23 | TC-CLOSE-050 | ✅ |

### TP → TC

| TP | Cases |
|---|---|
| TP-001 | TC-CLOSE-001, 002 |
| TP-002 | TC-CLOSE-003, 004 |
| TP-003 | TC-CLOSE-003 |
| TP-004 | TC-CLOSE-005, 006, 007 |
| TP-005 | TC-CLOSE-008, 009 |
| TP-006 | TC-CLOSE-010, 017 |
| TP-007 | TC-CLOSE-010, 018 |
| TP-008 | TC-CLOSE-010, 037 |
| TP-009 | TC-CLOSE-010, 019 |
| TP-010 | TC-CLOSE-031 |
| TP-011 | TC-CLOSE-001 |
| TP-012 | TC-CLOSE-057 |
| TP-013 | TC-CLOSE-057 |
| TP-014 | TC-CLOSE-042 |
| TP-015 | TC-CLOSE-002, 043 |
| TP-016 | TC-CLOSE-053 |
| TP-017 | TC-CLOSE-032, 033 |
| TP-018 | TC-CLOSE-034 |
| TP-019 | TC-CLOSE-041 |
| TP-020 | TC-CLOSE-050 |
| TP-021 | TC-CLOSE-044, 059 |
| TP-022 | TC-CLOSE-041, 045 |
| TP-023 | TC-CLOSE-039, 046 |
| TP-024 | TC-CLOSE-041 |
| TP-025 | TC-CLOSE-013 |
| TP-026 | TC-CLOSE-004, 013 |
| TP-027 | TC-CLOSE-014 |
| TP-028 | TC-CLOSE-015 |
| TP-029 | TC-CLOSE-038 |
| TP-030 | TC-CLOSE-004 |
| TP-031 | TC-CLOSE-012 |
| TP-032 | TC-CLOSE-036 |
| TP-033 | TC-CLOSE-036 |
| TP-034 | TC-CLOSE-020 |
| TP-035 | TC-CLOSE-037 |
| TP-036 | TC-CLOSE-017, 051 |
| TP-037 | TC-CLOSE-016 |
| TP-038 | TC-CLOSE-031 |
| TP-039 | TC-CLOSE-049 |
| TP-040 | TC-CLOSE-035, 048 |
| TP-041 | TC-CLOSE-048 |
| TP-042 | TC-CLOSE-005 |
| TP-043 | TC-CLOSE-021, 032 |
| TP-044 | TC-CLOSE-007 |
| TP-045 | TC-CLOSE-022 |
| TP-046 | TC-CLOSE-023, 057 |
| TP-047 | TC-CLOSE-041, 047 |
| TP-048 | TC-CLOSE-020, 021 |
| TP-049 | TC-CLOSE-006, 060 |
| TP-050 | TC-CLOSE-024, 025, 052, 056 |
| TP-051 | TC-CLOSE-026 |
| TP-052 | TC-CLOSE-039 |
| TP-053 | TC-CLOSE-034 |
| TP-054 | TC-CLOSE-041 |
| TP-055 | TC-CLOSE-050 |
| TP-056 | TC-CLOSE-031 |
| TP-057 | TC-CLOSE-054 |
| TP-058 | TC-CLOSE-027 |
| TP-059 | TC-CLOSE-009, 028 |
| TP-060 | TC-CLOSE-008, 029 |
| TP-061 | TC-CLOSE-030 |
| TP-062 | TC-CLOSE-011 |
| TP-063 | TC-CLOSE-011, 019 |
| TP-064 | TC-CLOSE-011, 037 |
| TP-065 | TC-CLOSE-011 |
| TP-066 | TC-CLOSE-011 |
| TP-067 | TC-CLOSE-011, 037 |
| TP-068 | TC-CLOSE-011 |
| TP-069 | TC-CLOSE-048 |
| TP-070 | TC-CLOSE-011, 034 |
| TP-071 | TC-CLOSE-012 |
| TP-072 | TC-CLOSE-016 |
| TP-073 | TC-CLOSE-021, 055 |
| TP-074 | TC-CLOSE-027 |
| TP-075 | TC-CLOSE-030 |
| TP-076 | TC-CLOSE-024, 025 |
| TP-077 | TC-CLOSE-017, 044, 058 |
| TP-078 | TC-CLOSE-040 |
| TP-080 | TC-CLOSE-041 |

### Connections (basis §8)

| Connection | Cases |
|---|---|
| X-1 verdict → status mover → board, release effect | TC-CLOSE-013, 014, 015, 049 |
| X-2 close → carry-over → the stack's open release, history, audit | TC-CLOSE-024, 025, 026, 050 |
| X-3 failed verdict → need check at cut and steps | TC-CLOSE-030, 027 |
| X-4 verdict files → attachments, drafts, issue paths | TC-CLOSE-044, 045, 046, 047 |
| X-5 reads → card, issue page, agent context, list, CLI, MCP | TC-CLOSE-011, 031, 048, 049 |
| X-6 foreign: status move, board, merged pull request on a failed issue | TC-CLOSE-003, 004, 049 |
| X-7 foreign: stack, release, delete on a cut or carried issue | TC-CLOSE-038, 052 |
| X-8 foreign: sorting correction of area or audience | TC-CLOSE-051 |
| X-9 foreign: a cut of the next release during a close | TC-CLOSE-056 |
| X-10 invariant: a closed release gains nothing | TC-CLOSE-032, 039, 054 |

### Plan rows with no case

`TP-081`–`TP-085` are contract conformance, regression, builds and coverage: G1 measures them. `TP-079` (CLI and MCP
branch units) is carried by T1's tests; its user-visible branches are in TC-CLOSE-011. `TP-080`'s database CHECKs are
B1's schema test; TC-CLOSE-041 proves the isolation they back.

## Review

Depth gate, run on this suite:

| Check | Result |
|---|---|
| Every actor goal has a journey | U1: TC-CLOSE-001, 002 · U3: 003, 004 · U4: 005–009 · U2: 010 · assistant: 011 |
| §8 has entries and cross-feature techniques are used | yes (scenario, foreign state, def-use, concurrent pairs, invariant) |
| Every rule and calculation asserts a business effect, figures worked | W-1…W-9 |
| Field layer at most a third | 3 of 60 |
| P1 cases assert more than a message | yes |
| Every §8 row has a case or a reason | yes |
| Every `?` is a case, a deferral or a question | Q-1…Q-12 in the basis; TC-CLOSE-060 expects Q-12, TC-CLOSE-055 rests on Q-8 |

| # | Finding | Severity | Where |
|---|---|---|---|
| 1 | A verdict can change what a close will do to an issue without changing the keys the dialog sent, so AC16's "refused if that list changed" is not met by the contract | major | basis Q-12, TC-CLOSE-060 |
| 2 | After a close carries failed issues away, the closed release counts `failed` 0, while AC20 asks how many failed | major | basis Q-5, TC-CLOSE-031 |
| 3 | AC4 says CI reads verdicts; the release reads answer CI `403` | minor | Q-1, TC-CLOSE-035 |
| 4 | What **failed** and **left** hold, when some issues are ready to re-test or not tested, is unsaid | minor | Q-4 |
| 5 | A refused pass "says why" and no response carries the reason | minor | Q-7, TC-CLOSE-014 |
| 6 | The spec shows no time-equal or double-close outcome | minor | Q-8, Q-11 |
