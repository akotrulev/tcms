## Test Cases: Cut a release

**Source**: `docs/specs/2026-12-20-cut-a-release-design.md` AC1–AC18, J1–J3 — basis `docs/test-cases/041-cut-a-release-basis.md`
**Test plan**: `docs/test-plans/041-cut-a-release.md` v1; `TP-001`–`TP-058` carried out here
**Coverage**: full
**Techniques applied**: use-case (J1–J5: main, alternates, exceptions), decision tables, calculation (the split, counts,
next version), BVA on the limit and on 0/1 issues, state transition and state table, role × action, EP, def-use,
chains and foreign state, concurrent pairs
**Balance**: journeys 9 · rules and calculations 28 · states and permissions 12 · data, interaction, concurrency 13 · field 3 (65 cases; field 5 %); P1 41, P2 21, P3 3; positive 43, negative 22
**Generated**: 2026-12-22 (written before the behaviour; nothing was run)

### Setup (shared preconditions — run once before the suite)

- **Environment**: a local stack from the commit under test (plan 041 complete): `docker compose up --build`, API
  `$API=http://localhost:8080/api/v1`, web `http://localhost:5173` (`npm run dev`), `curl`, `jq`, `psql`, `tcms` and the
  MCP server built from `packages/`. `ASYNC_BUDGET = 90 s` (the outbox interval plus a margin) `#assumption`, polled.
- **People**: **Mara** (Manager), **Milo**, **Nora**, **Olga** (Members), **Cora** (Company Admin), **Zed** (in the company,
  no project grant); **Uma**, Manager of a second company **Umbra**.
- **Credentials**: `Mara-A`, `Milo-A` (assistant tokens); `CI` (a CI credential of the case's project).
- **SHOP** — a project **of the case's own** (a cut is not undone), key `SHP`, holding: stacks **Backend** (open `2.4.0`)
  and **Frontend** (open `1.0.0`); areas, in list order, **Checkout**, **Payments**, **Search**; audiences, in list order,
  **Shoppers**, **Staff**; no project settings changed (limit 9). Mara manages it; Milo, Nora, Olga are Members.
- **R-SHOP** — SHOP plus these issues, created in this order, all on Backend:

| Key | Type · parent | In 2.4.0 | Audience · area | Summary |
|---|---|---|---|---|
| SHP-1 | story | in | Shoppers · Checkout | Pay with a saved card |
| SHP-2, SHP-3 | tasks of SHP-1 | in | — | — |
| SHP-4 | bug | in | Shoppers · Checkout | — |
| SHP-5 | task | in | Shoppers · Payments | — |
| SHP-6 | task | in | Staff · Payments | Refunds show the card used |
| SHP-7 | task | in | none · Checkout | — |
| SHP-8 | task | in | Shoppers · none | — |
| SHP-9 | task | in | none · none | — |
| SHP-10 | task | targets | Shoppers · Checkout | — |
| SHP-11 | task | targets | Staff · Payments | — |

  Titles are `Card <key>`. For testing: **SHP-1, 4, 5, 6, 7, 8, 9** (7); targeting: **SHP-10, 11** (2).
- **Recipes**: **IN(issue)** = `PATCH /issues/{key}` `{stackId}`, then `POST …/release/include` · **TARGET(issue)** =
  `PATCH` `{stackId, release:"TARGET"}` · **OUT** = `POST …/release/exclude` · **BULK(n, area, audience, parent)** = `n`
  tasks (stories when the parent is an epic), created one after another, then **IN** · **PREVIEW(r)** =
  `GET /releases/{r}/cut-preview` · **CUT(r, hold, version, date)** = `POST /releases/{r}/cut` with `seenKeys` = the keys of
  a PREVIEW taken just before, `holdBack`, `nextVersion`, `nextTargetDate` (`null` when not given) · **CONTENTS(r)** =
  `GET /releases/{r}/contents`.
- **Environment needs** (SQL as the Postgres superuser; never count as `tcms_owner`): **E-MARK** write a waiting mark
  (`issue.merge_waiting`), an unconfirmed value, `proposed_area` or `sort_requested_at`; **E-CLOSED** mark a cut release
  closed (F10 is not built); **E-NOSET** delete the project's settings row; **E-HOLD** hold the cut's transaction open:
  in `psql`, `BEGIN; SELECT id FROM issue WHERE id='<id of an issue that only targets>' FOR UPDATE;`, send the cut (it
  waits), send the other write, then `COMMIT`; **E-TTY** a shell with no terminal (`… | tcms …`).
- **Parts notation**: `9·3` = part 1 holds 9 issues for testing, part 2 holds 3, in the split's order.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta from Setup) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|----------------------------------|-------|-----------------|-----------|
| TC-CUT-001 | A Manager cuts from the board, holds one issue back, and testers get the release as confirmed | P1 | positive | use-case (main) | `docs/specs/2026-12-20-cut-a-release-design.md` J1, AC1, AC2, AC3 · TP-001, TP-004 | R-SHOP; SHP-1…9 Done | 1. Mara opens the board and presses **Cut** in the head of Backend's group in **In release** → the cut page, header Backend `2.4.0`, next version `2.5.0` proposed, no date<br>2. Reads the list → 7 issues, footer "7 go to testing, 0 held back, 2 move to the next release"<br>3. Ticks **Hold back** on SHP-4 → "6 go to testing, 1 held back, 2 move to the next release"<br>4. Presses **Cut release** | She lands on `2.4.0`, shown Cut, by Mara, now. It lists SHP-1 (tasks SHP-2, 3), 5, 6, 7, 8, 9. Releases shows Backend's one open release `2.5.0`, no date, holding SHP-4 (in) and SHP-10, 11 (targeting). Frontend `1.0.0` is untouched | W-1 |
| TC-CUT-002 | A Manager cuts from the release page with her own version and date | P2 | positive | use-case (alternate) | `docs/specs/2026-12-20-cut-a-release-design.md` J1, AC1 · TP-004 | R-SHOP | 1. Mara opens `2.4.0` → **Cut** is there; presses it<br>2. Types next version `3.0.0`, target date `2027-01-15`<br>3. **Cut release** | `2.4.0` is Cut by Mara; Backend's open release is `3.0.0` with target date 2027-01-15, holding SHP-10, 11 as targeting; no `2.5.0` exists | `3.0.0`, `2027-01-15` |
| TC-CUT-003 | The list changes while the Manager reads it: the first confirm is refused, the second cuts what she then sees | P1 | negative | use-case (exception) | `docs/specs/2026-12-20-cut-a-release-design.md` J1, AC6 · TP-001, TP-024 | R-SHOP; Mara on the cut page | 1. Mara ticks **Hold back** on SHP-4<br>2. Milo creates SHP-12 and does **IN**<br>3. Mara presses **Cut release** → notice that the release changed; the list reloads with SHP-12; SHP-4 is still ticked; `2.4.0` still Open<br>4. **Cut release** again | `2.4.0` is Cut with SHP-1, 5, 6, 7, 8, 9, 12 (7); SHP-4 is in `2.5.0`; one open release on Backend | W-1 |
| TC-CUT-004 | A Manager adds merged work that was waiting, then cuts it | P1 | positive | use-case (alternate) | `docs/specs/2026-12-20-cut-a-release-design.md` J1, AC4 · TP-009, TP-052 | R-SHOP; E-MARK: SHP-12 (Backend, not in a release) waits `NEEDS_SECOND_PERSON`, SHP-13 (no stack) waits `NEEDS_STACK` | 1. Open the cut page → **Waiting outside this release** lists SHP-12 and SHP-13, each with why<br>2. **Add to release** on SHP-12 → it joins the list<br>3. **Add to release** on SHP-13, choosing Backend → it joins<br>4. **Cut release** | `2.4.0` is Cut with 9 issues for testing: the 7 plus SHP-12 and SHP-13; neither carries a waiting mark; the waiting list was empty before confirming | — |
| TC-CUT-005 | A release goes through testing while the next one is built and cut: owners stay with their areas | P1 | positive | use-case (long) | `docs/specs/2026-12-20-cut-a-release-design.md` J3, AC11, AC14, AC18, AC8 · TP-006, TP-007 | R-SHOP | 1. Mara cuts `2.4.0` → open `2.5.0`<br>2. Nora takes Checkout with **Me**, Milo takes Payments<br>3. Milo moves SHP-4's area to Payments → the page shows it under Payments; 7 issues still<br>4. A merge completes new task SHP-12 (Checkout) → it is in `2.5.0`, not `2.4.0`<br>5. New task SHP-13 (Search) does **IN**<br>6. Mara opens the cut page of `2.5.0` → "Backend 2.4.0 is still in testing"<br>7. Cuts; targeting SHP-10, 11 move on to `2.6.0` | `2.5.0` is Cut with SHP-12 and SHP-13; its Checkout owner is Nora (carried), Search has none; `2.4.0` is unchanged (7 issues, owners Nora and Milo); Backend's open release is `2.6.0` | — |
| TC-CUT-006 | A tester finds their areas in two clicks and the link reopens the same view | P1 | positive | use-case (main) | `docs/specs/2026-12-20-cut-a-release-design.md` J2, AC10 · TP-002, TP-020 | R-SHOP cut; Checkout owner Nora, Payments Milo, No area nobody | 1. Nora opens **Releases** → `2.4.0` → total 7<br>2. Presses **Mine** → SHP-1, 4, 7 only, total 3, and the address holds the choice<br>3. Opens that address in a new tab → the same 3<br>4. Searches `SHP-2` (a task under SHP-1) | Steps 2–3 as stated; step 4: `open question: Q-6 does search match a task listed under its story?` | W-2 |
| TC-CUT-007 | A Member takes an area, and sees why when the save is refused | P1 | positive | use-case (main + exception) | `docs/specs/2026-12-20-cut-a-release-design.md` J3, AC11 · TP-003 | R-SHOP cut; Checkout owner Nora | 1. Milo opens `2.4.0`, Payments' owner control → **Me** → Milo shows on Payments under Shoppers and under Staff<br>2. In a second tab Cora removes Olga's project access<br>3. Milo, without reloading, picks Olga on Checkout | Step 3: the save is refused, Checkout shows Nora again with why; `CONTENTS` reads Checkout Nora, Payments Milo | — |
| TC-CUT-008 | A Manager changes how large a part may be, and only the next cut follows | P1 | positive | use-case (main) | `docs/specs/2026-12-20-cut-a-release-design.md` AC12, AC13 · TP-017, TP-053 | SHOP; BULK(10, Checkout) cut as `2.4.0` (parts `9·1`); then BULK(10, Checkout) in `2.5.0` | 1. Mara sets Settings → Stacks → "Split an area with more than **4** issues"<br>2. Cuts `2.5.0`<br>3. Opens both releases | `2.5.0`: Checkout `4·4·2`. `2.4.0`: still `9·1` | W-3 |
| TC-CUT-009 | From the command line a Manager cuts, and a Member's assistant reads and arranges the result | P1 | positive | use-case (main) | `docs/specs/2026-12-20-cut-a-release-design.md` AC15 · TP-034, TP-033, TP-036, TP-037 | R-SHOP; a token holding `release:cut`, minted by Cora (Q-7) | 1. `tcms release cut Backend --hold SHP-4 --next-version 2.6.0 --next-date 2027-01-15 --yes` with that token → prints the preview, then the result<br>2. With `Milo-A`: `tcms release show Backend 2.4.0` → grouped as the page: Shoppers, Staff, No audience; areas inside; SHP-2, 3 under SHP-1<br>3. `tcms release area` sets Checkout owner Milo, name `Card flows`<br>4. `tcms release move-part` moves SHP-7 to part 2 | `2.4.0` Cut, 6 issues; `2.6.0` open with date 2027-01-15 holding SHP-4, 10, 11. The page shows Checkout part 1 "Card flows", owner Milo (SHP-1), and part 2 (SHP-7) | syntax of `area` and `move-part`: `tcms help` |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CUT-010 | Only a holder of `release:cut` previews and cuts | P1 | negative | role × action | `docs/specs/2026-12-20-cut-a-release-design.md` AC1 · TP-012, TP-013, TP-014 | R-SHOP; rows: Milo, `Mara-A`, `Milo-A`, `CI`, no session | PREVIEW and CUT as each, then read `2.4.0` as Mara | Milo, `Mara-A`, `Milo-A`, `CI`: `403` both. No session: `401`. In every row `2.4.0` is Open with the same 9 issues and Backend has no second release | 5 rows |
| TC-CUT-011 | Manager, Company Admin and Instance Admin can each cut | P1 | positive | role × action | `docs/specs/2026-12-20-cut-a-release-design.md` AC1 · TP-004 | rows: Mara, Cora, instance admin; R-SHOP each | PREVIEW, CUT | `200`; `cutBy` is the caller; one new open `2.5.0` | 3 rows |
| TC-CUT-012 | A Member is offered no Cut button | P2 | negative | role × screen | `docs/specs/2026-12-20-cut-a-release-design.md` AC1 · TP-018 | R-SHOP; Milo | Open the board and `2.4.0`; type the cut page's address | No **Cut** in either place; the address shows no confirm; `2.4.0` stays Open | — |
| TC-CUT-013 | Before confirming, the Manager sees every issue that goes, grouped and counted | P1 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC2 · TP-008 | R-SHOP | PREVIEW as API and as the cut page | Issues, in order: Shoppers → Checkout SHP-1, 4; Payments SHP-5; No area SHP-8 → Staff → Payments SHP-6 → No audience → Checkout SHP-7; No area SHP-9. Counts 4 / 1 / 2, total 7; `targetingCount` 2; SHP-10, 11 are not listed; `nextVersion` `2.5.0`; `releaseAreas` empty; every `part` 1. Nothing changed | W-1 |
| TC-CUT-014 | A story and its tasks count once, and only work that is in goes to testing | P1 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC2, AC3 · TP-005, TP-021 | SHOP; rows below, story SHP-1, task SHP-2; epic SHP-3 over the story | PREVIEW, CUT, CONTENTS per row | (a) story in, task in: list SHP-1 with SHP-2 under it; both stay.<br>(b) story in, task targets: list SHP-1 alone; SHP-2 moves to `2.5.0` still targeting; `targetingCount` 0 (`#assumption` Q-3).<br>(c) story targets, task in: list SHP-2 on its own; SHP-1 moves; `targetingCount` 1.<br>(d) story in no release, task in: list SHP-2 on its own.<br>(e) story in, task in no release: list SHP-1 with no task; SHP-2 stays in no release.<br>In no row is the epic listed | 5 rows |
| TC-CUT-015 | Holding back one issue moves it to the next release, still done | P1 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC3 · TP-005 | R-SHOP; SHP-5 Done | CUT(`2.4.0`, hold `[SHP-5]`) | SHP-5 is in `2.5.0`, in (not targeting), status Done; not in `2.4.0`. `2.4.0` lists 6: SHP-1, 4, 6, 7, 8, 9. `2.5.0`: 1 in, 2 targeting | W-4 |
| TC-CUT-016 | Holding back a story takes its tasks in the release with it | P1 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC3 · TP-005 | R-SHOP; SHP-12, a third task of SHP-1, in no release | CUT(`2.4.0`, hold `[SHP-1]`) | SHP-1, 2, 3 are in `2.5.0`, in; SHP-12 still in no release; `2.4.0` lists SHP-4…9 (6) | — |
| TC-CUT-017 | With everything held back the release cannot be cut | P1 | negative | BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC7, AC3 · TP-011 | R-SHOP | 1. On the cut page tick **Hold back** on all 7<br>2. Confirm<br>3. CUT(`2.4.0`, hold all 7) as API | Page: nothing is cut and it says why (nothing left to cut). API: `422 release-empty`; `2.4.0` Open, all 9 issues where they were, no `2.5.0` | — |
| TC-CUT-018 | A release with nothing in it cannot be cut; one issue is enough | P1 | negative | BVA 0 · 1 | `docs/specs/2026-12-20-cut-a-release-design.md` AC7 · TP-011, TP-053 | SHOP; rows: (a) no issue; (b) only a targeting task; (c) one task in | PREVIEW; open the board and the cut page; CUT | (a) preview `200`, no issue; board **Cut** disabled "Nothing to cut"; page "Nothing to cut"; CUT `422 release-empty`. (b) the same, `targetingCount` 1, the task still targets `2.4.0`. (c) cut: `2.4.0` lists 1 issue, `2.5.0` open | 3 rows |
| TC-CUT-019 | Only a listed issue can be held back | P2 | negative | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC3 · TP-024, TP-047 | R-SHOP; rows: `[SHP-2]` (a task under its story), `[SHP-10]` (targeting), `[SHP-99]` | CUT with that `holdBack` | `400`; nothing changed | 3 rows |
| TC-CUT-020 | The next version is the proposed one, or the Manager's, and never one the stack holds | P1 | positive | calculation + EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC1 · TP-004, TP-047 | SHOP with one task in; rows below | CUT with `nextVersion` | open `2.4.0`, null → `2.5.0`. open `2.4`, null → `2.5`. open `2024-R3`, null → `2024-R3-next`. an earlier release `2.5.0` held, null → `2.6.0`. typed `2.4.0` → `409 release-version-taken`. held `3.0.0-RC`, typed `3.0.0-rc` → `409`. Every `409` leaves `2.4.0` Open and no new release | W-5 |
| TC-CUT-021 | The confirmation names the merged work waiting for this stack and for none | P2 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC4 · TP-009 | R-SHOP; E-MARK: SHP-12 Backend `NEEDS_SECOND_PERSON`, SHP-13 no stack `NEEDS_STACK`, SHP-14 Backend `MOVE_NOT_ALLOWED`, SHP-15 Frontend, SHP-16 deleted | PREVIEW | `waiting` is exactly SHP-12, SHP-13 (`stackId` null), SHP-14, each with its reason; SHP-15, 16 absent | 5 rows |
| TC-CUT-022 | What needs a look is counted and leads to those issues, and none of it blocks the cut | P1 | positive | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC5 · TP-010, TP-052 | R-SHOP; E-MARK: unconfirmed area on SHP-4, unconfirmed summary on SHP-5, `proposed_area` `Gift cards` on SHP-8, SHP-6 waiting to be sorted | 1. Open the cut page<br>2. Press each count in **Needs a look**<br>3. **Cut release** | No area 2 (SHP-8, 9) · no audience 2 (SHP-7, 9) · unconfirmed 2 (SHP-4, 5) · proposed area 1 (SHP-8) · waiting to be sorted 1 (SHP-6); each count filters the list to those keys. The cut succeeds with all 7 | W-6 |
| TC-CUT-023 | Any change to which issues would be tested refuses the confirm | P1 | negative | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC6 · TP-024 | R-SHOP, SHP-1…9 Done; PREVIEW kept; rows: (a) SHP-12 does IN; (b) **OUT** SHP-4; (c) SHP-4 moved out of Done; (d) SHP-4 deleted; (e) SHP-10 does IN; (f) SHP-5 made a child of SHP-1 | Make the change, then CUT with the kept `seenKeys` | `409 release-changed`; `2.4.0` Open, no `2.5.0`, every issue as the change left it | 6 rows |
| TC-CUT-024 | Editing a title, area or audience does not refuse the confirm | P1 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC6 · TP-024 | R-SHOP; PREVIEW kept | Rename SHP-4 to `Card declined twice`; move SHP-5 to area Search; then CUT with the kept `seenKeys` | `200`; `2.4.0` lists the new title, and SHP-5 under Search with a Search part | — |
| TC-CUT-025 | Where two refusals apply, the first in the cut's order is given | P3 | negative | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC6, AC7 · TP-047 | R-SHOP; rows: (a) release already cut and stale `seenKeys`; (b) stale `seenKeys` and version `2.4.0`; (c) all held back and version `2.4.0` | CUT | (a) `422 release-not-open` (b) `409 release-changed` (c) `422 release-empty` | plan §2 steps 1–4 |
| TC-CUT-026 | Areas of 9, 10 and 19 issues split at the default limit of 9 | P1 | positive | BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC12 · TP-016, TP-042, TP-045, TP-046 | SHOP, E-NOSET; Shoppers, no parents: BULK(9, Checkout), BULK(10, Payments), BULK(19, Search), BULK(10, none) | 1. Cut page → "will split" on the large areas<br>2. CUT, CONTENTS | Checkout `9` (no split) · Payments `9·1` "will split into 2 parts" · Search `9·9·1` (3 parts) · No area `9·1`. 8 release areas; lowest numbers in part 1; every one of 48 issues in exactly one part | W-7 |
| TC-CUT-027 | Twelve issues without a parent split 9 and 3 | P2 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC12 · TP-042 | SHOP; BULK(12, Checkout) | CUT | Checkout `9·3`: first nine numbers, then the last three | W-7 |
| TC-CUT-028 | Issues of one epic stay together where they fit, and are cut across parts only when they cannot | P1 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC12 · TP-043, TP-044, TP-046 | SHOP; limit 9; epics E then F; stories of each in Checkout; rows below | CUT | (a) E 5, F 5, 2 loose → `5·7`. (b) E 4, F 11 → `9·6` (part 1 = 4 of E, 5 of F). (c) E 5, F 5 → `5·5`. (d) E 8, F 2 → `8·2`, not `9·1`. (e) E 11 → `9·2`. (f) E 4, F 20 → `9·9·6`. (g) a story S not in the release with 5 tasks in, and E 5 stories → `5·5` | W-7 |
| TC-CUT-029 | The split orders by audience, then parent, then number | P1 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC12 · TP-046 | SHOP; limit 9; rows below, all Checkout | CUT, CONTENTS | (a) two loose tasks created first, then epic E with 8 stories → part 1: the 8 stories and the first loose task; part 2: the second. (b) E with 6 Shoppers and 6 Staff stories → `6·6`. (c) 6 Shoppers and 6 Staff loose → `9·3` (one limit for the area, not per audience). (d) 5 no-audience created first, then 5 Staff, loose → part 1: the 5 Staff and 4 no-audience; part 2: 1 no-audience | W-7 |
| TC-CUT-030 | A story with many tasks is one issue against the limit | P2 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC12 · TP-016 | SHOP; 9 stories in Checkout, each with 3 tasks in | CUT | Checkout `9`, one part; 27 tasks listed under their stories | W-7 |
| TC-CUT-031 | Holding back brings an area under the limit before it is split | P1 | positive | calculation | `docs/specs/2026-12-20-cut-a-release-design.md` AC12, AC3 · TP-005, TP-016 | SHOP; BULK(10, Checkout) | 1. Cut page: "will split into 2 parts"<br>2. **Hold back** the first → the mark goes (`#assumption` Q-12)<br>3. Cut | `2.4.0` Checkout `9`, one part; the held one is in `2.5.0` | W-7 |
| TC-CUT-032 | The limit 1, 100 and Never split each split as set | P1 | positive | BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC12, AC13 · TP-017, TP-045, TP-046 | SHOP per row; Settings limit set first | CUT | limit 1, 3 loose → `1·1·1`. limit 1, epic with 3 stories → `1·1·1`. limit 100, 100 → `100`. limit 100, 101 → `100·1`. Never split, 30 → `30` | 5 rows; W-7 |
| TC-CUT-033 | A Manager's limit is stored, kept, switched off and refused out of range | P2 | positive | EP + BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-017, TP-053 | SHOP; rows: `1`, `100`, `null`, field absent after `4`, `0`, `101` | `PUT /projects/{id}/settings` per row (a whole, otherwise unchanged body), then `GET`; then save Settings → Review | `1`, `100`, `null` stored and read back; absent keeps `4`; `0`, `101` `400` and the stored value stays; the Review save keeps the limit. Page: **Never split** reads and writes `null` | 6 rows |
| TC-CUT-034 | A Member cannot change the limit | P2 | negative | role × action | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-017 | SHOP | Milo `PUT`s `releaseAreaLimit: 2` | `403`; Mara reads 9 | — |
| TC-CUT-035 | An area starts with its owner from the stack's previous cut, when that person is still here | P1 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC11 · TP-006 | SHOP; cut Backend `2.4.0` first (12 in Checkout, one in Payments, one with no area) with owners Checkout p1 Nora, p2 Milo; Payments Olga; No area Milo; also a Frontend cut with Search owner Nora. Then remove Olga's project access. Into `2.5.0`: BULK(12, Checkout), one each in Payments, no area, Search | Cut the next release; CONTENTS | Checkout p1 Nora, p2 Milo; Payments none (Olga gone); No area Milo; Search none (new on Backend; Frontend's owner is not used); no part has a name (`#assumption` Q-11) | — |
| TC-CUT-036 | Only the latest earlier cut or closed release gives owners | P2 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC11 · TP-006 | rows: (a) two earlier cuts: the first with Payments Nora, the second's Payments owner cleared; (b) one earlier cut, then closed (E-CLOSED), Payments Milo; (c) one earlier cut with Checkout unsplit, owner Nora; now 10 issues | Cut the next release | (a) none (b) Milo (c) p1 Nora, p2 none | 3 rows |
| TC-CUT-065 | A stack is cut while earlier releases are still in testing, and the confirmation names them | P1 | positive | state transition | `docs/specs/2026-12-20-cut-a-release-design.md` AC18 · TP-007 | SHOP; Backend `2.4.0` and `2.5.0` cut with one task each, `2.4.0` then closed (E-CLOSED); one task in `2.6.0` | Open the cut page of `2.6.0`; CUT | It names `2.5.0` as still in testing and not `2.4.0`; the cut succeeds; `2.5.0` stays Cut, `2.7.0` is open | — |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CUT-037 | Each operation answers by the release's state | P1 | negative | state table | `docs/specs/2026-12-20-cut-a-release-design.md` AC1, AC11, AC13, AC8 · TP-004, TP-029, TP-050 | R-SHOP; rows: `2.4.0` Open, Cut, Closed (E-CLOSED) | PREVIEW, CUT, CONTENTS, `PUT …/areas`, `PUT …/issues/SHP-5/part` `{part:1}` | Open: preview, cut, contents `200`; areas, part `422 release-not-cut`. Cut: preview, cut `422 release-not-open`; contents, areas, part `200`. Closed: preview, cut `422 release-not-open`; contents `200`; areas, part `422 release-frozen`. No refusal changes anything | 3 × 5 |
| TC-CUT-038 | Work done after the cut joins the new release, never the cut one | P1 | positive | state transition | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-025 | R-SHOP cut | 1. New task SHP-12: **IN**<br>2. New task SHP-13: move to Done on the board<br>3. A signed merged delivery for SHP-14 (038's SEND)<br>4. SHP-15: **TARGET** | SHP-12, 13, 14 are in `2.5.0`, SHP-15 targets it (step 3 within `ASYNC_BUDGET`); `2.4.0` still lists exactly its 7 | — |
| TC-CUT-039 | An issue of a cut release cannot change stack or release, become an epic or be deleted | P1 | negative | state table | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-026, TP-027, TP-055, TP-058 | R-SHOP cut; rows: SHP-4 and task SHP-2 | `PATCH {stackId: Frontend}`; `PATCH {release:"NONE"}`; `PATCH {release:"TARGET"}`; `DELETE`; `POST …/release/include`; `…/exclude`; on SHP-4 also change type to Epic | Each `422 release-frozen`; the issue keeps stack, release, type; `2.4.0` still lists 7 with SHP-2 under SHP-1 | 2 × 6 + 1 |
| TC-CUT-040 | Status moves and a closed release leave the cut list alone | P2 | positive | state transition | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-056 | R-SHOP cut | Move SHP-4 to In progress, back to Done; repeat with `2.4.0` closed (E-CLOSED) | SHP-4 stays in `2.4.0` in every step; 7 listed | — |
| TC-CUT-041 | A cut release's version and target date cannot be edited | P2 | negative | state table | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-057 | R-SHOP cut | `PATCH /releases/{id}` `{version:"2.4.1"}`, then `{targetDate:"2027-01-01"}` | `422 release-frozen` both; unchanged | — |
| TC-CUT-042 | Changing the parent of an issue in a cut release | P1 | negative | state table (`?` cell) | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-026 · `#assumption` Q-2 | R-SHOP cut; rows: SHP-5 made a child of SHP-1; SHP-2's parent cleared | `PATCH {parentKey}`; CONTENTS | `open question: Q-2 is it refused, and if not do the listed rows change?` | 2 rows |
| TC-CUT-043 | A Member gives, takes and clears an area's owner | P1 | positive | state transition + role | `docs/specs/2026-12-20-cut-a-release-design.md` AC11 · TP-029, TP-030 | R-SHOP cut; Milo | 1. `PUT …/areas` Payments p1 `{ownerId: Milo}`<br>2. the same with Nora<br>3. with `null`<br>4. as `Milo-A`, with Milo<br>5. with Zed, then with a Umbra user's id<br>6. as `CI` | 1–4 `200` and CONTENTS shows that owner, then none, then Milo. 5 `400`, 6 `403`; the owner stays Milo | — |
| TC-CUT-044 | An owner who leaves the project stays named until replaced | P2 | positive | foreign state | `docs/specs/2026-12-20-cut-a-release-design.md` AC11 · TP-029 | R-SHOP cut; Payments Olga | Remove Olga's access; CONTENTS; then set Nora | Olga still shown, then Nora; `PUT` with Olga again → `400` | — |
| TC-CUT-045 | A Member moves an issue between parts and makes a new one | P1 | positive | state transition | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-032 | SHOP cut with BULK(12, Checkout): `9·3`; p2 owner Nora, name `Edge cases`; Milo | 1. Move the first issue to part 2 → `8·4`<br>2. Move one to part 3 (highest + 1) → it exists, no owner, no name<br>3. Move one to part 5<br>4. Move all of part 3 back to 1 | 1, 2 `200`; 3 `400`, unchanged; 4: part 3 is gone, CONTENTS shows parts 1 and 2 (`8·4`), part 2 still Nora, "Edge cases" | W-8 |
| TC-CUT-046 | A move is only for an issue the release tests | P2 | negative | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-032, TP-050 | R-SHOP cut; rows: SHP-2 (task under story), SHP-10 (moved on), `SHP-99` | `PUT …/issues/{key}/part {part:2}` | SHP-2 `422 not-a-release-issue`; SHP-10, SHP-99 `404`; nothing changed | 3 rows |
| TC-CUT-047 | An emptied part takes its name and owner with it, and the others keep their numbers | P2 | positive | state transition | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-032 | SHOP cut with BULK(19, Checkout): `9·9·1`; p2 named `Middle`, owner Nora | 1. Move all nine of part 2 to part 1; open the page<br>2. Move one to part 4<br>3. Move one to part 2 | 1: parts 1 and 3 remain, numbered 1 and 3, `Middle` and Nora are gone; heading `open question: Q-5`. 2: part 4 exists, no name or owner. 3: `open question: Q-5 is an emptied number a part again, or 400?` | — |
| TC-CUT-048 | Another company, or a person with no grant, reaches nothing | P1 | negative | role × action | `docs/specs/2026-12-20-cut-a-release-design.md` AC17 · TP-015, TP-029 | R-SHOP; rows: Uma, Zed; release Open, then Cut by Mara | All five operations | `404` in every cell, both states; Mara's release is unchanged; Uma's own releases list shows none of it | 2 × 5 × 2 |

#### Data · Interactions · Temporal · Concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CUT-049 | The cut release's page groups by audience, then area, with summaries | P1 | positive | checklist | `docs/specs/2026-12-20-cut-a-release-design.md` AC9 · TP-019, TP-021 | R-SHOP cut | Open `2.4.0` | Sections Shoppers (4), Staff (1), No audience (2). Shoppers: Checkout, Payments, No area (last). No audience: Checkout, No area. SHP-1 and 6 show their summary, SHP-4 none; SHP-2, 3 collapsed under SHP-1; header Cut by Mara with the time | W-2 |
| TC-CUT-050 | Filters and search combine, show counts, and live in the address | P2 | positive | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC10 · TP-020, TP-054 | R-SHOP cut; owners as TC-CUT-006 | Apply each row; reload | audience Shoppers → 4 · area Payments → 2 · owner Milo → 2 · owner Nobody → 2 (SHP-8, 9) · search `saved card` → SHP-1 (summary) · `Refunds` → SHP-6 (summary) · `Card SHP-7` → 1 (title) · `SHP-4` → 1 (key) · Shoppers + Checkout → 2 · Shoppers + Checkout + Milo → "No issue matches", **Clear** → 7. Each survives the reload | W-2 |
| TC-CUT-051 | One area under two audiences has one owner; a closed or imported release is still readable | P2 | positive | decision table | `docs/specs/2026-12-20-cut-a-release-design.md` AC9, AC11 · TP-054 | rows: (a) R-SHOP cut; (b) the same closed (E-CLOSED); (c) an imported closed release with no release areas | Open the page; in (a) change Payments' owner under Staff | (a) both Payments groups show the new owner. (b) grouped as before, no owner control. (c) one part per area, no owner | 3 rows |
| TC-CUT-052 | Correcting an area or audience after the cut moves the issue, and correcting it back restores its part | P1 | positive | def-use | `docs/specs/2026-12-20-cut-a-release-design.md` AC14 · TP-022, TP-048 | SHOP cut with BULK(12, Checkout) and one Payments task; Nora owns Checkout p2 | Rows: move the 11th to Payments; then back; change its audience to Staff; move the Payments task to Search (not in the release); set Search's owner | Under Payments p1; back in Checkout p2 with Nora; under Staff, still p2; under Search p1, nobody (Payments is not shown while empty); the owner is stored. The set of keys is unchanged throughout | W-8 |
| TC-CUT-053 | A retired area's issues read as No area | P2 | positive | foreign state | `docs/specs/2026-12-20-cut-a-release-design.md` AC14 · TP-022 | R-SHOP cut; Payments owner Milo; No area owner Nora | Retire Payments in Settings → Classification; open the page | SHP-5 and 6 are under **No area**, showing Nora; Payments and its owner are not shown; 7 issues | — |
| TC-CUT-054 | Sorting does not write an issue of a cut release | P2 | negative | foreign state | `docs/specs/2026-12-20-cut-a-release-design.md` AC14, AC8 · TP-025 · `#observed SortingService.cs:72` Q-8 | R-SHOP cut; E-MARK: SHP-9 waiting to be sorted | As `Milo-A`: `POST /projects/{id}/sorting/take`, then `…/apply` an area for SHP-9 | SHP-9 is not handed out; apply skips it as `frozen`; its area stays none | — |
| TC-CUT-055 | Every issue's history and the audit trail record the cut | P2 | positive | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC16 · TP-023 | R-SHOP | CUT(hold `[SHP-4]`); read history of SHP-1, 4, 10; the project audit | SHP-1: `issue.release_cut`. SHP-4: `issue.release_held_back`. SHP-10: a new entry that is not `issue.release_cut` (Q-10). One `release.cut` audit event naming Mara. A refused cut adds none | — |
| TC-CUT-056 | The release figures follow the issues the cut moved | P2 | positive | shared data S1 | `docs/specs/2026-12-20-cut-a-release-design.md` AC1, AC8 · TP-004, TP-059 | R-SHOP | Read the release list and burn-up before; CUT(hold `[SHP-4]`); read after `ASYNC_BUDGET` | Before: `2.4.0` 9 in scope, 7 in. After: `2.4.0` 6 and 6; `2.5.0` 3 in scope, 1 in. No issue counted twice or lost | W-4 |
| TC-CUT-057 | A delete or a Move out sent while a cut is running | P1 | negative | concurrent pair (`?`) | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-027 · `#assumption` Q-1 | R-SHOP; E-HOLD on SHP-10; rows: `DELETE` SHP-4; `OUT` SHP-4 | Send the cut, then the write; commit the hold | `open question: Q-1 is the write refused, or the cut?` In no case may `2.4.0` end Cut with a confirmed issue gone | 2 rows |
| TC-CUT-058 | A merge or include arriving during a cut goes to the new release | P1 | positive | concurrent pair | `docs/specs/2026-12-20-cut-a-release-design.md` AC8 · TP-028, TP-049 | R-SHOP; SHP-12 has an open delivering pull request; E-HOLD on SHP-10; rows: merge of SHP-12; include of a new SHP-13; **TARGET** of a new SHP-14 | Send the cut (waits), send the write (waits), commit | Cut `200` with the 7 previewed; SHP-12 and 13 are in `2.5.0`, SHP-14 targets it; none is in `2.4.0` | 3 rows |
| TC-CUT-059 | Two Managers confirm at once: one cuts, the other is told | P1 | negative | concurrent pair | `docs/specs/2026-12-20-cut-a-release-design.md` AC1, AC8 · TP-004, TP-049 | R-SHOP; Mara and Cora both on the cut page; E-HOLD on SHP-10 | Both press **Cut release**; commit | One `200`; the other `422 release-not-open`; Backend has one open release `2.5.0` and one Cut `2.4.0`, `cutBy` the winner | — |
| TC-CUT-060 | The command line cuts nothing without consent or without the right | P1 | negative | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC15, AC1 · TP-035, TP-051 | R-SHOP; rows: (a) token with `release:cut`, no `--yes`, E-TTY; (b) the same on a terminal answering no; (c) `Mara-A --yes`; (d) `--hold` all 7 `--yes` | `tcms release cut Backend` | (a) refuses, sends no cut (b) no cut (c) forbidden (d) the empty-release message. Every row: exit non-zero except (b) as the CLI defines; `2.4.0` Open | 4 rows |
| TC-CUT-061 | An assistant over MCP reads, sets an owner and moves a part, and has no cut | P1 | positive | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC15 · TP-038, TP-039, TP-040, TP-041 | R-SHOP cut; `Milo-A` | 1. List tools and `tcms_write_release`'s actions<br>2. `tcms_read_release` `2.4.0`<br>3. `set-area` Checkout owner Milo<br>4. `move-part` SHP-7 to 2 | 1: no action cuts or previews. 2: the 7 with audience, area, part and owners. 3, 4: the page shows Milo and SHP-7 in Checkout part 2 | — |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|---------------|-------|-----------------|-----------|
| TC-CUT-062 | A part's name is 1 to 60 characters or none | P2 | negative | BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC13 · TP-031, TP-050 | R-SHOP cut; Checkout named `Old` | `PUT …/areas` per value | 1 and 60 characters stored; `null` clears; `""`, 61 characters → `400`, name unchanged | `a` · `a`×60 · `null` · `""` · `a`×61 |
| TC-CUT-063 | A cut body with a bad value changes nothing | P3 | negative | EP + BVA | `docs/specs/2026-12-20-cut-a-release-design.md` AC1, AC3 · TP-047 | R-SHOP | CUT per row | 40-character `nextVersion` cuts (use a second SHOP). `400`, nothing changed: 41 characters · `""` · date `2027-02-30` · `seenKeys` missing · `holdBack` missing | rows |
| TC-CUT-064 | A part or owner value out of shape is refused | P3 | negative | EP | `docs/specs/2026-12-20-cut-a-release-design.md` AC11, AC13 · TP-050 | R-SHOP cut | `PUT …/areas` and `…/part` per row | `400`, nothing changed: `part 0` · `part 9` of unsplit Checkout (`#assumption`, a gap) · `areaId` of Search (no issues) · `ownerId` `"me"` | rows |

### Worked numbers

| Id | Case | Inputs | Working | Expected |
|---|---|---|---|---|
| W-1 | 001, 003, 013 | R-SHOP | for testing: 11 issues − 2 tasks under SHP-1 − 2 targeting = 7; Shoppers SHP-1, 4, 5, 8 = 4; Staff SHP-6 = 1; none SHP-7, 9 = 2 | 4 + 1 + 2 = 7; targeting 2. Hold SHP-4: 6 · 1 · 2. 003: 7 − SHP-4 + SHP-12 = 7 |
| W-2 | 006, 049, 050 | R-SHOP cut; owners Checkout Nora, Payments Milo | Checkout SHP-1, 4, 7 = 3; Payments SHP-5, 6 = 2; No area SHP-8, 9 = 2. summaries only on SHP-1 and SHP-6, titles `Card SHP-n` | Mine (Nora) 3; Milo 2; Nobody 2; Shoppers + Checkout = SHP-1, 4 |
| W-3 | 008 | 10 issues, limit 9, then limit 4 | 10 = 9 + 1; 10 = 4 + 4 + 2 | `9·1`; `4·4·2` |
| W-4 | 015, 056 | R-SHOP, hold one | scope before 7 in + 2 targeting = 9; after, cut 7 − 1 = 6; next 2 targeting + 1 held = 3 | `2.4.0` 6/6; `2.5.0` 1 of 3 in |
| W-5 | 020 | versions | dotted: minor + 1, later segments 0; lone number + 1; anything else `-next`; a taken result is bumped again | `2.5.0`, `2.5`, `2024-R3-next`, `2.6.0` |
| W-6 | 022 | marks on R-SHOP | count per mark over the 7 | 2 · 2 · 2 · 1 · 1 |
| W-7 | 026–032 | limit L; runs in order | ≤ L: one part; else fit current, else new part if it fits an empty one, else fill and continue. 10 = 9 + 1; 19 = 9 + 9 + 1; 12 = 9 + 3; 5 then (5 does not fit 5) then 5 + 1 + 1 = 7; 4 + 5 = 9, 11 − 5 = 6; 4 + 5 = 9, 20 − 5 = 15 = 9 + 6; 101 = 100 + 1; parts for 026: 1 + 2 + 3 + 2 = 8, issues 9 + 10 + 19 + 10 = 48 | as each case states |
| W-8 | 045, 052 | 12 at limit 9 | 9 − 1 = 8, 3 + 1 = 4; the 11th is in part 2 | `8·4`; back to p2 |

### Cleanup (always runs — restore starting state)

- Roll back any open E-HOLD session. Archive or delete the case projects; a cut release cannot be undone or emptied,
  so on a local stack `docker compose down -v` is the reset.
- Revoke `Mara-A`, `Milo-A`, `CI` and Cora's minted token; restore Olga's and Milo's access.

## Coverage Summary

### Journeys and criteria

| Line | Cases | Covered? |
|---|---|---|
| J1 | TC-CUT-001, 002, 003, 004 | ✅ |
| J2 | TC-CUT-006 | ✅ |
| J3 | TC-CUT-005, 007 | ✅ |
| AC1 | TC-CUT-001, 002, 010, 011, 012, 020, 037, 056, 059, 060, 063 | ✅ |
| AC2 | TC-CUT-001, 013, 014 | ✅ |
| AC3 | TC-CUT-001, 014, 015, 016, 017, 019, 031, 063 | ✅ |
| AC4 | TC-CUT-004, 021 | ✅ |
| AC5 | TC-CUT-022 | ✅ |
| AC6 | TC-CUT-003, 023, 024, 025 | ✅ |
| AC7 | TC-CUT-017, 018, 025 | ✅ |
| AC8 | TC-CUT-005, 037, 038, 039, 040, 041, 042, 054, 056, 057, 058, 059 | ✅ |
| AC9 | TC-CUT-049, 051 | ✅ |
| AC10 | TC-CUT-006, 050 | ✅ |
| AC11 | TC-CUT-005, 007, 035, 036, 037, 043, 044, 051, 064 | ✅ |
| AC12 | TC-CUT-008, 026, 027, 028, 029, 030, 031, 032 | ✅ |
| AC13 | TC-CUT-008, 032, 033, 034, 037, 045, 046, 047, 062, 064 | ✅ |
| AC14 | TC-CUT-005, 052, 053, 054 | ✅ |
| AC15 | TC-CUT-009, 060, 061 | ✅ |
| AC16 | TC-CUT-055 | ✅ |
| AC17 | TC-CUT-048 | ✅ |
| AC18 | TC-CUT-005, 065 | ✅ |

### TP rows

| TP | Cases |
|---|---|
| TP-001 | TC-CUT-001, 003 |
| TP-002 | TC-CUT-006 |
| TP-003 | TC-CUT-007 |
| TP-004 | TC-CUT-001, 002, 011, 020, 037, 056, 059 |
| TP-005 | TC-CUT-014, 015, 016, 031 |
| TP-006 | TC-CUT-005, 035, 036 |
| TP-007 | TC-CUT-005, 065 |
| TP-008 | TC-CUT-013 |
| TP-009 | TC-CUT-004, 021 |
| TP-010 | TC-CUT-022 |
| TP-011 | TC-CUT-017, 018 |
| TP-012 | TC-CUT-010 |
| TP-013 | TC-CUT-010 |
| TP-014 | TC-CUT-010 |
| TP-015 | TC-CUT-048 |
| TP-016 | TC-CUT-026, 030, 031 |
| TP-017 | TC-CUT-008, 032, 033, 034 |
| TP-018 | TC-CUT-012 |
| TP-019 | TC-CUT-049 |
| TP-020 | TC-CUT-006, 050 |
| TP-021 | TC-CUT-014, 049 |
| TP-022 | TC-CUT-052, 053 |
| TP-023 | TC-CUT-055 |
| TP-024 | TC-CUT-003, 019, 023, 024 |
| TP-025 | TC-CUT-038, 054 |
| TP-026 | TC-CUT-039, 042 |
| TP-027 | TC-CUT-039, 057 |
| TP-028 | TC-CUT-058 |
| TP-029 | TC-CUT-037, 043, 044, 048 |
| TP-030 | TC-CUT-043 |
| TP-031 | TC-CUT-062 |
| TP-032 | TC-CUT-045, 046, 047 |
| TP-033 | TC-CUT-009 |
| TP-034 | TC-CUT-009 |
| TP-035 | TC-CUT-060 |
| TP-036 | TC-CUT-009 |
| TP-037 | TC-CUT-009 |
| TP-038 | TC-CUT-061 |
| TP-039 | TC-CUT-061 |
| TP-040 | TC-CUT-061 |
| TP-041 | TC-CUT-061 |
| TP-042 | TC-CUT-026, 027 |
| TP-043 | TC-CUT-028 |
| TP-044 | TC-CUT-028 |
| TP-045 | TC-CUT-026, 032 |
| TP-046 | TC-CUT-026, 028, 029, 032 |
| TP-047 | TC-CUT-019, 020, 025, 063 |
| TP-048 | TC-CUT-052 |
| TP-049 | TC-CUT-058, 059 |
| TP-050 | TC-CUT-037, 046, 062, 064 |
| TP-051 | TC-CUT-060 |
| TP-052 | TC-CUT-004, 022 |
| TP-053 | TC-CUT-008, 018, 033 |
| TP-054 | TC-CUT-050, 051 |
| TP-055 | TC-CUT-039 |
| TP-056 | TC-CUT-040 |
| TP-057 | TC-CUT-041 |
| TP-058 | TC-CUT-039 |

### Connections → cases

| Basis line | Cases |
|---|---|
| T1 cut: R1 freeze and open | TC-CUT-001, 011, 059 |
| T1 cut: R2 history and audit | TC-CUT-055 |
| T1 cut: R3 facts (`On failure` `?`) | TC-CUT-056; the retry path is deferred: no hook to fail the projection by hand |
| T2 merge → Done (R4) | TC-CUT-038, 058 |
| T3 area retired (R5) | TC-CUT-053 |
| T4 access removed (R6) | TC-CUT-007, 035, 044 |
| Cut-release state: delete, stack, release, epic | TC-CUT-039, 041 |
| Cut-release state: change parent `?` | TC-CUT-042 (Q-2) |
| Open-while-cut: include, target, merge | TC-CUT-058 |
| Open-while-cut: delete, Move out `?` | TC-CUT-057 (Q-1) |
| Open-while-cut: stack archive `?` | ⚠️ deferred, Q-9: no hold point is stated |
| Waiting-to-be-sorted then cut | TC-CUT-054 (Q-8) |
| S1 membership fields | TC-CUT-015, 056 |
| S2 area, audience, summary | TC-CUT-049, 052 |
| S3 project settings | TC-CUT-033 |
| I1 one open release | TC-CUT-059 |
| I2 the cut list does not change | TC-CUT-039, 057, 058 |
| I3 one part per issue | TC-CUT-026, 045, 052 |
| Known interactions (CONF) | none recorded |

## Review

Depth gate, run on this suite:

| Check | Result |
|---|---|
| Every actor goal has a journey | J1–J5: TC-CUT-001–009 |
| §8 has entries and cross-feature techniques are used | yes (def-use, foreign state, concurrent pairs) |
| Every rule and calculation asserts a business effect, figures worked | W-1…W-8 |
| Field layer at most a third | 3 of 65 (5 %) |
| P1 cases assert more than a message | yes |
| Every §8 row has a case or a reason | yes; two deferrals above |
| Every `?` is a case or a deferral | Q-1, Q-2, Q-5, Q-6 are cases; Q-9 and R3's retry deferred |

| # | Finding | Severity | Where |
|---|---|---|---|
| 1 | AC8 has no rule for a delete or Move out racing the cut; plan §2's lock does not cover them | major | Q-1, TC-CUT-057 |
| 2 | A parent change is not frozen, so a cut release's listed rows can change | major | Q-2, TC-CUT-042 |
| 3 | A Manager has no token that cuts from the command line | major | Q-7 |
| 4 | `targetingCount` and the footer's "k" have two readings | minor | Q-3, Q-4 |

**Not carried here:** `TP-059`–`TP-062` (whole suite, conformance, builds, coverage) are G1's gate, except `TP-059`'s
release figures (TC-CUT-056). Telemetry (span, counter, log line) is not a manual check.
