## Test Cases: Issues that ship together

**Source**: `docs/specs/2026-12-20-issues-that-ship-together-design.md` AC1–AC16, J1–J3 — basis `docs/test-cases/042-issues-that-ship-together-basis.md`
**Test plan**: `docs/test-plans/042-issues-that-ship-together.md` v1; `TP-001`–`TP-059` and `TP-061` carried out here
**Coverage**: full
**Techniques applied**: use-case (J1–J5: main, alternates, exceptions), decision tables (refusals, unmet, the offers,
joint refusals), calculation (behind over all 16 stage pairs, unmet pairs, next versions), state transition, role ×
action, EP, def-use and foreign state, concurrent pairs
**Balance**: journeys 10 · rules and calculations 19 · states and permissions 12 · data, interaction, concurrency 13 · field 2 (56 cases; field 4 %); P1 44, P2 10, P3 2; positive 38, negative 18
**Generated**: 2026-12-22 (written before the behaviour; nothing was run)

### Setup (shared preconditions — run once before the suite)

- **Environment**: a local stack from the commit under test (plan 042 complete): `docker compose up --build`, API
  `$API=http://localhost:8080/api/v1`, web `http://localhost:5173` (`npm run dev`), `curl`, `jq`, `psql`, `tcms` and the
  MCP server built from `packages/`, an MCP client that can be asked to confirm and one that cannot.
- **People**: **Mara** (Manager), **Milo** (Member), **Nora** (Member, tester), **Cora** (Company Admin, a second holder
  of `release:cut`), **Zed** (in the company, no grant on the project); **Uma**, Manager in a second company **Umbra**.
- **Credentials**: `Milo-A` (Milo's assistant token); `CI` (a CI credential of the case's project); `CUT-T` (a token
  holding `release:cut` and `issue:write`, minted by Cora; `#assumption`, as 041 Q-7).
- **DEP** — a project **of the case's own** (a cut is not undone), key `SHP`; stacks **Backend** (open `2.5.0`),
  **Frontend** (open `3.1.0`), **Mobile** (open `1.4.0`). Mara manages it, Milo and Nora are Members.
- **R-NEEDS** — DEP plus these issues, created in this order, with **no needs**:

| Key | Type · parent | Stack | Where it is | Title |
|---|---|---|---|---|
| SHP-1 | task | Backend | in 2.5.0 | API: order history |
| SHP-2 | task | Backend | in 2.5.0 | API: refunds |
| SHP-3 | story | Frontend | in 3.1.0 | Web: order history page |
| SHP-4 | task of SHP-3 | Frontend | in 3.1.0 | Web: history list |
| SHP-5 | task | Frontend | in 3.1.0 | Web: refund button |
| SHP-6 | task | Mobile | in 1.4.0 | App: order history |
| SHP-7 | task | Backend | in no release | API: export |
| SHP-8 | task | Frontend | in 3.1.0 | Web: export button |
| SHP-9 | epic | — | — | Orders |
| SHP-10 | task | — | in no release | Release note |
| SHP-11 | task | Mobile | in 1.4.0 | App: icons |

  So the cut lists are: Backend SHP-1, 2 · Frontend SHP-3 (task SHP-4), 5, 8 · Mobile SHP-6, 11.
- **Notation**: `5→2` = SHP-5 **needs** SHP-2. **BE**, **FE**, **MO** = the open releases of Backend, Frontend, Mobile.
  "Nothing is cut" = every release named is still Open with the same issues, no next release exists, and no
  `issue.release_cut` history or `release.cut` audit entry was added.
- **Recipes**: **NEED(a→b)** = `PUT /issues/SHP-a/needs/SHP-b` · **UNNEED(a→b)** = `DELETE`, same path · **IN(k)** =
  `POST /issues/{key}/release/include` · **OUT(k)** = `POST …/release/exclude` · **TARGET(k)** = `PATCH /issues/{key}`
  `{release:"TARGET"}` · **ISSUE(k)** = `GET /issues/{key}` · **CARDS** = `GET /boards/{boardId}/cards` · **PREVIEW(r)** =
  `GET /releases/{r}/cut-preview` · **CUT(r; hold; also; ack)** = `POST /releases/{r}/cut` with `seenKeys` = the keys of a
  PREVIEW taken just before, `holdBack`, `nextVersion` and `nextTargetDate` `null` unless given, `also` = one
  `{releaseId, seenKeys, holdBack, nextVersion, nextTargetDate}` per further release, `acknowledgedNeeds` = `ack` as
  `{key, needsKey}` pairs · **CONTENTS(r)** = `GET /releases/{r}/contents` · **HIST(k)** = the issue's history ·
  **AUDIT** = `GET /projects/{projectId}/audit-events`, `release.cut` rows, read as Cora.
- **R-STAGES** — a DEP of its own with eight tasks, to hold both sides in every stage at once. Needed (Backend) SHP-1
  not in a release, SHP-2 `OPEN`, SHP-3 `CUT`, SHP-4 `CLOSED`; needing (Frontend) SHP-5, 6, 7, 8 in the same four.
  Build: IN(4), IN(8); cut both stacks; E-CLOSED on those two releases; IN(3), IN(7); cut both; IN(2), IN(6). Then
  add all 16 needs: each of SHP-5…8 `→` each of SHP-1…4 (a need may be added to a cut or closed release's issue).
- **Environment needs** (SQL as the Postgres superuser; never count as `tcms_owner`): **E-MARK** write
  `issue.merge_waiting` · **E-CLOSED** mark a cut release closed (F10 is not built) · **E-EPIC** turn an issue into an
  epic (set its type to the project's Epic type, clear stack and release; no operation does this) · **E-HOLD** hold a
  cut's transaction open: `BEGIN; SELECT id FROM issue WHERE id='<id of an issue of BE>' FOR UPDATE;`, send the cuts
  (they wait), then `COMMIT` · **E-DUP** `BEGIN;` insert one `issue_dependency` row by hand, send the same NEED (it
  waits), `COMMIT` · **E-TTY** a shell with no terminal.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta from Setup) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|----------------------------------|-------|-----------------|-----------|
| TC-NEED-001 | A Member says from either issue what needs what, everyone sees it, and takes one away | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J1, AC1` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC5` · TP-001, TP-009, TP-010 | R-NEEDS; Milo | 1. Opens SHP-5 → **Needs** and **Needed by** read "Nothing"<br>2. **Needs → Add**, searches `refunds`, picks SHP-2 → Needs lists SHP-2, "API: refunds", Backend, its status, "In Backend 2.5.0", no behind mark<br>3. Opens SHP-2 → **Needed by** lists SHP-5, Frontend, "In Frontend 3.1.0"<br>4. **Needed by → Add** on SHP-2, picks SHP-8 → SHP-8 now needs SHP-2<br>5. Opens the board<br>6. On SHP-2 presses **Remove** on the SHP-8 row | Board at step 5: SHP-5 "Needs SHP-2", SHP-8 "Needs SHP-2", SHP-2 "Needed by 2" with SHP-5, SHP-8 in the tooltip and accessible name. After step 6: SHP-2 is needed by SHP-5 only, SHP-8 needs nothing. HIST: SHP-2 and SHP-5 `issue.need_added` by Milo; SHP-8 and SHP-2 `issue.need_added` then `issue.need_removed` by Milo | — |
| TC-NEED-002 | A refused add keeps the picker open with why, and records nothing | P1 | negative | use-case (exception) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J1, AC3` · TP-001, TP-015 | R-NEEDS; Milo on SHP-5 with the picker open and SHP-2 listed | 1. In a second tab clear SHP-2's stack<br>2. In the first, pick SHP-2 | The picker stays open and says SHP-2 has no stack; SHP-5 needs nothing; neither history has `issue.need_added` | — |
| TC-NEED-003 | A Manager sees that the web would ship without its API, adds the backend release and cuts both at once | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J2, AC9` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC10` · TP-003 | R-NEEDS; NEED(5→2); Mara | 1. Opens FE's cut page → **Needs something not in this cut**: SHP-5 needs SHP-2, "in Backend 2.5.0, not in this cut"; **Cut release** disabled until **Cut without them**<br>2. Presses **Cut Backend 2.5.0 too** → a Backend section lists SHP-1, 2 with next version `2.6.0` and its own date and **Hold back** ticks; the warning is gone; **Cut without them** is gone; the button reads **Cut releases**<br>3. Sets Frontend's target date `2027-02-01`<br>4. Presses **Cut releases** | Backend `2.5.0` and Frontend `3.1.0` are both Cut by Mara. Backend's open release is `2.6.0` (no date); Frontend's is `3.2.0`, date 2027-02-01. ISSUE(5) shows SHP-2 "In testing in Backend 2.5.0", not behind. Mobile `1.4.0` is untouched. Neither AUDIT row lists a need | W-3 |
| TC-NEED-004 | Needs bring in a third stack, and one confirmation cuts all three | P1 | positive | use-case (alternate) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J2, AC9` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC4` · TP-003, TP-033 | R-NEEDS; NEED(5→2), NEED(2→6); Mara | 1. FE's cut page: one unmet row, 5→2<br>2. **Cut Backend 2.5.0 too** → 5→2 clears; a row appears: SHP-2 needs SHP-6, "in Mobile 1.4.0, not in this cut"<br>3. **Cut Mobile 1.4.0 too** → no unmet row<br>4. **Cut releases** | Three releases Cut in one confirmation: Backend `2.5.0`, Frontend `3.1.0`, Mobile `1.4.0`; open releases `2.6.0`, `3.2.0`, `1.5.0` | W-3 |
| TC-NEED-005 | A Manager who knows the gap is harmless cuts without it, and the record says so | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J3, AC8` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC14` · TP-002, TP-032 | R-NEEDS; NEED(5→2); Mara | 1. FE's cut page → the warning; **Cut release** disabled<br>2. Ticks **Cut without them** → enabled<br>3. **Cut release** | Frontend `3.1.0` is Cut with SHP-3 (task SHP-4), 5, 8; its open release is `3.2.0`. Backend `2.5.0` is still Open with SHP-1, 2. The release page marks SHP-5's "Needs SHP-2" behind. AUDIT holds `cutWithoutNeeds` naming SHP-5 and SHP-2 | — |
| TC-NEED-006 | A need added while the Manager reads refuses the confirm; she keeps her sections and ticks and agrees again | P1 | negative | use-case (exception) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J3, AC8` · TP-002, TP-029 | R-NEEDS; NEED(5→2), NEED(2→6); Mara on FE's cut page with **Cut Backend 2.5.0 too** added, SHP-8 held back, **Cut without them** ticked (for 2→6) | 1. Milo does NEED(8→7) and NEED(5→11)<br>2. Mara presses **Cut releases** → refused; the page reloads; the Backend section and the SHP-8 tick are still there; **Cut without them** is unticked<br>3. The list now shows 2→6 and 5→11 (not 8→7: SHP-8 is held back)<br>4. Ticks it, **Cut releases** | Nothing is cut at step 2. At step 4 both are Cut; SHP-8 is in Frontend `3.2.0`; the request of step 4 holds exactly 2→6 and 5→11; AUDIT names those two and not 5→2 or 8→7 | — |
| TC-NEED-007 | A tester sees that what she tests needs something not on stage, until it catches up | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC13` · TP-008, TP-024 | R-NEEDS; NEED(5→2); FE cut with ack 5→2; Nora, then Mara | 1. Nora opens Releases → Frontend `3.1.0` → SHP-5's row shows "Needs SHP-2", "In Backend 2.5.0", marked behind in words<br>2. Mara cuts Backend `2.5.0` (no unmet, no note)<br>3. Nora reloads | Step 3: SHP-5's row reads "In testing in Backend 2.5.0" with no behind mark; Frontend's list is unchanged | — |
| TC-NEED-008 | Needed work that is done but in no release is added from the warning, then cut with the web | P1 | positive | use-case (alternate) | `docs/specs/2026-12-20-issues-that-ship-together-design.md J2, AC12` · TP-007, TP-031 | R-NEEDS; SHP-12 (task, "API: currency") created with no stack, moved to Done, then given stack Backend (Done, in no release); NEED(5→12); Mara | 1. FE's cut page: 5→12 "done, not in a release", **Add to release**<br>2. Presses it → the row reads "in Backend 2.5.0, not in this cut", **Cut Backend 2.5.0 too**<br>3. Presses it, then **Cut releases** | SHP-12 is in Backend `2.5.0`, which is Cut with SHP-1, 2, 12; Frontend `3.1.0` is Cut; no need was acknowledged | — |
| TC-NEED-009 | From the command line a Manager links, is told what is unmet, and cuts both releases | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC15` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC2` · TP-042, TP-043, TP-044, TP-045 | R-NEEDS; `CUT-T` | 1. `tcms issue need SHP-5 SHP-2`, `tcms issue need SHP-4 SHP-7`, `tcms issue show SHP-5`<br>2. `tcms release cut Frontend --with Backend --yes`<br>3. `tcms release cut Frontend --with Backend --accept-unmet --yes` | 1: SHP-5 shows Needs SHP-2. 2: prints 4→7 as unmet, exits non-zero, nothing is cut. 3: prints 4→7, then both releases Cut: open `3.2.0` and `2.6.0`; AUDIT names 4→7 and not 5→2 | — |
| TC-NEED-010 | A Member's assistant records a need, the task context carries it, and removing it asks first | P1 | positive | use-case (main) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC2` · TP-011, TP-046, TP-047 | R-NEEDS; `Milo-A` over MCP, a client that can be asked | 1. `tcms_write_issue` `need` SHP-5 → SHP-2<br>2. `tcms_read_issue` SHP-5 and the agent context<br>3. `tcms_write_issue` `unneed` the same → the client asks, naming both keys; answer yes | 1: added with no question asked. 2: both show SHP-2 under needs (`issue.needs` and `needs`). 3: after yes SHP-5 needs nothing; HIST of both has `need_added` and `need_removed` by Milo | — |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-NEED-011 | Behind is right for every stage of the needing issue against every stage of the needed one | P1 | positive | calculation, 16 of 16 pairs | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC6` · TP-022, TP-023, TP-050 | R-STAGES | ISSUE(5…8) and ISSUE(1…4); CARDS for SHP-2 and SHP-6 | `behind` true for exactly 5→1; 6→1; 7→1, 7→2; 8→1, 8→2, 8→3; false for the other 9. The same value on the needed issue's Needed by: SHP-1 four `true`; SHP-2 `true` for SHP-7, 8 and `false` for 5, 6; SHP-3 `true` for 8 only; SHP-4 none. SHP-6's card reads "Needs 4" with "behind"; SHP-2's card reads "Needed by 4" (Q-13) | W-1 |
| TC-NEED-012 | Every way of being in no release makes a needed issue behind, even when the needing one is not merged | P1 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC6` · TP-022, TP-049 | R-NEEDS; NEED(5→7); rows: SHP-7 (a) as seeded, (b) TARGET, (c) E-MARK `NEEDS_SECOND_PERSON`, (d) Done in no release (as SHP-12 of TC-NEED-008) | ISSUE(5) per row, with SHP-5 in FE, then after OUT(5) | Every row, both times: SHP-7 `stage` `NOT_IN_RELEASE`, `releaseId` and `version` null, `behind` true. (c) also `mergeWaiting` `NEEDS_SECOND_PERSON` | 4 × 2 |
| TC-NEED-013 | A need is unmet exactly when the needing issue goes and the needed one does not | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC10` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC11` · TP-025, TP-026, TP-040, TP-051 | R-NEEDS per row; NEED(5→2) | CUT per row with no `ack` | (a) FE → `409 release-needs-unmet` naming SHP-5 and SHP-2, nothing cut<br>(b) FE + BE → `200`<br>(c) FE + BE, hold SHP-2 (needed) → `409`, nothing cut<br>(d) FE + BE, hold SHP-5 (needing) → `200`, SHP-5 in `3.2.0`<br>(e) FE + BE, hold SHP-2 and SHP-5 → `200`<br>(f) BE alone → `200`<br>(g) BE alone, hold SHP-2 → `200`<br>(h) FE alone, hold SHP-5 → `200` | W-2 |
| TC-NEED-014 | What the needed issue's place does to the cut | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · TP-025, TP-027, TP-051 | R-NEEDS per row; rows (needed): (a) 5→7, SHP-7 in no release (b) SHP-7 only targeting (c) SHP-7 merged and waiting (E-MARK) (d) Done, in no release (e) 5→2, SHP-2 in open BE (f) SHP-2 in a cut `2.5.0` (g) in a closed one (E-CLOSED) (h) SHP-2's stack cleared after the need was added | CUT(FE) with no `ack` | (a)–(e), (h): `409 release-needs-unmet` naming both keys, nothing cut. (f), (g): `200`, SHP-5 Cut | 8 rows |
| TC-NEED-015 | The page says why each need is unmet and offers only what would fix it | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC12` · TP-002, TP-007, TP-057 | R-NEEDS; NEED(5→2), NEED(5→7), NEED(8→1); SHP-12 Done in no release, NEED(8→12); SHP-13 (Backend) with NEED(4→13), then its stack cleared | Open FE's cut page; then **Cut Backend 2.5.0 too** and tick **Hold back** on SHP-1 | 5→2 "in Backend 2.5.0, not in this cut" + **Cut Backend 2.5.0 too**; after it, cleared. 8→1 then "held back", offering to untick. 8→12 "done, not in a release" + **Add to release**. 5→7 "not merged yet", no offer. 4→13 "has no stack", no offer | 5 reasons |
| TC-NEED-016 | Only work that is in a release being cut goes; targeting is not going | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · TP-051 | R-NEEDS per row; NEED(5→2); (a) OUT(5) (b) OUT(2) (c) SHP-5 taken out of any release | CUT: (a) FE (b) FE + BE (c) FE | (a) `200`, SHP-5 targets `3.2.0`, nothing to acknowledge. (b) `409` naming 5→2: a needed issue only targeting a release of this cut does not go. (c) `200` | 3 rows |
| TC-NEED-017 | A task under a story counts on both ends, and goes or stays with its story | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC13` · TP-026, TP-051 | R-NEEDS per row; rows: NEED(4→2) for (a)–(c), (g); NEED(1→4) for (d)–(f) | CUT: (a) FE (b) FE, hold SHP-3 (c) FE + BE (d) BE (e) BE + FE (f) BE + FE, hold SHP-3 (g) OUT(3), then FE | (a) `409` 4→2 (b) `200`: SHP-3 and 4 move to `3.2.0` (c) `200`; CONTENTS shows SHP-2 on the SHP-4 task line (d) `409` 1→4 (e) `200` (f) `409` 1→4 (g) `409` 4→2: the task is listed on its own | 7 rows |
| TC-NEED-018 | In a chain of three stacks each cut is asked only about the next link | P1 | positive | scenario | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC4` · TP-033, TP-051 | R-NEEDS per row; NEED(5→2), NEED(2→6) | CUT: (a) FE (b) FE, ack 5→2 (c) FE + BE (d) FE + BE, ack 2→6 (e) FE + BE + MO | (a) `409` naming 5→2 only (b) `200` (c) `409` naming 2→6 only (d) `200` (e) `200` with no `ack`, three releases Cut | 5 rows |
| TC-NEED-019 | Two issues that need each other: cutting one side warns, cutting both does not | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC4` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC11` · TP-019, TP-051 | R-NEEDS per row; NEED(5→2), NEED(2→5) | CUT: (a) FE (b) FE + BE (c) FE + BE, hold SHP-2 (d) FE + BE, hold SHP-5; for (a) also open the page | (a) `409` naming 5→2 only; the page also notes "SHP-2 needs SHP-5 and is in Backend 2.5.0" (b) `200` (c) `409` 5→2 only (d) `409` 2→5 only | 4 rows |
| TC-NEED-020 | Cutting the API first is noted, offers the web too, and asks for no agreement | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC11` · TP-006, TP-030 | R-NEEDS; NEED(5→2); Mara | 1. BE's cut page → a note "SHP-5 needs SHP-2 and is in Frontend 3.1.0", **Cut Frontend 3.1.0 too**; no unmet list, no **Cut without them**, **Cut release** enabled<br>2. **Cut release** | Backend `2.5.0` is Cut with SHP-1, 2; Frontend `3.1.0` stays Open; AUDIT names no need | — |
| TC-NEED-021 | No note when the needing issue is not waiting in an open release | P2 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC11` · TP-030, TP-051 | R-NEEDS per row; NEED(5→2); (a) OUT(5) (b) SHP-5 in no release (c) FE already cut with ack 5→2 | PREVIEW(BE) and the page; CUT(BE) | No note in any row; `200` with no `ack` | 3 rows |
| TC-NEED-022 | Every unmet pair must be named; other pairs are ignored | P1 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · TP-028 | R-NEEDS; NEED(5→2), NEED(4→7) | CUT(FE) with `ack`: (a) none (b) 5→2 (c) `{key: SHP-2, needsKey: SHP-5}` and 4→7 (d) 5→2, 4→7 and `{SHP-8, SHP-1}` | (a) `409`, `detail` has SHP-5, SHP-2, SHP-4, SHP-7 (b) `409` naming SHP-4 and SHP-7 (c) `409` naming 5→2: the reversed pair is not the need. In (a)–(c) nothing is cut. (d) `200` | 4 rows |
| TC-NEED-023 | A need added between preview and confirm refuses; one removed does not | P1 | negative | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · TP-029 | R-NEEDS; NEED(5→2); PREVIEW(FE) kept | 1. NEED(8→1)<br>2. CUT(FE, ack 5→2) with the kept keys<br>3. UNNEED(8→1), UNNEED(5→2)<br>4. CUT(FE) with no `ack` | 2: `409 release-needs-unmet` naming SHP-8 and SHP-1, nothing cut. 4: `200` | — |
| TC-NEED-024 | An acknowledged pair that stopped being unmet does not refuse, and is not recorded as cut without | P2 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC14` · TP-028, TP-032 | R-NEEDS per row; NEED(5→2); PREVIEW(FE) kept; before the cut: (a) Cora cuts BE (b) UNNEED(5→2) (c) delete SHP-2 (d) nothing, and BE goes in `also` | CUT(FE, ack 5→2) | Every row `200`; FE's `release.cut` audit row names no need | 4 rows |
| TC-NEED-025 | The confirm button waits for the agreement only while something is unmet | P1 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC10` · TP-002, TP-057 | R-NEEDS; NEED(5→2); Mara on FE's cut page | 1. Read the button<br>2. Tick **Cut without them**, untick<br>3. Tick **Hold back** on SHP-5<br>4. Untick it | 1: **Cut release** disabled, **Cut without them** shown. 2: enabled, then disabled. 3: no warning, no **Cut without them**, enabled. 4: warning back, disabled | — |
| TC-NEED-026 | Warnings follow the releases and ticks chosen | P1 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC10` · TP-005, TP-040 | R-NEEDS; NEED(5→2); Mara on FE's cut page | 1. **Cut Backend 2.5.0 too**<br>2. **Hold back** SHP-2 in the Backend section<br>3. Untick it<br>4. **Remove from this cut** on Backend | 1: no warning. 2: 5→2 "held back". 3: none. 4: one section, 5→2 "in Backend 2.5.0, not in this cut", button **Cut release** | — |
| TC-NEED-027 | Each release of a joint cut keeps its own held-back issues, next version and target date | P1 | positive | calculation | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-033 | R-NEEDS; NEED(5→2), NEED(2→6) | CUT(FE; hold SHP-8; version `3.4.0`; date `2027-02-01`; also BE hold SHP-1, version and date null; MO hold SHP-11, version `2.0.0`, date `2027-03-01`) | `200`. FE Cut: SHP-3 (task 4), 5. BE Cut: SHP-2. MO Cut: SHP-6. Open: Frontend `3.4.0` (2027-02-01) holding SHP-8 in; Backend `2.6.0` (no date) holding SHP-1 in; Mobile `2.0.0` (2027-03-01) holding SHP-11 in. The result's `also` is Backend then Mobile, as sent | W-3 |
| TC-NEED-028 | The audit record names exactly the needs a cut went without | P1 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC14` · TP-032 | R-NEEDS per row; (a) NEED(5→2), NEED(4→7) (b) no need | (a) CUT(FE, ack 5→2, 4→7, `{SHP-8, SHP-1}`) (b) CUT(FE); AUDIT | (a) one `release.cut` row with `cutWithoutNeeds` naming SHP-5/SHP-2 and SHP-4/SHP-7, not SHP-8/SHP-1. (b) a `release.cut` row that lists no need (Q-9) | 2 rows |
| TC-NEED-029 | A joint cut records each release, and the needs it went without | P1 | positive | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC14` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC15` · TP-032, TP-041, TP-052 | R-NEEDS; NEED(5→7), NEED(2→11) | 1. CUT(FE; also BE) with no `ack`<br>2. The same with ack 5→7, 2→11<br>3. AUDIT; HIST(1, 5) | 1: `409 release-needs-unmet` naming both pairs, one from each release; nothing cut. 2: `200`. Two `release.cut` rows by the caller; 5→7 in Frontend's, 2→11 in Backend's (`#assumption` Q-3); each tested issue has `issue.release_cut` | — |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-NEED-030 | Who may add and remove a need | P1 | negative | role × action | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC2` · TP-011, TP-012, TP-046, TP-054 | R-NEEDS; NEED(8→1) already there; rows: Mara, Milo, Cora, `CI`, `Milo-A`, the in-app assistant, Zed, Uma, no session | NEED(5→2); UNNEED(8→1); ISSUE as Mara after each | Mara, Milo, Cora, `CI`: both `200`, the link added and removed. `Milo-A`: add `200`, remove as TC-NEED-010. In-app assistant: adds; offers no removal. Zed, Uma: `404` both (spec says `403`, Q-1). No session: `401`. In refused rows 5 needs nothing and 8→1 stands | 9 rows |
| TC-NEED-031 | Only a holder of `release:cut` can cut jointly or cut without a need | P1 | negative | role × action | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-058 | R-NEEDS; NEED(5→2); rows: Milo, `Milo-A`, `CI` | CUT(FE; also BE); CUT(FE, ack 5→2) | `403` every time; nothing is cut. (Mara and Cora cut in other cases) | 3 × 2 |
| TC-NEED-032 | A need is refused unless it joins two different stacks' issues | P1 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · TP-013, TP-014, TP-015, TP-061 | R-NEEDS; rows: 5→5; 10→10; 5→8; 10→2; 5→10; 9→2; 5→9 | NEED per row; ISSUE, HIST of both | 5→5, 10→10: `422 need-same-issue`. 5→8: `422 need-same-stack`. 10→2, 9→2: `422 need-without-stack` naming SHP-10 / SHP-9 as the needing one. 5→10, 5→9: the same, naming SHP-10 / SHP-9. No list and no history changed | 7 rows |
| TC-NEED-033 | A need never leaves the project | P1 | negative | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · TP-016 | R-NEEDS; a second Acme project `OTH` with `OTH-1` (stack set); Umbra's project has an issue `SHP-40`; SHP-11 deleted | NEED(5→`OTH-1`), NEED(5→`SHP-40`), NEED(5→`SHP-999`), NEED(5→11), and `PUT /issues/OTH-1/needs/SHP-2`; the same five as `DELETE` | Each `404`; SHP-5 and SHP-2 unchanged, no history; `OTH-1` and Umbra's issue show no need | 5 × 2 |
| TC-NEED-034 | Adding twice, removing what is not there and removing one direction change only what they should | P1 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC1` · TP-010, TP-017 | R-NEEDS; NEED(5→2) | 1. NEED(5→2) again<br>2. UNNEED(8→1)<br>3. NEED(2→5), then UNNEED(5→2)<br>4. UNNEED(5→2) again | 1, 2, 4: `200`, nothing changes, no new history. 3: 2→5 stands, 5→2 is gone; one `need_removed` on SHP-5 and on SHP-2 | — |
| TC-NEED-035 | An issue needs several and is needed by several, listed by issue number | P1 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC4` · TP-018, TP-021 | R-NEEDS | NEED(5→11), NEED(5→2), NEED(5→6); NEED(8→2), NEED(4→2); ISSUE(5), ISSUE(2), CARDS, PREVIEW(FE) | SHP-5 needs SHP-2, 6, 11 in that order; SHP-2 is needed by SHP-4, 5, 8 in that order; cards "Needs 3", "Needed by 3"; preview `needs` in order 4→2, 5→2, 5→6, 5→11, 8→2 | W-4 |
| TC-NEED-036 | Behind follows the needed work as it moves | P1 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC6` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC5` · TP-022, TP-023 | R-NEEDS; NEED(5→2) | ISSUE(5) after each: (1) as seeded (2) OUT(2) (3) IN(2) (4) on the board move SHP-2 from Done to In progress (5) back to Done (6) cut FE with ack 5→2 (7) cut BE (8) E-CLOSED on Frontend `3.1.0` (9) E-CLOSED on Backend `2.5.0` | `behind`: false, true, false, true, false, true, false, true, false; `stage` of SHP-2: `OPEN`, `NOT_IN_RELEASE`, `OPEN`, `NOT_IN_RELEASE`, `OPEN`, `OPEN`, `CUT`, `CUT`, `CLOSED` | 9 steps |
| TC-NEED-037 | A board card names what it needs and what needs it, and says behind in words | P1 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC5` · TP-004, TP-021, TP-055 | R-NEEDS; NEED(5→7), NEED(8→2), NEED(8→6) | Open the board; read the cards of SHP-5, 8, 2, 7, 1; hover and read with a screen reader; view in greyscale | SHP-5 "Needs SHP-7" with an icon and "behind". SHP-8 "Needs 2", no behind, keys SHP-2, SHP-6 in tooltip and accessible name. SHP-2 "Needed by SHP-8". SHP-1 shows no mark. Each behind mark is readable without colour | — |
| TC-NEED-038 | The issue page shows its lists in every state, and asks for a stack before a need | P2 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC1` · TP-055 | R-NEEDS | Open SHP-1, SHP-10, SHP-9; with `tcmsFaults.hang()` and `tcmsFaults.status(503)` reload SHP-1 | SHP-1: both lists "Nothing". SHP-10: both shown, **Add** disabled, "Give this issue a stack first". SHP-9 (epic): no needs section. Hang: loading; 503: failed with a retry, never "Nothing" | — |
| TC-NEED-039 | A need stops no move, merge or include and marks nothing Blocked | P2 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC1` · TP-009 | R-NEEDS; NEED(5→7) | OUT(5); move SHP-5 across the board to Done (it is in `3.1.0` again); OUT(5), IN(5) | Every step succeeds; SHP-5's card has no **Blocked** mark; the need stays | — |
| TC-NEED-040 | A cut release's page shows each need, a story's tasks' included, until the other side catches up | P1 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC13` · TP-008, TP-024, TP-056, TP-059 | R-NEEDS; NEED(5→2), NEED(4→7), NEED(4→6); FE cut with ack for all three | 1. Open Frontend `3.1.0`<br>2. Cut Backend `2.5.0`, reload<br>3. IN(7) (into `2.6.0`), reload<br>4. Cut Mobile `1.4.0` and Backend `2.6.0`, reload | 1: SHP-5 "Needs SHP-2" behind; the SHP-4 task line shows SHP-6 and SHP-7 behind; SHP-8 shows nothing. 2: SHP-2 not behind. 3: SHP-7 "In Backend 2.6.0", still behind (open is below cut). 4: no behind mark. The rows listed never change | — |
| TC-NEED-041 | A need can be added to and removed from a cut or closed release's issue | P2 | positive | state transition | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC13` · TP-024, TP-059 | R-NEEDS; FE cut; second run with it closed (E-CLOSED) | NEED(5→7); CONTENTS; UNNEED(5→7); CONTENTS | `200` both; the row gains then loses "Needs SHP-7", behind; the listed issues and their parts are unchanged | 2 rows |

#### Data · Interactions · Temporal · Concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-NEED-042 | A need whose other end was deleted is shown nowhere and never warns | P1 | positive | foreign state (S-A) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC16` · TP-020, TP-049 | R-NEEDS; NEED(5→2), NEED(8→6), NEED(1→5); delete SHP-2, then separately SHP-1 | ISSUE(5), ISSUE(8), CARDS, CONTENTS(FE), PREVIEW(FE); CUT(FE, ack 8→6) | SHP-5 needs nothing and is needed by nobody, on issue, card, release row and preview; SHP-8 still needs SHP-6; the cut is `200` without naming 5→2; AUDIT names 8→6 only | — |
| TC-NEED-043 | A need whose other end became an epic is shown nowhere and never warns | P1 | positive | foreign state (S-A) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC16` · TP-020, TP-049 | R-NEEDS; NEED(5→2); E-EPIC on SHP-2 | ISSUE(5), ISSUE(2), CARDS, CONTENTS(FE), PREVIEW(FE); CUT(FE) | No list anywhere holds the link, including SHP-2's own `neededBy`; `200` with no `ack` | — |
| TC-NEED-044 | A need stays when a stack is later cleared or made the same, and is checked like any other | P2 | positive | foreign state (S-A) | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC7` · TP-020, TP-051 | R-NEEDS per row; NEED(5→2); (a) clear SHP-2's stack (b) set SHP-2's stack to Frontend (it moves to `3.1.0`) (c) as (b) then hold SHP-2 | ISSUE(5); CUT(FE) | (a) the need is listed with no stack, behind; `409`. (b) listed, not behind; `200` with no `ack`: it goes with the cut. (c) `409`: held back | 3 rows |
| TC-NEED-045 | One refusing release refuses the whole joint cut | P1 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-034, TP-035, TP-036, TP-037 | R-NEEDS per row; NEED(5→2); PREVIEW(FE), PREVIEW(BE) kept; Backend in `also`: (a) Cora cuts BE first (b) IN(7) after the preview (c) hold SHP-1 and SHP-2 (d) `nextVersion` `2.5.0` | CUT(FE; also BE) | (a) `422 release-not-open` (b) `409 release-changed` (c) `422 release-empty` (d) `409 release-version-taken`; each `detail` names Backend `2.5.0`. Frontend `3.1.0` is Open, no `3.2.0`, nothing recorded for either by this request | 4 rows |
| TC-NEED-046 | The release on the path refuses while the others are sound | P1 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-038 | R-NEEDS per row; NEED(5→2); the four refusals of TC-NEED-045 applied to FE (b: IN of a new Frontend task; c: hold SHP-3, 5, 8; d: `3.1.0`) | CUT(FE; also BE, MO) | The same status and type, naming Frontend `3.1.0`; Backend `2.5.0` and Mobile `1.4.0` are Open with no next release | 4 rows |
| TC-NEED-047 | A joint request that names releases wrongly cuts nothing | P1 | negative | EP + BVA 0 | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-039, TP-052 | R-NEEDS; a release of project `OTH`; rows: `also` = (a) FE itself (b) BE twice (c) `OTH`'s release (d) an unknown id (e) BE with `holdBack` `[SHP-5]` (f) `[]` with `ack` 5→2 | CUT(FE; also per row; `ack` only in (f)) | (a), (b) `400` (c), (d) `404` (e) `400`; nothing cut in (a)–(e). (f) `200`, FE alone Cut as a single cut, Backend still Open, result `also` empty | 6 rows |
| TC-NEED-048 | A taken version is reported before an unmet need | P3 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC8` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-052 · `#observed` plan §2 order | R-NEEDS; NEED(5→2) | CUT(FE; version `3.1.0`) with no `ack` | `409 release-version-taken`; nothing cut | — |
| TC-NEED-049 | Two Managers confirm overlapping sets at once: one cuts all of hers, the other none | P1 | negative | concurrent pair | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-052 | R-NEEDS; E-HOLD on SHP-1 | Mara sends CUT(FE; also BE); Cora sends CUT(MO; also BE); commit | One `200`; the other `422 release-not-open` naming Backend `2.5.0`. The loser's other release is still Open; Backend has one Cut `2.5.0` and one open `2.6.0` | run twice, each sending first once |
| TC-NEED-050 | Two adds of one need at the same moment both succeed and leave one link | P2 | positive | concurrent pair | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · TP-017 | R-NEEDS; E-DUP for 5→2 | NEED(5→2) as Milo; commit | The request answers `200`; SHP-5 needs SHP-2 once; no error | — |
| TC-NEED-051 | The command line cuts nothing while a need is unmet and not accepted | P1 | negative | decision table | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC15` · TP-044 | R-NEEDS; NEED(5→2); `CUT-T`; rows: (a) `--yes` (b) a terminal, answering yes if asked (c) E-TTY, no `--yes` | `tcms release cut Frontend` per row | SHP-5 → SHP-2 is printed; no cut is sent; non-zero exit; `3.1.0` Open | 3 rows |
| TC-NEED-052 | The command line holds back and refuses across every release named | P2 | negative | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC15` · TP-053 | R-NEEDS per row; NEED(5→2); `CUT-T` | (a) `release cut Frontend --with Backend --hold SHP-2 --yes` (b) the same with `--accept-unmet` (c) `--with Desktop` (d) `--with Frontend` (e) `--with Backend` after Cora cut Backend | (a) prints 5→2 as held back; nothing cut. (b) both Cut, SHP-2 in `2.6.0`. (c) says there is no stack Desktop (d) refused (e) says which release is not open; nothing cut in (c)–(e) | 5 rows |
| TC-NEED-053 | `issue need`, `unneed`, `show` and `release show` read as the pages do | P2 | positive | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC2` · TP-042, TP-043, TP-053 | R-NEEDS; FE cut with NEED(5→2) acknowledged | `tcms issue show SHP-2` · `tcms release show Frontend 3.1.0` · `tcms issue unneed SHP-5 SHP-2` · `issue show SHP-5` | Needed by SHP-5 · SHP-5 needs SHP-2, marked behind · removed · SHP-5 has no need | — |
| TC-NEED-054 | An assistant never removes a need unasked and is offered no cut | P1 | negative | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC2` · `docs/specs/2026-12-20-issues-that-ship-together-design.md AC15` · TP-046, TP-048, TP-054 | R-NEEDS; NEED(5→2), FE cut with ack; `Milo-A`; rows: (a) a client that cannot be asked (b) one that can, answering no | 1. `tcms_write_issue` `unneed` 5→2<br>2. List every tool's actions<br>3. `tcms_read_release` Frontend `3.1.0` | 1: nothing is sent; SHP-5 still needs SHP-2. 2: no action cuts or previews a release. 3: SHP-5's need is shown, behind | 2 rows |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-NEED-055 | The picker offers only issues a need could name | P2 | negative | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC3` · TP-055 | R-NEEDS; Milo | **Needs → Add** on SHP-5 and **Needed by → Add** on SHP-2; search each with a word of each title | From SHP-5: SHP-1, 2, 6, 7, 11 are offered; not SHP-3, 4, 5, 8 (its stack and itself), 9 (epic), 10 (no stack, `#assumption`). From SHP-2: SHP-3, 4, 5, 6, 8, 11 offered; not SHP-1, 2, 7, 9, 10 | — |
| TC-NEED-056 | A joint body out of shape changes nothing | P3 | negative | EP | `docs/specs/2026-12-20-issues-that-ship-together-design.md AC9` · TP-039 · `#assumption` | R-NEEDS; rows: an `also` entry with no `seenKeys`; `releaseId` `"abc"`; an `acknowledgedNeeds` entry with no `needsKey` | CUT(FE) per row | `400`; nothing cut | 3 rows |

### Worked numbers

| Id | Case | Inputs | Working | Expected |
|---|---|---|---|---|
| W-1 | 011 | stages `NOT_IN_RELEASE`=0, `OPEN`=1, `CUT`=2, `CLOSED`=3; behind ⇔ needed < max(needing, 1) | needing 0 → threshold 1: needed 0 behind (1 pair). needing 1 → 1: needed 0 (1). needing 2 → 2: needed 0, 1 (2). needing 3 → 3: needed 0, 1, 2 (3) | 1 + 1 + 2 + 3 = 7 behind, 16 − 7 = 9 not |
| W-2 | 013 | link 5→2; unmet ⇔ SHP-5 goes, SHP-2 does not, SHP-2 below `CUT` | (a) 5 goes, 2 not (b) both go (c) 5 goes, 2 held (d) 5 held (e) 5 held (f), (g) 5 not in the cut (h) 5 held | unmet in (a), (c) only |
| W-3 | 003, 004, 027 | open `2.5.0`, `3.1.0`, `1.4.0`; next = minor + 1 unless typed | BE: 2 listed; hold 1 leaves 1. FE: 3 listed (SHP-4 under 3); hold 8 leaves 2. MO: 2 listed; hold 11 leaves 1 | proposed `2.6.0`, `3.2.0`, `1.5.0`; typed `3.4.0`, `2.0.0` |
| W-4 | 035 | needs added out of order | by the other issue's number: 2 < 6 < 11 (numeric, not text, where "11" would come first); preview by needing then needed | 2, 6, 11 · 4, 5, 8 · 4→2, 5→2, 5→6, 5→11, 8→2 |

### Cleanup (always runs — restore starting state)

- Roll back any open E-HOLD or E-DUP session. A cut is not undone: archive or delete the case projects (on a local
  stack `docker compose down -v` is the reset), with project `OTH` and Umbra's `SHP-40`.
- Revoke `Milo-A`, `CI` and `CUT-T`; turn `tcmsFaults.off()`.

## Coverage Summary

### Journeys and criteria

| Line | Cases | Covered? |
|---|---|---|
| J1 | TC-NEED-001, 002 | ✅ |
| J2 | TC-NEED-003, 004, 008 | ✅ |
| J3 | TC-NEED-005, 006 | ✅ |
| AC1 | TC-NEED-001, 034, 038, 039 | ✅ |
| AC2 | TC-NEED-009, 010, 030, 053, 054 | ✅ |
| AC3 | TC-NEED-002, 032, 033, 034, 044, 050, 055 | ✅ |
| AC4 | TC-NEED-004, 018, 019, 035 | ✅ |
| AC5 | TC-NEED-001, 036, 037 | ✅ |
| AC6 | TC-NEED-011, 012, 036 | ✅ |
| AC7 | TC-NEED-003, 013, 014, 015, 016, 017, 019, 044 | ✅ |
| AC8 | TC-NEED-005, 006, 022, 023, 024, 025, 031, 048 | ✅ |
| AC9 | TC-NEED-003, 004, 018, 027, 029, 031, 045, 046, 047, 048, 049, 056 | ✅ |
| AC10 | TC-NEED-003, 013, 025, 026 | ✅ |
| AC11 | TC-NEED-013, 019, 020, 021 | ✅ |
| AC12 | TC-NEED-008, 015 | ✅ |
| AC13 | TC-NEED-007, 017, 040, 041 | ✅ |
| AC14 | TC-NEED-005, 024, 028, 029 | ✅ |
| AC15 | TC-NEED-009, 029, 051, 052, 054 | ✅ |
| AC16 | TC-NEED-042, 043 | ✅ |

### TP rows

| TP | Cases |
|---|---|
| TP-001 | TC-NEED-001, 002 |
| TP-002 | TC-NEED-005, 006, 015, 025 |
| TP-003 | TC-NEED-003, 004 |
| TP-004 | TC-NEED-037 |
| TP-005 | TC-NEED-026 |
| TP-006 | TC-NEED-020 |
| TP-007 | TC-NEED-008, 015 |
| TP-008 | TC-NEED-007, 040 |
| TP-009 | TC-NEED-001, 039 |
| TP-010 | TC-NEED-001, 034 |
| TP-011 | TC-NEED-010, 030 |
| TP-012 | TC-NEED-030 |
| TP-013 | TC-NEED-032 |
| TP-014 | TC-NEED-032 |
| TP-015 | TC-NEED-002, 032 |
| TP-016 | TC-NEED-033 |
| TP-017 | TC-NEED-034, 050 |
| TP-018 | TC-NEED-035 |
| TP-019 | TC-NEED-019 |
| TP-020 | TC-NEED-042, 043, 044 |
| TP-021 | TC-NEED-035, 037 |
| TP-022 | TC-NEED-011, 012, 036 |
| TP-023 | TC-NEED-011, 036 |
| TP-024 | TC-NEED-007, 040, 041 |
| TP-025 | TC-NEED-013, 014 |
| TP-026 | TC-NEED-013, 017 |
| TP-027 | TC-NEED-014 |
| TP-028 | TC-NEED-022, 024 |
| TP-029 | TC-NEED-006, 023 |
| TP-030 | TC-NEED-020, 021 |
| TP-031 | TC-NEED-008 |
| TP-032 | TC-NEED-005, 024, 028, 029 |
| TP-033 | TC-NEED-004, 018, 027 |
| TP-034 | TC-NEED-045 |
| TP-035 | TC-NEED-045 |
| TP-036 | TC-NEED-045 |
| TP-037 | TC-NEED-045 |
| TP-038 | TC-NEED-046 |
| TP-039 | TC-NEED-047, 056 |
| TP-040 | TC-NEED-013, 026 |
| TP-041 | TC-NEED-029 |
| TP-042 | TC-NEED-009, 053 |
| TP-043 | TC-NEED-009, 053 |
| TP-044 | TC-NEED-009, 051 |
| TP-045 | TC-NEED-009 |
| TP-046 | TC-NEED-010, 030, 054 |
| TP-047 | TC-NEED-010 |
| TP-048 | TC-NEED-054 |
| TP-049 | TC-NEED-012, 042, 043 |
| TP-050 | TC-NEED-011 |
| TP-051 | TC-NEED-013, 014, 016, 017, 018, 019, 021, 044 |
| TP-052 | TC-NEED-029, 047, 048, 049 |
| TP-053 | TC-NEED-052, 053 |
| TP-054 | TC-NEED-030, 054 |
| TP-055 | TC-NEED-037, 038, 055 |
| TP-056 | TC-NEED-040 |
| TP-057 | TC-NEED-015, 025 |
| TP-058 | TC-NEED-031 |
| TP-059 | TC-NEED-040, 041 |
| TP-061 | TC-NEED-032 |

**Not carried here:** `TP-060`, `TP-062`–`TP-064` (contract conformance, whole suite, builds, coverage) are G1's gate.
`TP-061` is B1's schema test; only its self-link refusal is observable (TC-NEED-032). The telemetry signals are not a
manual check.

### Connections → cases

| Basis line | Cases |
|---|---|
| T1 add / remove → R1 history, reads | TC-NEED-001, 010, 034 |
| T2 cut → R2 need check, all or nothing | TC-NEED-013, 023, 045, 046, 049 |
| T2 cut → R3 history and audit | TC-NEED-028, 029 |
| S-A Move out, board move | TC-NEED-036 |
| S-A delete · epic · stack change | TC-NEED-042 · 043 · 044 |
| S-A the other side's cut | TC-NEED-007, 024, 040 |
| S-A merge of the needed issue | TC-NEED-036 (arrival in `OPEN` shown by include); ⚠️ a real merged delivery is 038's suite |
| S-A need added while the cut's transaction is open `?` | ⚠️ deferred, Q-8: no hold point between the check and the commit |
| S-B include, hold-back, delete, need add and remove, another cut | TC-NEED-006, 023, 024, 045 |
| S-C add and remove on a cut or closed release | TC-NEED-041 |
| D1 stage fields, other writers | TC-NEED-012, 036 |
| D2 test-case links untouched | ⚠️ no case: needs write nothing to `issue_link`; 040 and verification suites hold it |
| I1 no unacknowledged pair is cut | TC-NEED-022, 023 |
| I2 all or nothing | TC-NEED-045, 046, 049 |
| I3 one link per pair | TC-NEED-034, 050 |
| I4 project and company | TC-NEED-030, 033 |
| Known interactions (CONF) | none recorded |

## Review

Depth gate, run on this suite:

| Check | Result |
|---|---|
| Every actor goal has a journey | J1: TC-NEED-001, 002 · J2: 003, 004, 008 · J3: 005, 006 · J4: 007 · J5: 009, 010 |
| §8 has entries and cross-feature techniques are used | yes (scenario, foreign state, concurrent pairs) |
| Every rule and calculation asserts a business effect, figures worked | W-1…W-4 |
| Field layer at most a third | 2 of 56 (4 %) |
| P1 cases assert more than a message | yes |
| Every §8 row has a case or a reason | yes; three ⚠️ above |
| Every `?` is a case, a deferral or a question | Q-8 deferred; Q-4, Q-5, Q-6 are questions with no case asserting them |

| # | Finding | Severity | Where |
|---|---|---|---|
| 1 | The spec and contract promise `403` to someone without `issue:write`; no role can get it | minor | Q-1, TC-NEED-030 |
| 2 | AC9 gives each release its own next version and date; the CLI has no flag for a `--with` release's | major | Q-7 |
| 3 | A needed issue done and with no stack matches two rows of the spec's "why" table | minor | Q-4 |
| 4 | The note rule does not say what a held-back needing issue in an added release does | minor | Q-5 |
| 5 | Whether **Cut without them** survives a change of sections is unsaid | minor | Q-6 |
| 6 | The audit row of a joint cut that holds a pair, and the field's shape, are unsaid | minor | Q-3, TC-NEED-029 |
