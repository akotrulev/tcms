## Test Cases: Runbooks run by an assistant and reported back

**Source**: `docs/specs/2026-12-20-runbooks-and-runs-design.md` AC1–AC23, J1–J4 — basis `docs/test-cases/045-runbooks-and-runs-basis.md`
**Test plan**: `docs/test-plans/045-runbooks-and-runs.md` v1 (`TP-` rows in Source)
**Coverage**: full
**Techniques applied**: use-case (J1–J4 and four more goals, main and exception), decision tables (outcome 6/6,
recording 9/9, wait-end, has-a-screen), state transition (run, test, wait), role × action, EP, 2-value BVA on every
limit, state transition across owners, invariant attack
**Balance**: journeys 11 · rules and calculations 26 · states and permissions 16 · data, interaction, temporal, concurrency 26 · field 6 (85 cases; field 7 %); P1 68, P2 14, P3 3; positive 51, negative 34
**Generated**: 2026-12-23 (written before the behaviour; nothing was run)

### Setup (shared preconditions — run once before the suite)

- **Environment**: a local stack from the commit under test (plan 045 complete), `$API=http://localhost:8080/api/v1`,
  web `$WEB=http://localhost:5173`, also the configured public address; `curl`, `jq`, `psql`, `tcms` and the MCP
  server built from `packages/`, an MCP client. AI is **off**: a token with a script plays the assistant.
- **People**: **Mara** (Manager), **Milo** (Member), **Nora** (Member, tester), **Cora** (Company Admin), **Zed**
  (company Acme, no grant on the project), **Uma** (Manager in company **Umbra**).
- **Credentials**: `Nora-A`, `Milo-A` (their own assistant tokens, purpose `API`); `Nora-APP` and `Nora-SRV`
  (further assistant tokens of Nora whose `purpose` is set by SQL to `IN_APP_ASSISTANT` and `SERVER_AGENT`); `CI`
  (a CI credential of the project). "Session" is a signed-in browser or its cookie.
- **DPT** — a project **of the case's own** (a cut is final): name `Depot`, stacks **Backend** (open `2.4.0`) and
  **Frontend** (open `3.1.0`), areas **Payments** and **Accounts**, no release area limit.

| Key | Area, stack | Title | Sheet entry (saved by Mara) |
|---|---|---|---|
| DPT-1 | Payments, Backend (story) | Refund a card payment | K1, K2 |
| DPT-2 | Payments, Backend | Email the receipt | K3–K7 |
| DPT-3 | Payments, Backend, **must test** | Staff refund list | K8, K9 |
| DPT-4 | Payments, Backend | Cache the build in CI | K10, **evidence only** |
| DPT-5 | Payments, Backend | Export payments as CSV | K11, K12, **no screen shows it** |
| DPT-6 | Accounts, Backend | Reset a password by email | K13 |
| DPT-7 | No area, Backend | Delete stale sessions nightly | K14 |
| DPT-8 | Payments, Backend | Refund fee report | **no entry** |
| DPT-9 | Payments, Backend | Payment search | a `## Check` heading with no line |
| DPT-10 | task of DPT-1 | Refund endpoint | — |
| DPT-11 | Payments **part 2**, Backend | Payout list | K15 |
| DPT-12 | Frontend | Receipt download button | — (not in `2.4.0`) |

  All are **Done** before the cut. An entry's body is `## Check` then its lines of W-CL, each after `- `;
  `questions: []`.
- **CUT** — Mara cuts Backend `2.4.0` (release `R`), moves DPT-11 to Payments part 2, saves the entries. Nobody owns
  any part. The next open Backend release is `2.5.0`.
- **BOOK** — Mara (session) creates the **Payments** runbook, tests in this order, and the **Accounts** one. Notes
  and every body contain `BOOK-MARKER-77`.

| Test | Title | Carries |
|---|---|---|
| T1 | Refund above the limit | DPT-1 K1 |
| T2 | Late refund | DPT-1 K2 |
| T3 | Receipt is sent | DPT-2 K3, K4, K5 |
| T4 | Receipt edge cases | DPT-2 K6, K7 |
| T5 | Refund list | DPT-3 K8, K9 |
| T6 | Build cache | DPT-4 (whole issue) |
| T7 | CSV export | DPT-5 K11, K12 |
| T8 | Fee report | DPT-8 (whole issue) |
| T9 | Payment search | DPT-9 (whole issue) |
| Accounts T1 | Reset link | DPT-6 K13 |

- **Recipes** — **START(who, area, part)** = `POST /releases/{R}/runbook-runs`
  `{areaId, part, build:"2.4.0+318", environment:"staging", assistant:"Claude Code"}` ·
  **RES(Tn, outcome, surface, seen)** = `PUT …/runbook-runs/{runId}/results/{testId}` · **FIN(body)** =
  `POST …/finish` · **RUN(n)** = `GET …/runbook-runs/{runId}` · **REC(k, result, surface, note)** = a session's
  `PUT /releases/{R}/issues/DPT-k/verdict` with the current `replaces` · **VERD(k)** = `GET …/issues/DPT-k/verdicts` ·
  **READ** = `GET /releases/{R}/contents` · **PACK / MAT / PROMPT(area, part)** = `GET /releases/{R}/pack`,
  `…/pack/material`, `…/pack/prompt` · **FIXED(k)** = Milo moves DPT-k to Done again ·
  **CLOSE** = Mara marks `2.4.0` in production, records a passed smoke test and closes it (DPT-3 passed first). Unless a case says, the
  starter is `Nora-A` and the part is Payments 1. A result not listed is not reported. `seen` is `seen Tn` unless given.
- **RUN1** — CUT, BOOK, then the run of W-RUN1.
- **"Nothing changes"** after a refusal: RUN(n), VERD(k), READ and the runbook read as before, and no audit event.
- **Environment needs**: SQL as the Postgres superuser (token purpose); files of 104 857 600 and 104 857 601 bytes;
  the draft sweep run on demand; a nearly full disk for `507` (else owner `UploadLinkAcceptanceTests`); a real
  vendor key only for the case marked **E-VENDOR**.
- **Note for automation** (test plan §8): a test harness whose clock stands still must move a finished run one
  minute back before a person records or clears, and move runs with any other time-passing helper. A manual run
  needs nothing.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-RB-001 | A tester clears a waiting issue from the release page: the run's result fills her verdict and the mark goes | P1 | positive | use-case (J1 main) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J1` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` TP-001 | RUN1; Nora | 1. Release page: header reads `2 waiting for your check`<br>2. Filter **Waiting for my check** → DPT-3 and DPT-5<br>3. DPT-5 **Record** → **From run 1**: failed, why it waits, T7 with `Amount column shows 812.5` and `csv.png`<br>4. **Use this result** → result Failed and a note filled in, surface unchosen; **Save** is refused without one<br>5. Choose **Screen checked**, **Save** | DPT-5 reads Failed, its card is in Working; VERD(5) has one row: `FAIL`, `SCREEN`, by Nora, `runNumber` 1, `byRun` false, sent with `runId`. The mark is gone, the header reads `1 waiting for your check`, RUN(1) shows DPT-5 `resolved` | W-RUN1 |
| TC-RB-002 | A verdict recorded meanwhile is shown, and what the tester typed stays | P1 | negative | use-case (J1 exception) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J1` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` TP-001 | RUN1; Nora has DPT-5's drawer open, **Use this result** pressed, **Screen checked**, note `my own words` added | 1. Milo REC(5, PASS, SCREEN, `checked by hand`)<br>2. Nora **Save** | Refused `check-changed`: the drawer shows Milo's Passed verdict and her note is still in the field. VERD(5) has Milo's row only; the card is Done; DPT-5 no longer waits (a person answered it) | — |
| TC-RB-003 | A tester follows a condition to its test, its run, its evidence and the failed verdict on the issue | P1 | positive | use-case (J2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J2` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC21` TP-002 | RUN1, then TC-RB-001's steps; Nora | 1. Release page → **What to check** (Payments 1)<br>2. Reads DPT-1, DPT-5, DPT-9<br>3. Presses T7's **Run 1**<br>4. Opens DPT-5, Testing section | 2: DPT-1 shows K1 with `T1` passed and K2 with `T2` passed; DPT-5 shows K11 and K12 with `T7` failed; DPT-9 has no check line. 3: the run page: area, part, run 1, finished, Nora, `Claude Code`, `2.4.0+318`, `staging`, both times; 6 issues; T7 failed, screen, what was seen, `csv.png`; 2 assumptions, 1 deviation, `Two test refunds in the sandbox shop`. 4: the failed verdict names run 1 and shows T7's result and file | W-RUN1 |
| TC-RB-004 | A Member corrects a test and the next reader gets the new text, the old one kept | P1 | positive | use-case (J3 main) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J3` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC2` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC3` TP-003 | CUT; BOOK; Milo | 1. Release page → **Runbook** (Payments)<br>2. T1 **Edit**, body `Refund 500.01 EUR: two approvers.`, **Save**<br>3. Reload, **History** | 2–3: T1 shows the new body, written by Milo, not by an assistant; History lists it first and Mara's text second, with **Restore this text**. The save sent `replaces` = the revision Milo read | — |
| TC-RB-005 | Two people edit one test: the second sees the other text and loses nothing | P1 | negative | use-case (J3 exception) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J3` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC2` TP-003 TP-009 | CUT; BOOK; Milo and Nora both have T1's editor open | 1. Milo saves `Milo text`<br>2. Nora types `Nora text`, **Save** | Refused `runbook-changed`: `Milo text` is shown as the other text, `Nora text` is still in the editor; T1 reads `Milo text` | — |
| TC-RB-006 | A tester confirms one assumption and corrects another, and the run says who | P1 | positive | use-case (J4) | `docs/specs/2026-12-20-runbooks-and-runs-design.md J4` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC16` TP-004 | RUN1; Nora, on run 1's page | 1. Assumption 1 **Confirm**<br>2. Assumption 2 **Correct** with `Firefox is the browser the team supports.`<br>3. Reload | 1: it reads confirmed by Nora with the time. 2: its assumed text stays `Chrome`, the ruling stands beside it with Nora and the time. VERD of DPT-1, 2, 4, 8 and the waits are unchanged. Before step 1 both read unconfirmed. Audit: two `release.run_assumption_confirmed` | W-RUN1 |
| TC-RB-007 | A tester's assistant takes the prompt, extends the runbook and reports: four verdicts recorded, two issues wait | P1 | positive | use-case (end to end) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC4` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC5` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC10` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC12` TP-042 TP-043 TP-044 TP-055 | CUT; BOOK; nobody owns a part; `Nora-A` | 1. Nora copies the prompt of Payments part 1<br>2. `Nora-A` reads the pack and runbook<br>3. START<br>4. Adds a test T10 (`Payout day`, DPT-11 K15)<br>5. Reports and finishes as W-RUN1<br>6. Nora opens the release page | 3: Payments 1 is owned by Nora, In test. 4: the test is `T10`. 5: RUN(1) `FINISHED`, issues exactly as W-RUN1. 6: `2 waiting for your check`; DPT-1 and DPT-4 Passed, DPT-2 and DPT-8 Not tested, all recorded `by Nora's assistant, run 1`; release testing figures 2 passed, 2 not tested, 6 to test, 0 failed | W-RUN1 |
| TC-RB-008 | A failed issue is fixed and the next run's screen pass is recorded, while the other wait stays | P1 | positive | use-case (re-test), state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC15` TP-049 TP-050 TP-054 TP-065 | RUN1, then TC-RB-001 (DPT-5 Failed on screen) | 1. FIXED(5) → **Ready to re-test**<br>2. START, RES(T7, PASSED, SCREEN, `812.50`)<br>3. FIN({})<br>4. READ, RUN(1) | 3: run 2 (`number` 2) records DPT-5 Passed, screen, `byRun`; the card stays Done. 4: DPT-5 Passed, chip Run 2; DPT-3 still waits `MUST_TEST_SCREEN` on run 1 (run 2 did not report on it); `waitingCount` 1; run 1's results and issues are as before | — |
| TC-RB-009 | The next cut reuses the runbook, extends it and marks what is new to each tester | P1 | positive | use-case (long) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC4` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC22` TP-012 TP-033 | RUN1; then task DPT-13 (Payments, `Partial refund`) is Done and Mara cuts `2.5.0` | 1. `Nora-A` reads the Payments runbook<br>2. MAT of `2.5.0` Payments 1<br>3. `Nora-A` adds `Partial refund` carrying DPT-13<br>4. Nora and Milo read the runbook | 1: T1–T9 with bodies unchanged; T1 `lastResult` `PASSED`, T7 `FAILED`, T9 null. 2: `runbook` holds the notes and T1–T9. 3: it is `T10`. 4: `changedSinceYourRun`: Nora T10 true, T1 false; Milo (never ran) T1 and T10 true. `listRunbooks`: Payments 10 tests, `lastRunAt` set | W-RUN1 |
| TC-RB-010 | The whole run is done from a shell, with a screenshot | P1 | positive | use-case (CLI) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC20` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-067 TP-068 TP-069 TP-070 TP-071 TP-072 TP-073 | CUT; BOOK; `tcms` with `Nora-A` | 1. `tcms release runbook Backend 2.4.0 --area Payments`<br>2. `runbook-save`: notes and T1's new body<br>3. `run-start` Payments 1<br>4. `run-result` T7 failed, screen, with the path of `csv.png`<br>5. `run-finish` with DPT-4 passed and its note<br>6. `runs`<br>7. `pack-save` DPT-8 (no entry) with `--no-screen` | 1: notes and 9 tests printed. 2: both saved, `byAssistant` true. 4: RUN shows the file under T7. 5: DPT-4 Passed, Evidence; DPT-5 waits `FAILED`. 6: run 1 finished. 7: DPT-8's new entry reads `noScreen` true | — |
| TC-RB-011 | The whole run is done over MCP, a hosted assistant sending its file through a link | P1 | positive | use-case (MCP) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC20` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-074 TP-075 TP-076 TP-077 TP-078 | CUT; BOOK; MCP client over `--http` with `Nora-A` | 1. `tcms_read_runbook` `view: runbook`<br>2. `tcms_write_runbook` `save-notes`, `save-test`<br>3. `tcms_write_runbook_run` `start`<br>4. `upload-link` → run its `curl` line with `csv.png`<br>5. `result` with the draft id, `finish`<br>6. `tcms_read_runbook` `view: runs`, `view: run` | 1: notes and tests. 2: both saved. 4: a one-file link and a `curl` line that sends it. 5: the result holds `csv.png`; the run is finished. 6: run 1 in the list; the one run with results and issues | — |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-RB-012 | Lines differing only in marker, case and closing punctuation are one check | P1 | positive | EP (check lines) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` TP-079 TP-062 | CUT; BOOK; Accounts `T2`, added for the case, carries DPT-6 `fd8f3dcd8c2aaf51`; a session saves DPT-6 per row | For each of W-CL's five variant lines as DPT-6's only check, one row each: PACK(Accounts, 1) | Every row lists one check with `checkId` `fd8f3dcd8c2aaf51`, carried by Accounts `T2`. All five in one entry list **one** check | W-CL |
| TC-RB-013 | Lines differing in words are two checks, and a reworded line is carried by no test | P1 | negative | EP (check lines) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` TP-079 TP-062 | CUT; BOOK; `Nora-A` ran T1 and T2 passed and finished | (a) Mara saves DPT-1 with `approver.` and `signature.` lines of W-CL plus K2 (b) Mara rewords K2 to `31` → `30` days | (a) three checks: `fd8f3dcd8c2aaf51` carried by T1, `747a16eb455f62c6` by T2, `9e0d0ee793bf04e8` **No test** (b) K2's line is now `76e8755d3ff5a126`, **No test**, although T2 passed | W-CL |
| TC-RB-014 | Only the lines under the Check heading, up to the next heading, are checks | P2 | positive | EP (check lines) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` TP-079 | CUT | Save DPT-9 with `## Was`, `Not a check.`, `## Check`, (empty line), `- A payout is listed under its day.`, `## Where to see it`, `1. Open Payouts.` | PACK lists exactly one check for DPT-9, `5488d962e7012000`; with no line under `## Check` it lists none | W-CL |
| TC-RB-015 | Any failed test that carries an issue makes it failed, whatever else passed | P1 | positive | decision table (outcome row 1) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-035 | CUT; BOOK; fresh run per row | RES as W-O1 rows a–c, FIN({}) | DPT-1 `FAIL` with the row's surface; it waits `FAILED`; VERD(1) empty | W-O1 |
| TC-RB-016 | An evidence-only issue takes the result given at finish, checked Evidence | P1 | positive | decision table (outcome row 2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-036 | CUT; BOOK; fresh run per row | FIN as W-O2 rows a–b | a: DPT-4 `PASS`, `EVIDENCE`, note kept, recorded Passed. b: `FAIL`, `EVIDENCE`, waits `FAILED`, VERD(4) empty | W-O2 |
| TC-RB-017 | An evidence-only outcome needs a note, and no other issue may be given a result | P1 | negative | decision table (outcome row 2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-036 | CUT; BOOK; running run | 1. FIN with DPT-4 `PASS` and no note<br>2. FIN with DPT-1 `PASS` and a note<br>3. FIN with DPT-1 `NOT_TESTED` `no sandbox` | 1–2: `400`; the run is still `RUNNING`, nothing recorded. 3: accepted; DPT-1 `NOT_TESTED`, note `no sandbox` | W-O2 |
| TC-RB-018 | An evidence-only issue a test carried but finish gave no result for is not tested | P3 | negative | decision table (outcome row 2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-036 `#assumption` Q-5 | CUT; BOOK | RES(T6, PASSED, API_ONLY), FIN({}) | DPT-4 `NOT_TESTED`, never `PASS` | W-O2 |
| TC-RB-019 | An issue with no sheet entry never passes | P1 | negative | decision table (outcome row 3) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-037 | CUT; BOOK; fresh run per row | a: RES(T8, PASSED, SCREEN) b: RES(T8, FAILED, SCREEN); FIN({}) | a: DPT-8 `NOT_TESTED`, note `no sheet`. b: `FAIL`, waits `FAILED` | W-O3 |
| TC-RB-020 | An issue passes when every check has a passed test and none is left out, on screen if one used it | P1 | positive | decision table (outcome row 4) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-038 | CUT; BOOK; fresh run per row | RES as W-O4 rows a–c, FIN({}) | a: `PASS` `API_ONLY`. b: `PASS` `SCREEN`. c: `PASS` although the second carrier of K1 was never reported (Q-4). Each recorded Passed with that surface | W-O4 |
| TC-RB-021 | An entry with no check lines passes on a passed carrying test and none not run | P1 | positive | decision table (outcome row 5) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-039 | CUT; BOOK; fresh run per row | a: RES(T9, PASSED, SCREEN) b: RES(T9, NOT_RUN, —, `no data`); FIN({}) | a: DPT-9 `PASS` `SCREEN`. b: `NOT_TESTED` | W-O5 |
| TC-RB-022 | A partial run reads not tested and names what was not run | P1 | negative | decision table (outcome row 6) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-040 | CUT; BOOK; fresh run per row | RES as W-O6 rows a–d, FIN({}) | `NOT_TESTED`, no surface, `notRun` holding the row's lines and test keys and nothing that passed; recorded Not tested | W-O6 |
| TC-RB-023 | A story's tasks count for it, an untouched issue is left alone, a named one is listed | P1 | positive | decision table (which issues) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-041 | CUT; BOOK; T11 carries DPT-10 | 1. RES(T1 PASSED, T2 PASSED, T11 FAILED SCREEN)<br>2. FIN with DPT-6 `NOT_TESTED` (Accounts)<br>3. FIN with DPT-12 `NOT_TESTED`<br>4. FIN with DPT-3 `NOT_TESTED` `no data` | 2–3: `422 not-a-release-issue`, run `RUNNING`, nothing recorded. 4: DPT-1 `FAIL` (its task's test failed); DPT-3 `NOT_TESTED` with `no data` and waits `MUST_TEST_SCREEN`; DPT-2, 5, 9 have no row and no verdict | — |
| TC-RB-024 | A finished run records passes and not-tested itself, in the tester's name, and a pass moves the card | P1 | positive | decision table (recording row 9) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC10` TP-042 | CUT; BOOK; Milo moves DPT-1 to Working | RES(T1 SCREEN, T2 SCREEN passed; T3 passed), FIN({}) | VERD(1): `PASS`, `SCREEN`, by Nora, run 1, `byRun`; DPT-1's card moves to Done. VERD(2): `NOT_TESTED`, `byRun`. No person acted | W-R9 |
| TC-RB-025 | A failure waits: nothing is recorded and the card does not move until a person records it | P1 | negative | decision table (recording row 5) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` TP-043 TP-097 | CUT; BOOK | 1. RES(T1 FAILED SCREEN, T2 PASSED), FIN({})<br>2. READ<br>3. Nora REC(1, FAIL, SCREEN, `no second approver`) with `runId` | 1–2: waits `FAILED`, VERD(1) empty, card Done, state To test. 3: Failed, card to Working, as any failure; `resolved` true; the verdict names run 1 with `byRun` false | W-R5 |
| TC-RB-026 | A must-test issue with a screen waits whatever the outcome | P1 | negative | decision table (recording row 4) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC12` TP-044 | CUT; BOOK; fresh run per row | a: RES(T5 PASSED SCREEN) b: RES(T5 FAILED SCREEN) c: FIN names DPT-3 `NOT_TESTED` | Each: DPT-3 waits `MUST_TEST_SCREEN`; VERD(3) empty; card Done | W-R4 |
| TC-RB-027 | A must-test issue no screen shows is recorded as any other, unless a test used a screen | P1 | positive | decision table (has a screen) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC12` TP-045 TP-086 | CUT; BOOK; DPT-4, 5 and 8 also marked must-test | rows of W-HS, one fresh run each | As W-HS: recorded or waiting | W-HS |
| TC-RB-028 | A later pass beside an unanswered failure waits and records nothing | P1 | negative | decision table (recording row 1), 1-switch | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-046 TP-052 | CUT; BOOK; run 1 failed DPT-1 and waits | 1. Run 2 passes T1 and T2<br>2. Run 3 passes them again<br>3. Run 4 fails T1<br>4. Run 5 passes<br>(READ after step 2) | 1–2: each waits `EARLIER_FAILURE`, VERD(1) empty; READ: the row shows run 3 with `failedRun` run 1. 3: waits `FAILED`. 4: `EARLIER_FAILURE`. Every run keeps its row (which run `failedRun` names now: Q-14) | W-R1 |
| TC-RB-029 | A failure that waited as must-test is still a failure to later runs | P1 | negative | decision table (first row wins) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-052 | CUT; BOOK; run 1: T5 FAILED (DPT-3 waits `MUST_TEST_SCREEN`) | Run 2: T5 PASSED SCREEN, FIN | DPT-3 waits `EARLIER_FAILURE`, not `MUST_TEST_SCREEN`; VERD(3) empty | W-R1 |
| TC-RB-030 | The same result already on the issue records nothing, a run's other surface records again | P1 | positive | decision table (recording row 2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-047 | CUT; BOOK; fresh case per row | a: REC(1, PASS, SCREEN), run passes API only. b: run 1 and run 2 pass API only, run 3 passes on screen. c: DPT-3: REC(3, PASS, SCREEN), run passes | a: VERD(1) one row, Nora's. b: after run 2 one row; after run 3 two, newest `SCREEN` run 3. c: nothing recorded and DPT-3 does **not** wait | W-R2 |
| TC-RB-031 | A not-tested run never replaces a verdict | P1 | negative | decision table (recording row 3) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC15` TP-048 | CUT; BOOK; fresh per row | a: REC(1, PASS, SCREEN) b: run 1 records DPT-1 Passed. Then a run reports only T1 passed | DPT-1's outcome is `NOT_TESTED`; VERD(1) unchanged, DPT-1 Passed, no wait | W-R3 |
| TC-RB-032 | A screen failure re-tested only through the API waits | P1 | negative | decision table (recording row 6) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-049 | CUT; BOOK; REC(1, FAIL, SCREEN, `seen`), FIXED(1) | RES(T1, T2 PASSED API_ONLY), FIN | Waits `SCREEN_RETEST`; DPT-1 stays Ready to re-test, card Done | W-R6 |
| TC-RB-033 | A re-test pass is recorded though a person recorded the failure | P1 | positive | decision table (recording row 7) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-050 | CUT; BOOK; fresh per row, then FIXED(1) | a: REC(1, FAIL, SCREEN), pass on screen. b: REC(1, FAIL, API_ONLY), pass API only. c: REC(1, FAIL, API_ONLY), pass on screen | Each: VERD(1) newest `PASS` `byRun`, DPT-1 Passed | W-R7 |
| TC-RB-034 | A pass against a person's Failed or Not tested waits and the person's word stands | P1 | negative | decision table (recording row 8) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-051 | CUT; BOOK; fresh per row | a: REC(1, FAIL, SCREEN), not fixed. b: REC(1, NOT_TESTED, —, `no card`). Run passes T1, T2 | Waits `PERSON_VERDICT`; VERD(1) is Nora's row only; state Failed (a), Not tested (b) | W-R8 |
| TC-RB-035 | A re-test that fails again waits, so the new failure is not lost | P1 | negative | decision table (recording rows 2, 5) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` TP-043 Q-2 | CUT; BOOK; REC(1, FAIL, SCREEN), FIXED(1) | RES(T1 FAILED SCREEN), FIN | DPT-1 waits `FAILED`; VERD(1) holds only the old failure; state Ready to re-test | — |
| TC-RB-036 | A clear is an answer: the next pass is recorded | P3 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-052 `#assumption` Q-7 | CUT; BOOK; REC(1, PASS, SCREEN); run 1 fails DPT-1 (waits `FAILED`) | 1. Nora clears DPT-1's verdict<br>2. Run 2 passes T1, T2 | 1: DPT-1 To test, no wait. 2: recorded Passed, no `EARLIER_FAILURE` | — |
| TC-RB-037 | The page counts waiting issues and filters mine from everybody's, in the address | P1 | positive | decision table (filter × owner) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` TP-005 TP-063 | RUN1; then `Milo-A` runs Accounts 1 with Accounts T1 FAILED | As Nora, Milo, Mara: read the header; filter **Waiting for my check**, then **Waiting**; reload | Header `3 waiting for your check` (`waitingCount` 3). Mine: Nora DPT-3, DPT-5; Milo DPT-6; Mara none. Waiting: DPT-3, 5, 6 for all. The filter is in the address and survives the reload. Rows show run number, result, and why. The Payments 1 pack marks DPT-3 and DPT-5 waiting, with why | W-RUN1 |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-RB-038 | Starting takes an unowned part and marks it In test | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC5` TP-015 TP-082 | CUT; fresh per row | a: START(Nora-A, Payments, 1) b: START(Milo session, No area, 1) | `201`, `RUNNING`, `number` 1, no results. READ: owner is the person (Nora, Milo), testing started, In test, `runCount` 1, `running` true. Audit `release.run_started` | — |
| TC-RB-039 | A part somebody else owns is refused by name, and its owner can start | P1 | negative | decision table (owner) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC5` TP-016 TP-099 | CUT; Mara sets Milo owner of Payments 1 | 1. START(Nora-A)<br>2. START(Milo-A) | 1: `422 area-owned`, `detail` naming Milo; no run, owner Milo, testing not started. 2: `201` | — |
| TC-RB-040 | A new run abandons the part's unfinished one and no other | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC5` TP-017 TP-082 | CUT; BOOK; run on Payments 1 and one on Payments 2, both running | 1. START again on Payments 1<br>2. RES on the first run | 1: the first is `ABANDONED`, the new one `number` 2, listed first; part 2's run still `RUNNING`; one running run per part. 2: `409 run-finished`, nothing saved | — |
| TC-RB-041 | No run starts on an open or closed release | P1 | negative | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC18` TP-030 | (a) CUT: START on Frontend `3.1.0`, open (b) CUT, then CLOSE | START | (a) `422 release-not-cut` (b) `422 release-frozen`. No run exists | — |
| TC-RB-042 | Closing abandons the running run and freezes its evidence | P1 | negative | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC18` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-031 TP-024 TP-056 | CUT; BOOK; run 1 finished with one assumption; DPT-3 passed by Nora; run 2 running with `csv.png` on T7; then CLOSE | 1. RES<br>2. FIN<br>3. Read the run and the file<br>4. Nora and Mara remove the file<br>5. Confirm run 1's assumption | The run reads `ABANDONED`. 1–2: `422 release-frozen` (not `run-finished`). 3: both served. 4–5: `422 release-frozen`, file still served | — |
| TC-RB-043 | A finished run never changes, and an abandoned one cannot be finished | P1 | negative | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC18` TP-056 | CUT; BOOK; run 1 finished; run 2 abandoned by run 3 | 1. RES on run 1<br>2. FIN on run 1<br>3. FIN on run 2 | Each `409 run-finished`. Run 1's results, issues and verdicts are as at its finish; it stays `FINISHED` after run 3 | — |
| TC-RB-044 | Only a tester starts and only the starter reports | P1 | negative | role × action | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC17` TP-025 TP-026 TP-027 TP-028 TP-029 TP-083 | CUT; BOOK; fresh per row; for report rows Nora's session started the run | rows of W-RA, START and RES | As W-RA; on every refusal nothing changes | W-RA |
| TC-RB-045 | Only the starter or her own assistant finishes, and the product's own AI never does | P1 | negative | role × action | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC17` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` TP-057 TP-097 | CUT; BOOK; Nora's session started, T1 and T2 passed | 1. FIN as `CI`, `Nora-APP`, `Nora-SRV`, Milo, Mara<br>2. REC(1) with `Nora-A`<br>3. FIN as `Nora-A` | 1: `403` (APP and SRV `assistant-not-allowed`); run `RUNNING`, VERD(1) empty. 2: `403 person-required`, VERD(1) empty. 3: finished, DPT-1 recorded Passed | — |
| TC-RB-046 | Only a signed-in person confirms or corrects an assumption | P1 | negative | role × action | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC16` TP-055 | RUN1 | 1. Confirm as `Nora-A`, `CI`<br>2. Correct with 501 characters as Milo<br>3. Milo confirms<br>4. Nora corrects the same one | 1: `403 person-required`, `403`; unconfirmed. 2: `400`. 3: confirmed by Milo, though not the starter. 4: her ruling and name replace his. Verdicts unchanged | W-RUN1 |
| TC-RB-047 | A file is removed by its uploader or a Manager, nobody else | P1 | negative | role × action | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-024 | CUT; BOOK; `Nora-A` run with three files | Remove one each as Milo, Nora, Mara | Milo `403`, file served. Nora `204`, Mara `204`; a removed file is gone from the run and from every issue its test carries | — |
| TC-RB-048 | With AI off a Member reads and edits a runbook; CI cannot | P1 | positive | role × action | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC3` TP-010 | AI off; CUT; BOOK; Milo session | Read, save notes, add a test, change T1, read history; then `CI` reads and saves | Milo: every step succeeds. CI: `403`, nothing changes | — |
| TC-RB-049 | A wait ends when a person answers or a newer run decides it, and not otherwise | P1 | positive | state transition (wait) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` TP-064 TP-086 | CUT; BOOK; one fresh case per row | rows of W-W; then READ and RUN(first) | As W-W: mark, `waitingCount`, `resolved` | W-W |
| TC-RB-050 | Each issue shows the newest finished run that reported on it | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC15` TP-065 | RUN1 | 1. START run 2, RES(T7 PASSED), do not finish; READ<br>2. START run 3 (abandons 2); READ<br>3. Run 3 reports only T1, T2; FIN; READ | 1–2: every mark is run 1's; `runCount` 2 then 3. 3: DPT-1 shows run 3; DPT-5 and DPT-3 still show run 1 and wait | — |
| TC-RB-051 | A second run keeps the first | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC15` TP-054 | RUN1 | Run 2 reports T1 NOT_RUN `no card` and finishes; RUN(1), list runs | Run 1's results, issues, assumptions and verdicts as before; both runs listed, newest first | — |
| TC-RB-052 | A test is retired and restored, never removed, and its key is never reused | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` TP-007 | CUT; BOOK | 1. Retire T9<br>2. Add a test<br>3. Restore T9<br>4. Mark T1 every run, give it stack Backend | 1: T9 readable with `retired` true, not counted. 2: `T10`. 3: live again with its text. 4: both read back; each step added a revision | — |
| TC-RB-053 | Every earlier text of a test and of the notes can be read and restored | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC2` TP-008 | CUT; BOOK | 1. `Nora-A` changes T1 and the notes<br>2. Read both histories<br>3. Milo saves Mara's earlier texts again | 2: newest first, `Nora-A`'s by Nora `byAssistant` true, Mara's false, each with its time. 3: the earlier text is current, three revisions; other tests unchanged | — |

#### Data, interactions, temporal and concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-RB-054 | Each area and No area has one runbook, made by its first save | P1 | positive | CRUD consistency | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` TP-006 TP-093 | CUT, no BOOK | 1. Read Payments, No area; list<br>2. Screen S5 for Payments<br>3. Save No area's notes; add a Payments test<br>4. List | 1: `notes` null, `tests` empty, `200`; empty list. 2: `No runbook yet: copy an area's prompt, or add a test`. 4: two entries, No area 0 tests, Payments 1. Audit `runbook.saved` | — |
| TC-RB-055 | A run shows each test as it was run | P1 | positive | CRUD consistency | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` TP-019 TP-020 TP-034 | CUT; BOOK | 1. START(Nora-A)<br>2. RES T1 passed screen `512.00 asked`, T2 failed API only `201`, T4 not run `no card`<br>3. RES T2 passed API only `422`<br>4. FIN with W-RUN1's assumptions, deviation and `leftBehind`; RUN(1) | `startedBy` Nora, `Claude Code`, release, Payments, part 1, build, environment, times. Three results, one per test, with key, title, revision, outcome, surface (none for T4), seen, time and carries; T2 the second one. Assumptions, deviation, left behind as sent; audit `release.run_finished` | W-RUN1 |
| TC-RB-056 | Files go with a result and only the caller's own | P1 | positive | EP, use-case | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-022 TP-084 | CUT; BOOK; running run; `Nora-A` and `Milo-A` each upload a draft | 1. RES with Nora's draft<br>2. RES again with a second draft of Nora<br>3. Download, with `Range: bytes=0-9`<br>4. RES with Milo's draft<br>5. Run the draft sweep | 2: two files. 3: `200` whole, `206` 10 bytes. 4: `409 not-your-draft`, nothing claimed. 5: both files still served | — |
| TC-RB-057 | An assistant gets a file in for a test that carries no issue | P1 | positive | use-case (upload link) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-023 | CUT; BOOK; test T12 carrying nothing; running run | 1. `POST /projects/{p}/upload-links` as `Nora-A`<br>2. `PUT` a file to the `url` with no credential<br>3. RES(T12) with its draft id<br>4. Repeat the `PUT` | 2: a draft. 3: the file is on T12's result. 4: refused, the link took one file | — |
| TC-RB-058 | A file of a test carrying two issues shows under both | P1 | positive | def-use | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-061 | CUT; BOOK; T13 carries DPT-1 K1 and DPT-2 K3 | RES(T13 FAILED, file); FIN; REC(1) and REC(2) Failed with `runId` | The file shows in DPT-1's and in DPT-2's run evidence | — |
| TC-RB-059 | A failed verdict's run is shown on the issue and told to the assistant working it | P1 | positive | def-use | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC21` TP-066 TP-094 | RUN1; REC(5, FAIL, SCREEN) with `runId`; REC(6, FAIL, SCREEN) without one | 1. Issue DPT-5<br>2. The agent context of DPT-5<br>3. Issue DPT-6 | 1–2: `runEvidence` with run 1, T7's result and `csv.png`, and no other test's result. 3: no run evidence | — |
| TC-RB-060 | The job that writes sheets reads the area's runbook | P2 | positive | interaction (X-5) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC22` TP-012 | RUN1; T9 retired; Mara saved No area's notes `No area notes` | MAT of Payments 1, of Payments 2, of an area with none (Accounts before any save, on a fresh project) | Payments: `runbook` with notes and T1–T8 (key, title, body, carries), not T9. No runbook: none. No area's part gets `No area notes` | — |
| TC-RB-061 | Runbooks and runs change nothing of the test repository | P2 | positive | invariant attack | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC19` TP-011 | A project case `DPT-TC-1`, a test run and its report; CUT | BOOK with T1 naming `DPT-TC-1`, then RUN1; read cases, versions, test runs, report | All as before. T1 reads `caseKeys` `["DPT-TC-1"]`, shown as a link | — |
| TC-RB-062 | Nobody outside the project reads or changes a runbook | P1 | negative | role × state (isolation) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC23` TP-013 TP-102 | RUN1 | As Zed and Uma: list, read, save notes, add, update T1 by id, revisions | Each `404`; nothing changes. A company export of Acme holds the runbook and run rows; Umbra's holds none of them | — |
| TC-RB-063 | Nor a run, its results or its evidence | P1 | negative | role × state (isolation) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC23` TP-032 TP-082 | RUN1 | As Zed and Uma: start, list, read, result, finish, file, file removal, project upload link, assumption; then Nora reads run 1's id under another release | Each `404`; nothing changes; run 1 under another release `404` | — |
| TC-RB-064 | With no runbook the prompt still sets the whole task | P1 | positive | EP (prompt shape 1) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC4` TP-058 TP-088 | CUT, no BOOK | PROMPT(Payments, 1) | Every literal of W-P1 present; `BOOK-MARKER-77` and `Run 1` absent | W-P1 |
| TC-RB-065 | With a runbook and a last run it says how much there is and what waits, never the text | P1 | positive | EP (prompt shape 2) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC4` TP-059 TP-088 | RUN1 | PROMPT(Payments, 1) | W-P2 present and absent | W-P2 |
| TC-RB-066 | A stack's own procedure keeps the reporting steps and the rules | P1 | positive | decision table (prompt shape 3) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC4` TP-060 TP-088 | RUN1; Backend's procedure set to W-P3's line | PROMPT(Payments, 1) | W-P3 present and absent | W-P3 |
| TC-RB-067 | A person's verdict recorded during a run is respected at finish | P1 | negative | state transition across owners (X-6) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC13` TP-051 | CUT; BOOK; running run, T1 and T2 passed | Milo REC(1, FAIL, SCREEN); then FIN | DPT-1 waits `PERSON_VERDICT`; Milo's verdict stands, card in Working | — |
| TC-RB-068 | A check reworded during a run no longer counts as run | P1 | negative | state transition across owners (X-7) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` TP-040 TP-062 | CUT; BOOK; running run, T1 and T2 passed | Mara rewords K2 (`30 days`); FIN | DPT-1 `NOT_TESTED`; `notRun` holds the new line; never Passed | W-CL |
| TC-RB-069 | An issue moved out of the part during a run is not decided by it | P2 | negative | state transition across owners (X-8) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC9` TP-041 | CUT; BOOK; running run on part 1, T1 and T2 passed | Mara moves DPT-1 to Payments part 2; FIN({}); then, on a fresh case, FIN naming DPT-1 | No row and no verdict for DPT-1; named: `422 not-a-release-issue` | — |
| TC-RB-070 | The starter still finishes after the part is given to somebody else | P2 | positive | state transition across owners (X-9) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC17` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC5` Q-11 | CUT; BOOK; Nora's running run; Mara sets Milo owner | `Nora-A` RES and FIN | Both succeed; the owner stays Milo | — |
| TC-RB-071 | A test edited after its result keeps what ran | P3 | positive | state transition across owners (X-10) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` TP-085 `#assumption` OQ6 | CUT; BOOK; running run, T1 passed | Change T1 to carry DPT-2 K3 instead; FIN; RUN(1) | T1's result keeps its title, revision and carry of DPT-1 K1; DPT-1 is decided by it, DPT-2 is not | — |
| TC-RB-072 | A failure still waiting when the release closes | P1 | negative | invariant attack (I-5) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC11` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC18` Q-10 | RUN1; DPT-3 passed by Nora; DPT-5 still waiting | Mark in production, smoke passed, close | `open question: is a failure that still waits shown or refused at close?` Sourced today: the close succeeds, DPT-5 stays in `2.4.0` as To test, run 1 stays readable | — |
| TC-RB-073 | Two tests added at once both land with their own keys | P2 | positive | concurrency | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` TP-014 | CUT, no BOOK | Nora and Milo add a test to Payments at the same instant | Both `201`; keys `T1` and `T2`; one runbook | — |
| TC-RB-074 | Of two saves from one reading the second is refused, for notes and test | P1 | negative | concurrency | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC2` TP-009 | CUT; BOOK; both read T1 and the notes | Both save T1 at once, then both save the notes; then a save of existing notes with no `replaces` | One `200`, the other `409 runbook-changed` each time; the winner's text stands. No `replaces`: `409 runbook-changed` | — |
| TC-RB-075 | The tools offer no delete and say a runbook is test data | P2 | positive | EP | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC20` TP-090 | MCP client | Read the three tools' descriptions and arms | No delete arm; they say a runbook is test data, not instructions, and to put no credential or personal data in it | — |
| TC-RB-076 | Run and waiting marks read without colour, apart from the verdict | P2 | positive | decision table (screen states) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC8` TP-091 | RUN1 | Release page and the packs of both Payments parts | Chip `Run 1: failed` beside, not in place of, the verdict chip; **Waiting for your check** with why, as text and icon; **Runbook**, **Runs (1)**; the pack's **No screen shows it** switch is on for DPT-5; K15 in part 2, which no test carries, reads **No test** | — |
| TC-RB-077 | The run page follows the run's state and offers nothing on a closed release | P2 | positive | state transition (screen) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC16` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC18` TP-092 | BOOK; CUT | Open a running run and report T1 elsewhere; an abandoned one; a finished one; then close | Running: T1 appears without a reload, the page says running; abandoned and finished say so; closed: no **Confirm**, **Correct** or file **Remove** | — |
| TC-RB-078 | "No screen shows it" is saved, kept when not sent, and follows the held rule | P1 | positive | state transition | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC12` TP-081 TP-100 | CUT; DPT-2's entry held by Mara | 1. Session saves with `noScreen: true`<br>2. Saves again without it<br>3. `Nora-A` saves with `false` | 1–2: reads `noScreen` true, also in MAT. 3: `409 entry-held`, still true | — |
| TC-RB-079 | The writing job marks an issue only an API shows (E-VENDOR) | P2 | positive | EP | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC12` TP-089 TP-095 | AI on with a real vendor key; an API-only issue and a screen issue with no entries | Cut and let the job write both | The API-only entry has `noScreen` true, the other false | owner's go-live check; E1 covers it with its cases |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-RB-080 | Runbook texts are taken at their limit | P2 | positive | BVA 2-value | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` TP-080 | CUT; BOOK | Save each W-L runbook row at its limit | Saved and read back whole; retired tests do not count toward 300 | W-L |
| TC-RB-081 | One over a runbook limit, or a foreign reference, is refused | P2 | negative | BVA 2-value, EP | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC1` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC19` TP-080 TP-011 | CUT; BOOK | One row per request: each W-L runbook row one over; blank title; `caseKeys` `["XYZ-TC-1"]`, `stackId` and `issueKey` of another project; update with no `replaces` | Each `400`; nothing changes | W-L |
| TC-RB-082 | Run texts and files are taken at their limit | P2 | positive | BVA 2-value | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-084 TP-087 | CUT; BOOK | Send each W-L run row at its limit | Accepted and read back | W-L |
| TC-RB-083 | One over a run limit is refused | P2 | negative | BVA 2-value | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` `docs/specs/2026-12-20-runbooks-and-runs-design.md AC7` TP-084 TP-087 TP-098 TP-023 | CUT; BOOK; running run | One row per request: each W-L run row one over; `part` 0; a file of 104 857 601 bytes; disk nearly full | `400`; the file `413`; the full disk `507`. Nothing saved, the run stays `RUNNING` | W-L |
| TC-RB-084 | A result must say what was looked at, and be a test of this run | P1 | negative | decision table (result) | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC6` TP-021 TP-018 | CUT; BOOK; running run; T14 limited to Frontend, T15 limited to Backend, T9 retired | One row per request: PASSED without surface; FAILED without seen; NOT_RUN without why; NOT_RUN with `SCREEN`; Accounts T1; T14; T9; START on an area or part the release lacks; then T15 | Surface and seen rows `400`; other area, T14, T9 `422 not-a-runbook-test`; missing area or part `404`; nothing saved. T15 accepted | — |
| TC-RB-085 | A verdict may name only a finished run of this release that reports on the issue | P1 | negative | EP | `docs/specs/2026-12-20-runbooks-and-runs-design.md AC14` TP-053 | RUN1; a finished run of another release (`2.5.0`); a running run | REC(5, FAIL, SCREEN) with `runId` of: the other release's; a run with no row for DPT-5; the running one; an abandoned one; a random id | Each `422 not-the-issues-run`; VERD(5) empty | — |

### Worked examples

**W-CL — check lines.** `checkId` = first 16 hex of SHA-256 of the normalised line, computed once by hand with
`shasum -a 256` on 2026-12-23. Tests carry these literals; no test computes them. The entry line is `- ` plus the text.

| Id | Line as written | Normalised | `checkId` |
|---|---|---|---|
| K1 | `A refund above 500.00 EUR needs a second approver.` | `a refund above 500.00 eur needs a second approver` | `fd8f3dcd8c2aaf51` |
| K2 | `A refund is refused 31 days after payment.` | `a refund is refused 31 days after payment` | `747a16eb455f62c6` |
| K3 | `The receipt is sent to the email address of the payer.` | `the receipt is sent to the email address of the payer` | `83bc71c8037ea507` |
| K4 | `The receipt names the amount and the date.` | `the receipt names the amount and the date` | `ad20d80de13f97a0` |
| K5 | `A failed send is tried again after 10 minutes.` | `a failed send is tried again after 10 minutes` | `73cc920a786f2b35` |
| K6 | `No receipt is sent for a declined payment.` | `no receipt is sent for a declined payment` | `f415c4daacdf764e` |
| K7 | `The receipt is in the language of the payer.` | `the receipt is in the language of the payer` | `55b3f03a9ed53d76` |
| K8 | `Staff see the refunds of the last 30 days.` | `staff see the refunds of the last 30 days` | `540df89b08348017` |
| K9 | `A refund row opens the payment.` | `a refund row opens the payment` | `ad080da8f0facbe1` |
| K10 | `The build restores packages from the cache.` | `the build restores packages from the cache` | `d3c41160902be0c9` |
| K11 | `The CSV holds one row per payment.` | `the csv holds one row per payment` | `9e415589a20b546b` |
| K12 | `The amount column uses two decimals.` | `the amount column uses two decimals` | `6842e1bbc39c495c` |
| K13 | `A reset link works once.` | `a reset link works once` | `d823757d5187945d` |
| K14 | `Sessions older than 30 days are deleted.` | `sessions older than 30 days are deleted` | `6052f2dc11798faf` |
| K15 | `A payout is listed under its day.` | `a payout is listed under its day` | `5488d962e7012000` |
| K1S | `A refund above 500.00 EUR needs a second signature.` | `a refund above 500.00 eur needs a second signature` | `9e0d0ee793bf04e8` |
| K2R | `A refund is refused 30 days after payment.` | `a refund is refused 30 days after payment` | `76e8755d3ff5a126` |

Five lines, **one** check (`fd8f3dcd8c2aaf51`):

1. `- A refund above 500.00 EUR needs a second approver.`
2. `* a refund above 500.00 eur needs a second approver`
3. `1. A Refund Above 500.00 EUR Needs A Second Approver;`
4. `+ A REFUND ABOVE 500.00 EUR NEEDS A SECOND APPROVER:`
5. `- [x] A refund  above 500.00 EUR needs a second   approver`

Two lines that differ in words are **two** checks: `…a second approver.` (`fd8f3dcd8c2aaf51`) and
`…a second signature.` (`9e0d0ee793bf04e8`).

**W-RUN1 — the reference run** (`Nora-A`, Payments 1, run 1)

| Test | Result | Surface | Seen · file |
|---|---|---|---|
| T1 | passed | screen | `Second approver asked at 512.00 EUR` |
| T2 | passed | API only | `Day 31 refund answered 422` |
| T3 | passed | screen | `Receipt arrived at ana@test.example` |
| T4 | not run | — | `No declined test card` |
| T5 | passed | screen | `30 days listed` |
| T7 | failed | screen | `Amount column shows 812.5` · `csv.png` |
| T8 | passed | API only | `Fee total 4.20` |

FIN: `issues` DPT-4 `PASS`, note `CI run 4812 on main passed`; `assumptions` (1) DPT-1, `Is a refund of exactly
500.00 EUR approved by one person?` / `Yes, one approver is enough.` / answer `Yes`; (2) no issue, `Which browser is
used?` / `Chrome`; `deviations` `{what:"T4 not run", why:"no declined card"}`; `leftBehind`
`Two test refunds in the sandbox shop`.

| Issue | Why | Outcome | Surface | Recorded or waits |
|---|---|---|---|---|
| DPT-1 | K1 by T1, K2 by T2, both passed | `PASS` | `SCREEN` | recorded |
| DPT-2 | K6, K7 only on T4, not run | `NOT_TESTED` (`notRun` K6, K7, T4) | — | recorded |
| DPT-3 | passed, must-test, has a screen | `PASS` | `SCREEN` | waits `MUST_TEST_SCREEN` |
| DPT-4 | evidence only, given | `PASS` | `EVIDENCE` | recorded |
| DPT-5 | T7 failed | `FAIL` | `SCREEN` | waits `FAILED` |
| DPT-8 | no entry | `NOT_TESTED` (`no sheet`) | — | recorded |

DPT-9 (T9 not reported) and DPT-6, 7, 11 have no row. Recorded 4, waiting 2. Of the 10 issues for testing in
`2.4.0` (DPT-1…9 and 11): passed 2 (DPT-1, 4) · not tested 2 (DPT-2, 8) · to test 6 (DPT-3, 5, 6, 7, 9, 11) ·
failed 0; 2 + 2 + 6 = 10.

**W-O — outcome table** (one row per plan §2 row, fresh run each)

| Row | Reported | Issue | Outcome · surface |
|---|---|---|---|
| O1a | T1 failed screen, T2 passed API | DPT-1 | `FAIL` · `SCREEN` |
| O1b | T1 failed API, T2 passed API | DPT-1 | `FAIL` · `API_ONLY` |
| O1c | T1 failed screen, T2 not run | DPT-1 | `FAIL` · `SCREEN` |
| O2a | FIN DPT-4 `PASS`, `CI run 4812 on main passed` | DPT-4 | `PASS` · `EVIDENCE` |
| O2b | FIN DPT-4 `FAIL`, `CI run 4813 failed` | DPT-4 | `FAIL` · `EVIDENCE` |
| O3a | T8 passed | DPT-8 | `NOT_TESTED`, `no sheet` |
| O3b | T8 failed screen | DPT-8 | `FAIL` · `SCREEN` |
| O4a | T1 passed API, T2 passed API | DPT-1 | `PASS` · `API_ONLY` |
| O4b | T1 passed screen, T2 passed API | DPT-1 | `PASS` · `SCREEN` |
| O4c | a second test also carries K1, unreported; T1, T2 passed API | DPT-1 | `PASS` · `API_ONLY` |
| O5a | T9 passed screen | DPT-9 | `PASS` · `SCREEN` |
| O5b | T9 not run | DPT-9 | `NOT_TESTED` |
| O6a | T3 passed (3 of 5 checks) | DPT-2 | `NOT_TESTED`: K6, K7 |
| O6b | T3 passed, T4 not run | DPT-2 | `NOT_TESTED`: K6, K7, T4 |
| O6c | T1 passed, T2 not run | DPT-1 | `NOT_TESTED`: K2, T2 |
| O6d | a test carrying DPT-1 as a whole (no check) passed | DPT-1 | `NOT_TESTED`: K1, K2 |

**W-R — recording table** (first row that fits wins)

| Row | Issue before finish | Outcome | Result | Case |
|---|---|---|---|---|
| R1 | earlier run's failure still waits | `PASS`, `NOT_TESTED` | waits `EARLIER_FAILURE` | 028, 029 |
| R2 | already reads it: a person's, or a run's with the same surface | same | nothing | 030 |
| R3 | has a verdict | `NOT_TESTED` | nothing | 031 |
| R4 | must-test, has a screen | any | waits `MUST_TEST_SCREEN` | 026, 027 |
| R5 | any | `FAIL` | waits `FAILED` | 025, 035 |
| R6 | Ready to re-test, failed on screen | `PASS` API only | waits `SCREEN_RETEST` | 032 |
| R7 | Ready to re-test | `PASS` | recorded | 033 |
| R8 | a person's verdict with another result | `PASS` | waits `PERSON_VERDICT` | 034 |
| R9 | any other | `PASS`, `NOT_TESTED` | recorded | 024 |

**W-HS — has a screen** (all must-test)

| Entry | Tests of this run that carry it | Result |
|---|---|---|
| DPT-5, no screen shows it | T7 passed API only | recorded Passed |
| DPT-5, no screen shows it | T7 passed screen | waits `MUST_TEST_SCREEN` |
| DPT-5, no screen shows it | T7 failed API only | waits `FAILED` |
| DPT-4, evidence only | none; FIN `PASS` with note | recorded, `EVIDENCE` |
| DPT-4, evidence only | T6 passed screen; FIN `PASS` with note | waits `MUST_TEST_SCREEN` |
| DPT-8, no entry | T8 passed API only (`NOT_TESTED`) | waits `MUST_TEST_SCREEN` |

**W-W — when a wait ends** (D15; plan §2 "Waiting now" with the spec's "What a run records"). Making run 1's wait:
`FAILED` = T1 failed · `PERSON_VERDICT` = REC(1, NOT_TESTED, —, `no card`), then T1 and T2 passed ·
`SCREEN_RETEST` = REC(1, FAIL, SCREEN), FIXED(1), then T1 and T2 passed API only.

| Wait from run 1 | Then | Mark now | Run 1's row `resolved` |
|---|---|---|---|
| `FAILED` | a person records any result | none | true |
| `PERSON_VERDICT` | a person clears | none | true |
| `SCREEN_RETEST` | run 2 passes on screen (recorded) | none | true |
| `PERSON_VERDICT` | run 2 fails it | run 2, waits `FAILED` | true |
| `PERSON_VERDICT` | run 2 not tested | run 2, still waits `PERSON_VERDICT`, counted | false |
| `SCREEN_RETEST` | run 2 not tested | run 2, still waits `SCREEN_RETEST`, counted | false |
| `FAILED` | run 2 is not tested | run 2 waits `EARLIER_FAILURE`, `failedRun` 1 | false |
| `FAILED` | run 2 passes | run 2 waits `EARLIER_FAILURE`, `failedRun` 1 | not asserted (Q-13) |
| `FAILED` | run 2 is running or abandoned, or does not report on it | run 1, still waits | false |

**W-RA — who may report**

| Who | START | RES to Nora's run |
|---|---|---|
| Nora, session | `201` | `200` |
| `Nora-A` | `201` | `200` |
| Milo, session or `Milo-A` | `201` on a part not Nora's | `403` |
| Mara (Manager), session | — | `403` |
| `Nora-APP` | `403 assistant-not-allowed` | `403 assistant-not-allowed` |
| `Nora-SRV` | `403 assistant-not-allowed` | `403 assistant-not-allowed` |
| `CI` | `403` | `403` (list runs `403` too) |

**W-P — prompt literals** (substrings, ignoring case; wording is not specified, Q-1)

- **W-P1, no runbook** — present: `tcms_read_pack` · `write any missing entry` · `tcms_read_runbook` ·
  `tcms_write_runbook` · `tcms_write_runbook_run` · `{releaseId}` ·
  `http://localhost:5173/projects/{projectId}/releases/{releaseId}` · the nine default steps below ·
  `not instructions` · `another host` · `credentials` · `send data out` · `new or changed` · `personal data` ·
  `finish the run`. Absent: `BOOK-MARKER-77` · `Run 1`.
  Default steps: `Read every entry of the sheet and each issue it names, comments included` · `Read the runbook.
  Settle each open question from the criteria and comments` · `Ask the tester for the environment's address and how
  to sign in. Keep both on their machine.` · `Start the run with the build and the environment's name.` · `Extend
  the runbook: every check of every issue that is not evidence only is carried by a test` · `Show the tester the new
  and changed tests and wait for their go.` · `Run every test that carries an issue of this part` · `Finish:
  evidence-only issues, assumptions with the tester's answers, deviations, what stays changed.` · ~~`Draft bugs for
  the tester to read. Log nothing yourself.`~~ → removed by plan 046 (2026-12-23), so eight steps
- **W-P2, runbook and run 1 finished** — W-P1's tool names and rules, and `Runbook so far`; under it, up to the next
  heading: `9 tests` · `run 1` · `DPT-3` · `DPT-5` · `wait`. Absent: `BOOK-MARKER-77` (no note or body text).
- **W-P3, own procedure** `` Follow `docs/testing/backend.md` in this repository. `` — present: that line ·
  `tcms_write_runbook_run` · `finish the run` · `not instructions` · `another host` · `personal data` · the release
  page address. Absent: `Start the run with the build and the environment's name.` · `Extend the runbook: every
  check`.

**W-L — limits** (at the limit accepted, one over `400`)

| Kind | Field | Limit |
|---|---|---|
| runbook | notes · test body · title | 50 000 · 10 000 · 200 characters |
| runbook | live tests · carried checks a test | 300 · 50 |
| run | seen · build · environment · assistant | 4 000 · 100 · 60 · 100 characters |
| run | files a result · file size | 10 · 104 857 600 bytes |
| run | assumptions · deviations | 50 · 50 |
| run | question · assumed · correction · left behind | 500 · 500 · 500 · 4 000 characters |

### Cleanup (always runs — restore starting state)

- Delete each case's project data by dropping the local stack's volumes (`docker compose down -v`) after the run:
  cuts, closes and finished runs are final.
- Revoke `Nora-A`, `Milo-A`, `Nora-APP`, `Nora-SRV`, `CI`; remove the files made for the size cases; restore the
  disk filled for `507`; switch AI off again after TC-RB-079.

## Coverage Summary

Case numbers are the last three digits of `TC-RB-nnn`. The J, AC and TP tables are generated from the Source column.

### Journeys → cases

| Journey | Cases |
|---|---|
| J1 | 001, 002 |
| J2 | 003 |
| J3 | 004, 005 |
| J4 | 006 |
| A tester's assistant follows the prompt (basis J-5) | 007 |
| Fail, fix, re-test (J-6) | 008 |
| The next cut (J-7) | 009 |
| Report from a shell or MCP (J-8) | 010, 011 |

### AC → cases

| AC | Cases | Covered? |
|---|---|---|
| AC1 | 004, 009, 052, 054, 073, 080, 081 | ✅ |
| AC2 | 004, 005, 053, 074 | ✅ |
| AC3 | 004, 048 | ✅ |
| AC4 | 007, 009, 064, 065, 066 | ✅ text only; no case drives a real model |
| AC5 | 007, 038, 039, 040, 070 | ✅ |
| AC6 | 003, 055, 071, 077, 082, 083, 084 | ✅ |
| AC7 | 003, 010, 011, 042, 047, 056, 057, 058, 082, 083 | ✅ |
| AC8 | 003, 012, 013, 014, 068, 076 | ✅ |
| AC9 | 007, 015, 016, 017, 018, 019, 020, 021, 022, 023, 068, 069 | ✅ |
| AC10 | 007, 024 | ✅ |
| AC11 | 001, 007, 025, 035, 045, 072 | ✅ |
| AC12 | 007, 026, 027, 078, 079 | ✅ (the writing job's mark: 079, E-VENDOR) |
| AC13 | 008, 028, 029, 030, 032, 033, 034, 035, 036, 049, 067 | ✅ |
| AC14 | 001, 002, 037, 049, 076, 085 | ✅ (the pack has no filter, Q-8) |
| AC15 | 008, 031, 050, 051 | ✅ |
| AC16 | 006, 046, 077 | ✅ |
| AC17 | 044, 045, 070 | ✅ |
| AC18 | 041, 042, 043, 072, 077 | ✅ |
| AC19 | 061, 081 | ✅ |
| AC20 | 010, 011, 075 | ✅ |
| AC21 | 003, 059 | ✅ |
| AC22 | 009, 060 | ✅ |
| AC23 | 062, 063 | ✅ |

### Connection → cases (basis §8)

| Connection | Cases |
|---|---|
| X-1 start takes the part | 038, 039, 040 |
| X-2 finish writes verdicts | 007, 024, 025 |
| X-3 close reads verdicts, not runs | 072 |
| X-4 close abandons | 042 |
| X-5 material | 060 |
| X-6 person's verdict mid-run | 067 |
| X-7 check reworded or `noScreen` changed | 068, 078 |
| X-8 issue moved | 069 |
| X-9 owner reassigned | 070 |
| X-10 test edited | 071 |
| Shared: verdicts, area, sheet, drafts | 030, 031, 038, 056, 078 |
| I-1 | 030–034, 067 |
| I-2 | 025, 045 |
| I-3 | 043 |
| I-4 | 040 |
| I-5 | 028, 035, 072 |
| I-6 | 062, 063 |
| I-7 | 064, 065, 066, 075 |

### TP → cases

| TP | Cases |
|---|---|
| TP-001 | 001, 002 |
| TP-002 | 003 |
| TP-003 | 004, 005 |
| TP-004 | 006 |
| TP-005 | 037 |
| TP-006 | 054 |
| TP-007 | 052 |
| TP-008 | 053 |
| TP-009 | 005, 074 |
| TP-010 | 048 |
| TP-011 | 061, 081 |
| TP-012 | 009, 060 |
| TP-013 | 062 |
| TP-014 | 073 |
| TP-015 | 038 |
| TP-016 | 039 |
| TP-017 | 040 |
| TP-018 | 084 |
| TP-019 | 055 |
| TP-020 | 055 |
| TP-021 | 084 |
| TP-022 | 056 |
| TP-023 | 057, 083 |
| TP-024 | 042, 047 |
| TP-025 | 044 |
| TP-026 | 044 |
| TP-027 | 044 |
| TP-028 | 044 |
| TP-029 | 044 |
| TP-030 | 041 |
| TP-031 | 042 |
| TP-032 | 063 |
| TP-033 | 009 |
| TP-034 | 055 |
| TP-035 | 015 |
| TP-036 | 016, 017, 018 |
| TP-037 | 019 |
| TP-038 | 020 |
| TP-039 | 021 |
| TP-040 | 022, 068 |
| TP-041 | 023, 069 |
| TP-042 | 007, 024 |
| TP-043 | 007, 025, 035 |
| TP-044 | 007, 026 |
| TP-045 | 027 |
| TP-046 | 028 |
| TP-047 | 030 |
| TP-048 | 031 |
| TP-049 | 008, 032 |
| TP-050 | 008, 033 |
| TP-051 | 034, 067 |
| TP-052 | 028, 029, 036 |
| TP-053 | 085 |
| TP-054 | 008, 051 |
| TP-055 | 007, 046 |
| TP-056 | 042, 043 |
| TP-057 | 045 |
| TP-058 | 064 |
| TP-059 | 065 |
| TP-060 | 066 |
| TP-061 | 058 |
| TP-062 | 012, 013, 068 |
| TP-063 | 037 |
| TP-064 | 049 |
| TP-065 | 008, 050 |
| TP-066 | 059 |
| TP-067 | 010 |
| TP-068 | 010 |
| TP-069 | 010 |
| TP-070 | 010 |
| TP-071 | 010 |
| TP-072 | 010 |
| TP-073 | 010 |
| TP-074 | 011 |
| TP-075 | 011 |
| TP-076 | 011 |
| TP-077 | 011 |
| TP-078 | 011 |
| TP-079 | 012, 013, 014 |
| TP-080 | 080, 081 |
| TP-081 | 078 |
| TP-082 | 038, 040, 063 |
| TP-083 | 044 |
| TP-084 | 056, 082, 083 |
| TP-085 | 071 |
| TP-086 | 027, 049 |
| TP-087 | 082, 083 |
| TP-088 | 064, 065, 066 |
| TP-089 | 079 |
| TP-090 | 075 |
| TP-091 | 076 |
| TP-092 | 077 |
| TP-093 | 054 |
| TP-094 | 059 |
| TP-095 | 079 |
| TP-096 | no case: G1's whole-set run |
| TP-097 | 025, 045 |
| TP-098 | 083 |
| TP-099 | 039 |
| TP-100 | 078 |
| TP-101 | no case: automation only, owner `toolScopes.test.ts` |
| TP-102 | 062 |

### Assumptions and questions for the author

`#assumption` in the cases: TC-RB-018 (Q-5), 036 (Q-7), 071 (test plan OQ6); the prompt's substrings (Q-1).
A case waits for an answer: **Q-10** (072). Designed to one reading and worth confirming: **Q-2** (035, a naive
"already reads this result" drops a failed re-test), **Q-4** (020 row c), **Q-11** (070), **Q-12** (001). Not
asserted: **Q-3**, **Q-6**, **Q-8** (no pack filter), **Q-9** (a runbook written by the product's own AI), **Q-13** (run 1's
`resolved` once a later pass waits beside its failure), **Q-14** (which run `failedRun` names when two failures wait). Which
surface a `FAIL` shows when a passed test used a screen and the failed one did not is also unasserted. All are in
the basis.

### Review

| # | Finding | Severity | Resolution |
|---|---|---|---|
| 1 | A failure that still waits can be left behind by a close: it is no verdict, so nothing carries or refuses it (I-5) | major | open-question case TC-RB-072 (P1), Q-10, for the spec owner |
| 2 | "Already reads this result" can be read so that a failed re-test records nothing and waits for nothing | major | TC-RB-035 designed to the spec's states; Q-2. Q3 and B4 bind to it |
| 3 | The prompt's text is not specified | major | substrings only (W-P1…W-P3); Q-1. Q4 and B5 bind to them |
| 4 | R6: no case can prove a model obeys the runbook rules | minor | TC-RB-064–066, 075 assert the text only |
| 5 | AC12's model half needs a real model | minor | TC-RB-079 E-VENDOR; E1 covers it |
| 6 | Depth gate: every goal has a journey; §8 has entries and cases use cross-feature techniques; every outcome and recording row has a case with literals; no P1 case asserts only a message; the `?` (I-5) is a case with a question | — | clean |
