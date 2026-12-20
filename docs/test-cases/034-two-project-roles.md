## Test Cases: Two project roles

**Source**: `docs/specs/2026-12-12-two-project-roles-design.md` AC1–AC17, J1–J5 — basis `docs/test-cases/034-two-project-roles-basis.md`
**Test plan**: `docs/test-plans/034-two-project-roles.md`, rows `TP-001`–`TP-057` and `TP-060` (the rest are listed under *TP → TC* with why they have no manual case)
**Coverage**: full
**Techniques applied**: use-case (J1–J5 main, 6 further actor goals, alternate and exception paths); decision tables (approval 2×2 for 3 subjects, effective role 3 rows, Manager grant 8 cells); role × action (Member, Manager, Company Admin, assistant, CI credential); state transition 0-switch and invalid transitions on grants and CI credentials; BVA on the Manager count (1, 2) and on field lengths; EP on addresses, first Manager and fields; CRUD and invariant attack on §8; concurrency and temporal checklists
**Balance**: journeys 15 · rules and calculations 35 · states and permissions 10 · connections 10 · field 4 — 74 cases (field 5 %)
**Generated**: 2026-12-20

⚠️ **Read before running:** ~~`TC-ROLE-046`, `047` (Q-1: there is no quarantine folder)~~ → withdrawn 2026-12-20 (034 D20: the owner dropped the quarantine clause); `TC-ROLE-030` (Q-2: review off by default) and `TC-ROLE-069` (Q-3) wait on the product owner.

### Setup (shared preconditions — run once before the suite)

- **Environment**: a running stack built from the commit under test, with a current desktop Chrome and an HTTP client for the API steps. No mail relay: activation links are shown on screen.
- **Companies**: *Northwind* and *Vertex*, provisioned by the operator.
- **Northwind people** (all active unless said):

| Person | Holds |
|---|---|
| Ada | Company Admin, no project grant |
| Mara | Manager of Alpha; on no other project |
| Milo | Member of Alpha |
| Tess, Theo | members of team *QA Guild*; no direct grant |
| Bruno | Manager of Beta; on no other project |
| Owen | Member on every project; Manager of Gamma |
| Nina | on no project |
| Noor | on no project; the one member of team *Floaters*, which holds no grant |

- **Projects**: *Alpha* (Mara; Milo; team *QA Guild* as Member), *Beta* (Bruno), *Gamma* (Owen).
- **Vertex**: Vera (Company Admin), project *Delta* with Manager Vic.
- **Instance**: one Instance Admin, granted by the operator.
- **Alpha content**: suite *Checkout* with cases `ALPHA-C1` (written and submitted by Mara) and `ALPHA-C2`; a plan and a run with one open execution; a document page; an artifact; issues *I-1* and *I-2*; an unpublished release; a saved report; one time entry by Mara and a timesheet of hers awaiting approval.
- **Alpha review policy**: review on for cases, suites and plans; "no approving your own work" on; no peer reviews required.
- **Reset before each case**: grants, team membership and the review policy return to the values above; credentials, invitations and content a case created are removed or revoked.
- **Environment needs**: send two API requests at the same instant; an SSO provider configured for Northwind (`TC-ROLE-036`); create a second throwaway project on demand; an invitation that has expired (a short invitation validity, `TC-ROLE-034`).
- **Named values**: *alpha-ci* = a CI credential Mara creates on Alpha; *mara-bot* = an assistant Mara connects for all her projects.

### Cases

#### Journeys

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|-----------------------|-------|-----------------|-----------|
| TC-ROLE-001 | J1: a Manager adds a person and makes them Manager, and that person can run the project | P1 | positive | use-case (main) | `docs/specs/2026-12-12-two-project-roles-design.md AC4`, AC3 · J1 · TP-001, TP-006 | — | 1. Mara opens Alpha → Settings → People → **Add people**, picks Nina, **Add** → a row *Nina · Member · direct*<br>2. Nina's row menu → **Make Manager** → the row shows Manager<br>3. Nina opens Alpha → Settings and changes the description to `Run by Nina` | The description is saved and Mara sees it. People shows Nina and Mara as Manager. Nina's project list holds Alpha only | Nina |
| TC-ROLE-002 | J1 exception: somebody added meanwhile is not given a second role | P2 | negative | use-case (exception) | `docs/specs/2026-12-12-two-project-roles-design.md AC4` · J1 · TP-001 | Mara has **Add people** open with Nina picked | 1. In another session Ada makes Nina Manager of Alpha<br>2. Mara clicks **Add** | The dialog stays open with "Already on this project as Manager". After reload Nina has one Alpha row, Manager | Nina |
| TC-ROLE-003 | J2: a Manager invites a new person, who appears as an invited Member | P1 | positive | use-case (main) | `docs/specs/2026-12-12-two-project-roles-design.md AC5` · J2 · TP-002, TP-006 | — | 1. Mara → People → **Invite by email**<br>2. Enters the email and name, **Send invitation** | A row *Dana Reed · Member · direct · Invited*; an activation link for the address. The dialog offers no role choice | `dana@acme.test`, `Dana Reed` |
| TC-ROLE-004 | An invited person joins, sees only this project, works in it, and runs it once promoted | P1 | positive | use-case (end to end) | `docs/specs/2026-12-12-two-project-roles-design.md AC5`, AC4, AC14 · TP-007 | Starts where `TC-ROLE-003` ends | 1. Dana opens the link, sets a password, signs in → the project list holds Alpha only<br>2. She edits the title of `ALPHA-C2` → saved<br>3. She changes Alpha's description → no control; the API answers `403`<br>4. Mara → Dana's row → **Make Manager**<br>5. Dana changes the description to `Run by Dana` | Step 1: Beta and Gamma are not listed and answer `404` by URL. Step 5 is saved. People shows Dana as Manager and no longer Invited | Dana |
| TC-ROLE-005 | J3: the only Manager cannot be made a Member | P1 | negative | use-case (exception) | `docs/specs/2026-12-12-two-project-roles-design.md AC6` · J3 · TP-003, TP-006 | Mara is Alpha's only Manager | 1. Mara → People → her row → **Make Member** | Inline on the row: "Mara is this project's only Manager. Make someone else Manager first." After reload she is still Manager and can still open Alpha → Settings and save | — |
| TC-ROLE-006 | After handing over, the old Manager can be made a Member | P1 | positive | use-case (recovery), BVA on Managers (2 → 1) | `docs/specs/2026-12-12-two-project-roles-design.md AC6`, AC4 · TP-039 | Starts where `TC-ROLE-005` ends | 1. Mara makes Milo Manager → two Managers<br>2. Milo makes Mara Member | Milo is the one Manager. Mara is Member: no Add, Invite or row actions, and a settings write answers `403` | — |
| TC-ROLE-007 | J4: a Manager creates a CI credential, sees its secret once, lists it and revokes it | P1 | positive | use-case (main) | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · J4 · TP-004, TP-006 | — | 1. Mara → Alpha → Settings → CI credentials → **Create credential**<br>2. Name `alpha-ci`, no expiry, **Create** → the secret with **Copy** and a warning it will not be shown again<br>3. Copies it, **Done**<br>4. The list shows the row; reopens the page<br>5. **Revoke**, confirms | Step 4: name, created by Mara, created date; the secret appears nowhere. Step 5: the row reads revoked, and a request with the copied secret answers `401` | `alpha-ci` |
| TC-ROLE-008 | A pipeline posts results and keeps an issue for a failure, never deletes, and stops when revoked | P1 | positive | use-case (end to end, hand-off) | `docs/specs/2026-12-12-two-project-roles-design.md AC12`, AC13 · TP-008 | Mara has created *alpha-ci* | 1. With the secret, post a report with one failing test → accepted<br>2. Create an issue for the failure → created<br>3. Comment on it, then change its title and move it<br>4. Delete it → `403`<br>5. Mara revokes *alpha-ci*<br>6. Post the report again | The run and its results are visible to Milo in Alpha, and the issue exists with the new title, column and comment. Step 6 answers `401` and adds no run | report with test `checkout.total` failing |
| TC-ROLE-009 | J5: a new project has its creator as Manager by default | P1 | positive | use-case (main) | `docs/specs/2026-12-12-two-project-roles-design.md AC8` · J5 · TP-005, TP-006 | — | 1. Ada → Projects → **New project** → **First Manager** shows Ada<br>2. Key `EPS`, name `Epsilon`, **Create**<br>3. Opens Epsilon → Settings → People | Ada is listed as Manager (direct). No no-Manager banner | `EPS`, `Epsilon` |
| TC-ROLE-010 | J5 alternate: the chosen person, not the creator, is the Manager | P1 | positive | use-case (alternate) | `docs/specs/2026-12-12-two-project-roles-design.md AC8` · J5 · TP-005 | — | 1. Ada → **New project**, picks Nina as **First Manager**, **Create**<br>2. Nina signs in and opens the project's settings and saves a description | People lists Nina as direct Manager and no direct grant for Ada. Nina's change is saved | `ZET`, `Zeta` |
| TC-ROLE-011 | A person and a team made Member on every project work on old and new projects, and only a Company Admin takes them off | P1 | positive | use-case (over time) | `docs/specs/2026-12-12-two-project-roles-design.md AC9` · J-7 · TP-011 | — | 1. Ada → Teams & roles: grants Nina and team *Floaters* **Member on every project**<br>2. Nina and Noor each open Alpha, Beta, Gamma<br>3. Ada creates project *Eta*; Nina and Noor open it<br>4. Mara opens Alpha → People<br>5. Mara adds Nina and makes her Manager | Steps 2–3: both can edit a case on all four. Step 4: Nina and Floaters shown as from the company, with no row menu. Step 5: Nina runs Alpha and is Member on Beta; the company grant is still in Teams & roles | Nina, Noor |
| TC-ROLE-012 | A Company Admin removes a sole Manager from the company, the project says it has none, and a new one is named | P1 | positive | use-case (exception flow) | `docs/specs/2026-12-12-two-project-roles-design.md AC7` · J-8 · TP-010 | Bruno is Beta's only Manager | 1. Ada removes Bruno from the company → allowed<br>2. Ada opens Beta → People<br>3. Ada adds Nina and makes her Manager | Step 2: "This project has no Manager. A Company Admin can make someone Manager." and no row for Bruno. Step 3: the banner is gone and Nina can save Beta's settings | — |
| TC-ROLE-013 | A Manager's assistant does Member work, is refused Manager work, and loses the project the moment its owner does | P1 | positive | use-case (hand-off) | `docs/specs/2026-12-12-two-project-roles-design.md AC11` · J-10 · TP-009 | *mara-bot* connected; Milo also Manager of Alpha | 1. *mara-bot* edits `ALPHA-C2` → saved<br>2. *mara-bot* changes Alpha's description → `403`<br>3. *mara-bot* reads Beta → `404`<br>4. Milo removes Mara from Alpha<br>5. At once *mara-bot* reads `ALPHA-C2` | Step 1's edit is in the case history; the description is unchanged; step 5 answers `404` (no wait, no sign-out needed) | see Worked numbers |
| TC-ROLE-014 | A Member takes a change from test case to closed run, defect and logged time | P1 | positive | use-case (main) | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · J-6 · TP-013, TP-016 | — | 1. Milo creates suite *Refunds* and a case in it<br>2. Creates a plan with the case and starts a run<br>3. Records a failed result and attaches a screenshot<br>4. Raises an issue from the failure and comments<br>5. Closes the run<br>6. Generates a report of the run<br>7. Logs 1 hour on Alpha | Every step succeeds. The run is closed with 1 failed result, its evidence and its issue link; the report shows the failure; Milo's time shows 1 h | `Refund over limit is refused` |
| TC-ROLE-015 | A Member sees who is on the project and who manages it, and can change nothing | P1 | positive | use-case (main), role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC17`, AC9 · J-11 · TP-012, TP-047, TP-006 `#assumption` OQ1 | — | 1. Milo → Alpha → Settings → People | Rows: Mara · Manager · direct; Milo · Member · direct; QA Guild · Member; Owen · Member · from the company; Ada · from Company Admin. No **Add people**, **Invite by email** or row menu | — |

#### Rules and calculations

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|-----------------------|-------|-----------------|-----------|
| TC-ROLE-016 | A Member creates, edits and deletes cases and suites | P1 | positive | role × action (sample) | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-013 | — | 1. Milo creates a suite and a case<br>2. Edits both<br>3. Deletes both | Each change shows to Mara; after step 3 neither is listed | `Tmp suite`, `Tmp case` |
| TC-ROLE-017 | A Member manages plans and runs, and corrects results and evidence | P1 | positive | role × action (sample) | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-013 | — | 1. Milo creates, edits and deletes a plan<br>2. Starts a run, records Passed, amends it to Failed<br>3. Attaches and then deletes evidence<br>4. Closes the run | The plan is gone; the closed run shows Failed, with the amendment in its history and no evidence | — |
| TC-ROLE-018 | A Member publishes documents, edits artifacts and reads and exports reports | P1 | positive | role × action (sample) | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-014 | — | 1. Milo edits and publishes the document page<br>2. Renames, then deletes the artifact<br>3. Opens the saved report and exports it | The published page shows the new text; the artifact is gone; an export file downloads with Alpha's figures | — |
| TC-ROLE-019 | A Member imports, orders and deletes issues and edits a release without cutting it | P1 | positive | role × action (sample) | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-015 | — | 1. Milo imports two issues<br>2. Moves *I-2* above *I-1* in the backlog<br>3. Deletes one imported issue<br>4. Edits the release's name | The backlog shows *I-2* first after reload; one imported issue remains; the release carries the new name and is still unpublished | CSV of 2 issues |
| TC-ROLE-020 | A Member logs and reads their own time | P2 | positive | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-016 | — | 1. Milo logs 2 h on Alpha<br>2. Opens his time | His entry shows 2 h; Mara's entry is not shown to him | 2 h |
| TC-ROLE-021 | A Member approves a case, suite and plan somebody else submitted | P1 | positive | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC1`, AC16 · TP-017 | Mara has submitted `ALPHA-C1`, suite *Checkout* and the plan | 1. Milo approves each | Each shows Approved, by Milo | — |
| TC-ROLE-022 | A Member cannot change settings, board columns, workflow or archive the project | P1 | negative | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC2` · TP-019 | Signed in as Milo | 1. For each row, look for the control, then send the request<br>2. Mara reloads that setting | Control absent; `403`; the value is as before | general · classification · review policy · integrations and trackers · repositories · notifications · board columns · workflow · archive |
| TC-ROLE-023 | A Member cannot manage people or CI credentials | P1 | negative | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC2` · TP-020 | *alpha-ci* exists; signed in as Milo | 1. For each row, send the request<br>2. Mara opens People and CI credentials | `403` each; grants, invitations and credentials unchanged; *alpha-ci* still live | add a person · make Manager · make Member · remove · invite `x@acme.test` · list credentials · create · revoke |
| TC-ROLE-024 | A Member cannot cut a release or read the audit trail | P1 | negative | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC2` · TP-021 | Signed in as Milo | 1. Publish the release<br>2. Read Alpha's audit trail | Both `403`, both controls absent; the release is still unpublished | — |
| TC-ROLE-025 | A Member cannot see or approve others' time or allocate staff | P1 | negative | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC2` · TP-022 | Signed in as Milo | 1. Read Mara's time<br>2. Edit it<br>3. Approve her timesheet<br>4. Read staffing, then allocate Nina | Controls not offered and each request `403`; Mara's entry unchanged, the timesheet still awaiting approval, Nina unallocated | — |
| TC-ROLE-026 | A Manager does everything a Member is refused, and Member work too | P1 | positive | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC3` · TP-023 | Signed in as Mara | 1. Perform every row of `TC-ROLE-022`–`025` with real values<br>2. Edit `ALPHA-C2` and close the run | Every action succeeds and is visible after reload | rows of 022–025 |
| TC-ROLE-027 | A Company Admin runs a project with no grant on it | P2 | positive | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC3`, AC13 · TP-025 | Signed in as Ada | 1. On Alpha: change a setting, add Nina, create and revoke a CI credential, read the audit trail<br>2. Repeat as Instance Admin | All succeed for both | — |
| TC-ROLE-028 | Member on every project plus Manager on one: Manager there, Member elsewhere | P1 | positive | decision table | `docs/specs/2026-12-12-two-project-roles-design.md AC9`, AC2 · TP-027 | Signed in as Owen | 1. Change the description of Gamma<br>2. Change the description of Alpha<br>3. Edit a case on Alpha<br>4. Call Alpha's CI credential list | Step 1 saved; step 2 `403`, unchanged; step 3 saved; step 4 `403` | Owen |
| TC-ROLE-029 | Who may approve depends on the switch and on who submitted | P1 | negative | decision table 4/4 × 3 subjects | `docs/specs/2026-12-12-two-project-roles-design.md AC16` · TP-018 | Review on; Milo has written and submitted four cases, four suites and four plans (one per step) | For each subject type: 1. switch on → Milo approves<br>2. switch on → Tess approves<br>3. switch off → Milo approves<br>4. switch off → Tess approves | 1: `409` with "You submitted this <case/suite/plan> for review…", still In review. 2, 3, 4: Approved | case · suite · plan |
| TC-ROLE-030 | Under default settings (review off), can a Member approve their own case | P1 | negative | decision table (review off) | `docs/specs/2026-12-12-two-project-roles-design.md AC16` · TP-018 · Q-2 | A new project with no policy changes; Milo Member | 1. Milo creates a case, moves it to In review<br>2. Approves it | **open question: Q-2** — AC16 says refused; review is off by default and the product then approves. Record the result | — |
| TC-ROLE-031 | The role held on a project follows the company-wide and project grants | P1 | positive | decision table 3/3 | `docs/specs/2026-12-12-two-project-roles-design.md AC9` · TP-027 | Nina granted Member on every project | For each row: set Alpha's grant, then Nina changes Alpha's description | none → `403` (but can edit a case) · Member → `403` · Manager → saved. Then remove the Manager grant: `403` again and case edit still works | none · Member · Manager |
| TC-ROLE-032 | Manager can be given only to a person on one project | P1 | negative | decision table 8/8 | `docs/specs/2026-12-12-two-project-roles-design.md AC10` · TP-026 | Ada, API | 1. For each cell, grant it (Nina for person + project + Manager, Noor for person + project + Member, team *Floaters* for the team cells)<br>2. For the team and company-wide Member grants made, try to change the role to Manager | Person + project + Manager: granted. Person or team, company-wide, Manager: `400` on `roleId`. Team + project + Manager: `400` on `roleId`. The four Member cells: granted. Step 2: `400`, role unchanged | {person, team} × {project, every project} × {Manager, Member} |
| TC-ROLE-033 | The first Manager may be the creator, an active member or an invited one | P1 | positive | EP | `docs/specs/2026-12-12-two-project-roles-design.md AC8` · TP-031 | An invited, not yet accepted person Ivy | 1. Ada creates a project per row<br>2. Opens its People at once | Per row, that person is listed as direct Manager; Ivy's row also reads Invited | omitted → Ada · Nina (active) → Nina · Ivy (invited) → Ivy |
| TC-ROLE-034 | An invitation does not reveal whether the address already had an account | P1 | positive | EP on address, decision table | `docs/specs/2026-12-12-two-project-roles-design.md AC5` · TP-028 | Mara, API; rows prepared: unknown address; an account that exists only in Vertex; a pending invitation; an expired one; an active Northwind member on no project | 1. Invite each with the name shown<br>2. Compare responses field by field | New and Vertex address: `201`, `INVITED`, the typed name, identical fields. Pending: `200`, the old link still works. Expired: `201`, new link. Active: `200`, `ACTIVE`. Every invitee is Member of Alpha; nothing names Vertex | `new@acme.test`, `vic@vertex.test`, name `Sam Lee` |
| TC-ROLE-035 | Inviting somebody already on the project never changes their role | P2 | positive | state | `docs/specs/2026-12-12-two-project-roles-design.md AC5` · TP-029 | Milo also Manager of Alpha | 1. Milo invites Mara's address<br>2. Open People | `200` with Mara's Manager grant; she is still Manager, with one row | `mara@…` |
| TC-ROLE-036 | Joining a company, by invitation or SSO, puts a person on no project | P1 | positive | EP per entry path | `docs/specs/2026-12-12-two-project-roles-design.md AC14` · TP-030 | New addresses; SSO provider configured | 1. Ada invites one person to the company; they accept and sign in<br>2. A second person signs in through SSO for the first time | Both see an empty project list; Alpha answers `404`; no project's People lists them | `new1@`, `new2@` |
| TC-ROLE-037 | Only the eight role names are served, and no retired one | P2 | positive | exact set | `docs/specs/2026-12-12-two-project-roles-design.md AC15` · TP-036 | — | 1. Read the role list<br>2. Read grants and projects as Ada and Milo | Exactly Manager, Member, Company Admin, Account Manager, Finance, Instance Admin, Agent, Automation Service. No Viewer, Test Engineer, Test Lead or Project Manager anywhere | — |
| TC-ROLE-038 | The role reference shows six roles and two credential kinds | P2 | positive | exact set | `docs/specs/2026-12-12-two-project-roles-design.md AC15` · TP-051 | — | 1. Ada opens the role reference | Manager, Member, Company Admin, Account Manager, Finance, Instance Admin; Assistant and CI credential; each with plain-words abilities. No retired name | — |
| TC-ROLE-039 | No screen offers Manager to a team or on every project | P1 | negative | exact set of options | `docs/specs/2026-12-12-two-project-roles-design.md AC10`, AC15 · TP-050 | — | 1. Ada opens the Teams & roles grant dialog for a person and for a team<br>2. Mara opens **Add people** and **Invite by email**<br>3. Mara opens the row menu of team *QA Guild* | 1: Member on every project and the company roles only; no per-project role. 2: no role choice (Member). 3: no **Make Manager** | — |
| TC-ROLE-040 | The existing screens offer a Member no Manager-only control | P1 | negative | role × control | `docs/specs/2026-12-12-two-project-roles-design.md AC2` · TP-053, TP-006 | Signed in as Milo | 1. Walk settings, board, releases, time, staffing and audit screens of Alpha | No save on settings, no column or workflow editing, no publish, no timesheet approval, no staffing allocation, no audit entry | — |
| TC-ROLE-041 | The existing screens keep a Member's controls | P2 | positive | role × control | `docs/specs/2026-12-12-two-project-roles-design.md AC1` · TP-054 | Signed in as Milo | 1. Walk cases, suites, plans, runs, documents, artifacts, issues, backlog, releases, reports, time | Create, edit, delete, approve, order, import, export and log-time controls are offered and enabled | — |
| TC-ROLE-042 | The demo data gives every project a Manager and has no Viewer | P3 | positive | exact set | `docs/specs/2026-12-12-two-project-roles-design.md AC15` · TP-060 | A fresh instance, seeded with the demo data | 1. Sign in as each company's admin; open each project's People | Each project lists at least one Manager; no viewer persona and no retired role | — |
| TC-ROLE-043 | A CI credential reads the project's cases, issues and board | P1 | positive | role × action (`project:read`) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-032 | *alpha-ci* | 1. Read `ALPHA-C1`, issue *I-1* and the board | All three served with Alpha's content. Beta's answer `404` | — |
| TC-ROLE-044 | A CI credential starts a run and posts results and evidence | P1 | positive | role × action (`result:submit`) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-032 | *alpha-ci* | 1. Start a run<br>2. Post a report<br>3. Attach evidence to a result | Milo sees the run, the results and the evidence | — |
| TC-ROLE-045 | A CI credential creates, edits, moves and comments on issues | P1 | positive | role × action (`issue:write`) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-032 | *alpha-ci* | 1. Create an issue<br>2. Edit its title<br>3. Move it to another column<br>4. Comment | Milo sees the issue with the new title, column and comment | `Checkout total is wrong` |
| TC-ROLE-046 | ~~A CI credential adds a case to the quarantine folder~~ → withdrawn 2026-12-20 (034 D20) | P1 | positive | role × action (`case:create`) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-032 · Q-1 | *alpha-ci* | 1. Create a case in the quarantine folder | Per AC12 the case is added. **Blocked: Q-1** — the product has no quarantine folder to name | — |
| TC-ROLE-047 | ~~A CI credential cannot add a case outside the quarantine folder~~ → withdrawn 2026-12-20 (034 D20) | P1 | negative | role × action (refused) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-033 · Q-1 `#observed CaseCreateService.cs:21-23` | *alpha-ci* | 1. Create a case in suite *Checkout*, then one in no suite<br>2. Clone `ALPHA-C1`; import a feature file with one new scenario<br>3. List cases as Milo | Per AC12: refused, no case added. ⚠️ **Expected to fail**: nothing enforces the rule today (Q-1) | `CI stray case` |
| TC-ROLE-048 | A CI credential is refused what its four keys do not cover | P1 | negative | role × action (refused) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-033 | *alpha-ci* | 1. Send each row<br>2. Check the object as Milo | `403` each; nothing changed | delete *I-1* · edit `ALPHA-C1` · delete `ALPHA-C1` · read a report · close the run · log time |
| TC-ROLE-049 | A CI credential is refused every Manager-only action | P1 | negative | role × action (refused) | `docs/specs/2026-12-12-two-project-roles-design.md AC12` · TP-033 | *alpha-ci*, created by Mara who is Manager | 1. Send each row | `403` each; nothing changed, no new credential | settings · board columns · add a person · invite · create a credential · publish release · read audit · approve timesheet |
| TC-ROLE-050 | An assistant can do exactly what a Member can, whoever owns it | P1 | positive | role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC11` · TP-009 | *mara-bot*; `ALPHA-C2` submitted by Milo | 1. Via *mara-bot*: edit a case, delete an issue, approve `ALPHA-C2`, log time<br>2. Via *mara-bot*: each row of `TC-ROLE-049` | Step 1 succeeds, recorded as Mara through the assistant. Step 2 `403` each, nothing changed | see Worked numbers |

#### States and permissions

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|-----------------------|-------|-----------------|-----------|
| TC-ROLE-051 | A person and a team move through added, promoted, demoted and removed, each effective at once | P1 | positive | state transition, 0-switch | `docs/specs/2026-12-12-two-project-roles-design.md AC4` · TP-024 | — | 1. Mara adds Nina as Member → Nina opens Alpha<br>2. Same role again (API) → `200`, one row<br>3. Make Manager → Nina saves a setting<br>4. Make Member → the same save `403`<br>5. Remove → Alpha `404` for Nina<br>6. Add team *Floaters* (Noor), Noor opens Alpha; remove the team → `404` | Each step's effect on the very next request; People matches after each | Nina, Noor |
| TC-ROLE-052 | The only Manager cannot be demoted, by themselves or a Company Admin | P1 | negative | invalid transition | `docs/specs/2026-12-12-two-project-roles-design.md AC6` · TP-037 | Mara only Manager | 1. Mara changes her own role to Member<br>2. Ada does the same to Mara's grant | Both `409`, type `last-manager`, with the "only Manager" message; Mara still Manager. Managers left would be 0 | — |
| TC-ROLE-053 | The only Manager's grant cannot be removed, by themselves or a Company Admin | P1 | negative | invalid transition | `docs/specs/2026-12-12-two-project-roles-design.md AC6` · TP-038 | Mara only Manager | 1. Mara removes her own row<br>2. Ada removes it | Both `409` `last-manager`; the grant stays. On the screen, the message is inline on the row | — |
| TC-ROLE-054 | With two Managers one can go, and then the other cannot; Members do not count | P1 | negative | BVA on Manager count (2, 1) | `docs/specs/2026-12-12-two-project-roles-design.md AC6`, AC4 · TP-039 | Milo also Manager; team *QA Guild* and Owen (company-wide) remain Members | 1. Ada removes Milo's grant → done<br>2. Ada removes Mara's grant<br>3. Ada changes Mara's role to Member | Step 1: 1 Manager left. Steps 2 and 3: `409` `last-manager`, although a team Member and a Member on every project exist | see Worked numbers |
| TC-ROLE-055 | One direct role per grantee per project; a company-wide Member grant lives beside it | P1 | negative | state transition | `docs/specs/2026-12-12-two-project-roles-design.md AC4` · TP-041 | Ada, API | 1. Grant Manager to Milo (already Member) on Alpha<br>2. Grant Member to Milo on Alpha again<br>3. Grant Member on every project to Milo | 1: `409` `already-on-project`, still Member. 2: `200`, the same grant, still one row. 3: `201`, both grants listed | — |
| TC-ROLE-056 | People is listed for everyone on the project, CI credentials only for its Managers | P2 | positive | role × item | `docs/specs/2026-12-12-two-project-roles-design.md AC17`, AC13 · TP-052 | — | 1. Milo opens Alpha's settings rail<br>2. Mara opens it<br>3. Milo opens the CI credentials address directly<br>4. Mara opens `/projects/<alpha>/access` | 1: People, no CI credentials. 2: both. 3: refused, no list or secret. 4: redirects to Settings → People | — |
| TC-ROLE-057 | Rows from the company cannot be changed, yet a Manager can make that person Manager | P1 | positive | use-case, role × action | `docs/specs/2026-12-12-two-project-roles-design.md AC9` · TP-049 | Signed in as Mara | 1. Open People; open Owen's and Ada's row menus<br>2. **Add people**, pick Owen, then **Make Manager** | 1: no menu on either. 2: Owen has a direct Manager row and can save Alpha's settings | — |
| TC-ROLE-058 | The no-Manager banner shows exactly when no person holds Manager directly | P1 | positive | EP | `docs/specs/2026-12-12-two-project-roles-design.md AC7` · TP-048 | Project made Manager-less by removing its sole Manager from the company | 1. Open People with: only a team grant; only a Member on every project; a direct Manager | Banner in the first two, absent in the third | — |
| TC-ROLE-059 | A CI credential's secret is shown once, and revoking twice changes nothing | P1 | positive | state transition | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · TP-034 | Mara; API | 1. Create `first`, then `second`<br>2. List<br>3. Read the audit trail<br>4. Revoke `first`; note `revokedAt`; revoke it again<br>5. Use `first`'s secret | 2: `second` before `first`, only Alpha's CI credentials, no secret. 3: no secret. 4: `204` twice, `revokedAt` unchanged. 5: `401` | `first`, `second` |
| TC-ROLE-060 | A Manager manages only their own project's CI credentials | P1 | negative | role × resource | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · TP-035 | *alpha-ci*; a Beta credential; a non-CI token of Alpha made by Ada | 1. Bruno lists, creates, revokes on Alpha<br>2. Mara revokes the Beta credential and the non-CI token through Alpha's CI credentials<br>3. Ada revokes the Beta credential | 1: `404` each, nothing changed. 2: `404`, both still work. 3: succeeds | — |

#### Connections: data, interaction, temporal, concurrency

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|-----------------------|-------|-----------------|-----------|
| TC-ROLE-061 | A removed person's kept grant does not count as a Manager | P1 | negative | invariant attack (I1 × T1) | `docs/specs/2026-12-12-two-project-roles-design.md AC6`, AC7 · TP-040 `#assumption` OQ2 | Mara and Milo both Managers | 1. Ada removes Milo from the company<br>2. Ada changes Mara to Member<br>3. Open People | 2: `409` `last-manager`. 3: Milo not listed; Mara the one Manager | — |
| TC-ROLE-062 | A CI credential follows its creator: works when demoted, stops when they leave | P1 | negative | invariant attack (I2 × T1, T2), calculation C-1 | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · TP-044 | *alpha-ci*; Milo also Manager | 1. Milo makes Mara Member → post a report<br>2. Milo removes Mara from Alpha → post again<br>3. Re-add Mara, then Ada removes her from the company → post again | 1: accepted. 2: refused, no run added. 3: refused. Milo sees in CI credentials that *alpha-ci* was Mara's | see Worked numbers |
| TC-ROLE-063 | Leaving a granted team or losing a direct grant ends access on the next request | P2 | negative | CRUD consistency (T3) | `docs/specs/2026-12-12-two-project-roles-design.md AC4`, AC11 · TP-046 | Tess has an assistant | 1. Ada removes Tess from *QA Guild*<br>2. Tess, then her assistant, read Alpha<br>3. Mara removes Milo; Milo reads Alpha | All `404`; Theo, still in the team, can still open Alpha | — |
| TC-ROLE-064 | Removing a direct grant leaves access that a team still gives | P2 | positive | def-use (S1) | `docs/specs/2026-12-12-two-project-roles-design.md AC4` · TP-046 `#assumption` (roles spec §A1.1) | Tess also a direct Member of Alpha | 1. Mara removes Tess's direct row<br>2. Tess opens Alpha | People still lists *QA Guild*; Tess can edit a case | — |
| TC-ROLE-065 | Taking back Member on every project removes access only where nothing else gives it | P2 | negative | CRUD consistency (T4) | `docs/specs/2026-12-12-two-project-roles-design.md AC9` · TP-046 | Owen (company-wide, Manager of Gamma) | 1. Ada removes Owen's company-wide grant<br>2. Owen opens Alpha, then Gamma | Alpha `404`; Gamma still his, as Manager | — |
| TC-ROLE-066 | The new endpoints show nothing across companies or to people off the project | P1 | negative | invariant attack (I3) | `docs/specs/2026-12-12-two-project-roles-design.md AC4`, AC13 · TP-045 | Vera and Vic signed in; ids of Alpha, its grants and *alpha-ci* | 1. Vera and Vic invite, grant, change, revoke and list or create CI credentials with Alpha's ids<br>2. Nina (on no project) reads Alpha's grants and tries each write | 1: `404` each, except revoking a grant id, which answers `204` as an unknown id does (contract). 2: no grant returned, writes refused. In every case Northwind's People and credentials are unchanged | — |
| TC-ROLE-067 | A CI credential with an expiry stops at that instant | P2 | negative | temporal (before, after) | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · TP-034 `#assumption` (roles spec §A7) | Mara creates a credential expiring 5 minutes ahead | 1. Post a report before the instant<br>2. Post after it | 1 accepted; 2 `401`, no run added | expiry = now + 5 min |
| TC-ROLE-068 | Two demotions at the same instant leave exactly one Manager | P1 | negative | concurrency (pair of writers) | `docs/specs/2026-12-12-two-project-roles-design.md AC6` · TP-042 | Mara and Milo both Managers | 1. Ada sends "make Mara Member" and "make Milo Member" at once<br>2. Reset; Mara demotes Milo while Milo demotes Mara<br>3. Repeat each 10 times, also with removals | 1: one `200`, one `409` `last-manager`. 2: one succeeds; the other `409`, or `403` if it arrived after the first committed. Always exactly 1 Manager | — |
| TC-ROLE-069 | A demotion racing the other Manager's removal from the company | P1 | negative | concurrency (T5) | `docs/specs/2026-12-12-two-project-roles-design.md AC6`, AC7 · TP-042 · Q-3 | Mara and Milo both Managers | 1. At once: Ada removes Milo from the company and demotes Mara | **open question: Q-3** — record both statuses and the Managers left | — |
| TC-ROLE-070 | The same grant or invitation sent twice at once makes one grant | P2 | positive | concurrency (duplicate delivery) | `docs/specs/2026-12-12-two-project-roles-design.md AC4`, AC5 · TP-043 | Mara, API | 1. Add Nina as Member twice at once<br>2. Invite `twin@acme.test` twice at once | No `500`; one row for Nina and one for the invitee, both Member | — |

#### Field validation

| ID | Title | Priority | Type | Technique | Source | Preconditions (delta) | Steps | Expected Result | Test Data |
|----|-------|----------|------|-----------|--------|-----------------------|-------|-----------------|-----------|
| TC-ROLE-071 | An invitation with a bad email or name is refused on that field and grants nothing | P2 | negative | EP + BVA | `docs/specs/2026-12-12-two-project-roles-design.md AC5` · TP-055, TP-057 | Mara | 1. Send each row from the dialog (by API for over-long values the dialog stops)<br>2. Open People | `400` on the named field, shown beside it in the dialog; no new row. The boundary-valid rows are accepted | email `dana@` → `email` · 321 characters → `email` · 320 valid → accepted · name `""` → `displayName` · 201 → `displayName` · 1 and 200 → accepted |
| TC-ROLE-072 | A CI credential with a bad name or expiry is refused on that field and issues no secret | P2 | negative | EP + BVA | `docs/specs/2026-12-12-two-project-roles-design.md AC13` · TP-055, TP-057 | Mara; *alpha-ci* exists | 1. Create with each row | `400` on the field, shown beside it; no row added. Valid rows create one | name `""` → `name` · 101 → `name` · 100 and 1 → created · `alpha-ci` again → `name` · expiry yesterday → `expiresAt` |
| TC-ROLE-073 | A role change to anything but Manager or Member is refused; an unauthorised caller is refused first | P2 | negative | EP | `docs/specs/2026-12-12-two-project-roles-design.md AC4`, AC2 · TP-055 | Ada; then Milo; API | 1. Ada changes Milo's grant to Company Admin, then changes Owen's company-wide grant<br>2. Milo sends the same with an empty body | 1: `400` on `roleId`, unchanged. 2: `403`, not `400` | — |
| TC-ROLE-074 | A first Manager who is not a member of the company creates no project | P1 | negative | EP (invalid classes) | `docs/specs/2026-12-12-two-project-roles-design.md AC8` · TP-056, TP-057 | Bruno removed from Northwind | 1. Ada creates a project per row<br>2. Lists projects | `400` on `firstManagerId`, on the picker in the dialog; no project with that key exists | unknown id · Vic (Vertex) · Bruno (removed) |

### Worked numbers

| Case | Inputs | Working | Expected |
|---|---|---|---|
| 006 | Managers: Mara, Milo | 2 − 1 = 1 | demotion allowed, 1 Manager |
| 052, 053 | Managers: Mara | 1 − 1 = 0 | refused |
| 054 | Mara, Milo; Members: QA Guild, Owen | 2 − 1 = 1; then 1 − 1 = 0; team and company-wide Members add 0 | first allowed, second refused |
| 068 | 2 Managers, 2 demotions | 2 − 1 = 1; the second would give 0 | exactly 1 succeeds, 1 Manager |
| 013, 050 | Mara 11 keys; Agent 6 | 11 ∩ 6 = 6 (Member's set) | Member work yes, 5 Manager keys no; 11 − 6 = 5 |
| 062 | CI role 4 keys | Manager 11 ∩ 4 = 4; Member 6 ∩ 4 = 4; off the project 0 ∩ 4 = 0 | works, works, refused |
| 014, 020 | entries 1 h; 2 h | one entry each, on a reset data set | 1 h shown; 2 h shown |

### Cleanup (always runs — restore starting state)

- Revoke every CI credential and disconnect every assistant the run created.
- Restore Alpha's, Beta's and Gamma's grants, team membership and review policy to Setup; restore removed company members (re-invite) or re-provision the two companies.
- Archive the projects the run created (Epsilon, Zeta, Eta, `TC-ROLE-033` rows, the no-policy project of `030`); delete the cases, suites, plans, runs, issues and time entries it created.
- On a disposable local stack, dropping the database is enough. Ask before removing Docker volumes: a worktree shares them with the main checkout.

## Coverage summary

### AC → TC

| AC | Cases | Covered? |
|---|---|---|
| AC1 | 014, 016–021, 041 | ✅ |
| AC2 | 022–025, 028, 040, 073 | ✅ |
| AC3 | 001, 026, 027 | ✅ |
| AC4 | 001, 002, 004, 006, 051, 054, 055, 063, 064, 066, 070, 073 | ✅ |
| AC5 | 003, 004, 034, 035, 070, 071 | ✅ |
| AC6 | 005, 006, 052–054, 061, 068, 069 | ✅ (069 open, Q-3) |
| AC7 | 012, 058, 061, 069 | ✅ |
| AC8 | 009, 010, 033, 074 | ✅ |
| AC9 | 011, 015, 028, 031, 057, 065 | ✅ |
| AC10 | 032, 039 | ✅ |
| AC11 | 013, 050, 063 | ✅ |
| AC12 | 008, 043–045, 048–049 | ~~quarantine clause blocked (046) or expected to fail (047), Q-1~~ → clause dropped 2026-12-20 (034 D20); 046, 047 withdrawn |
| AC13 | 007, 008, 027, 056, 059, 060, 062, 066, 067, 072 | ✅ |
| AC14 | 004, 036 | ✅ |
| AC15 | 037, 038, 039, 042 | ✅ (source scans are TP-061–TP-063, automated) |
| AC16 | 021, 029, 030 | ⚠️ holds with review on; default settings open, Q-2 |
| AC17 | 015, 056 | ✅ |

### Journeys → TC

J1: 001, 002 · J2: 003, 004 · J3: 005, 006 · J4: 007, 008 · J5: 009, 010 · J-6: 014 · J-7: 011 · J-8: 012 · J-9: 008 · J-10: 013 · J-11: 015

### Connection → TC (basis §8)

| Row | Cases |
|---|---|
| T1 company removal | 012, 058, 061, 062 |
| T2 owner demoted or removed | 013, 062 |
| T3 team left | 063, 064 |
| T4 company-wide grant removed | 065 |
| T5 demotion racing removal | 069 (open) |
| S1 grants, many writers | 002, 035, 055, 064, 070 |
| S2 review policy | 029, 030 |
| I1 at least one Manager | 052–054, 061, 068, 069 |
| I2 credential never above owner | 049, 050, 062, 067 |
| I3 company isolation | 066 |

### TP → TC

| TP | TC | TP | TC | TP | TC |
|---|---|---|---|---|---|
| 001 | 001, 002 | 020 | 023 | 039 | 006, 054 |
| 002 | 003 | 021 | 024 | 040 | 061 |
| 003 | 005 | 022 | 025 | 041 | 055 |
| 004 | 007 | 023 | 026 | 042 | 068, 069 |
| 005 | 009, 010 | 024 | 051 | 043 | 070 |
| 006 | 001, 003, 005, 007, 009, 015, 040 | 025 | 027 | 044 | 062 |
| 007 | 004 | 026 | 032 | 045 | 066 |
| 008 | 008 | 027 | 028, 031 | 046 | 063–065 |
| 009 | 013, 050 | 028 | 034 | 047 | 015 |
| 010 | 012 | 029 | 035 | 048 | 058 |
| 011 | 011 | 030 | 036 | 049 | 057 |
| 012 | 015 | 031 | 033 | 050 | 039 |
| 013 | 014, 016, 017 | 032 | 043–046 | 051 | 038 |
| 014 | 018 | 033 | 047–049 | 052 | 056 |
| 015 | 019 | 034 | 059, 067 | 053 | 040 |
| 016 | 014, 020 | 035 | 060 | 054 | 041 |
| 017 | 021 | 036 | 037 | 055 | 071–073 |
| 018 | 029, 030 | 037 | 052 | 056 | 074 |
| 019 | 022 | 038 | 053 | 057 | 071, 072, 074 |
| 060 | 042 | | | | |

No manual case: TP-058 (seeded matrix), TP-059 (migration), TP-061–TP-063 (source scans), TP-064 (CLI and MCP messages), TP-065 (branch coverage) — automated by their tasks; TP-066 (telemetry spans) — the smoke script in G1.

### Not covered, with the question that holds it

| Item | Reason |
|---|---|
| A Manager removing themselves while another Manager exists (and demoting themselves) | OQ3, plan D18: spec and contract disagree; deferred by the test plan |
| A case approved by its author after somebody else submitted it | OQ4 |
| What a removed person gets back when re-invited | OQ5 |
| A deactivated account, or an invited person, counted as Manager | OQ6 (an invited first Manager appears in 033 only) |

### Review (depth gate)

| Check | Result |
|---|---|
| Every actor goal has a journey case | pass |
| §8 rows have a cross-feature case | pass (CRUD, def-use, invariant attack, temporal, concurrency) |
| Every rule and calculation asserts a business effect, figures in Worked numbers | pass |
| Field layer at most a third | pass (4 of 74) |
| No P1 case asserts only a message | pass |
| Every `?` or unenforced item is a P1 case or an open question | pass (Q-1 → 046, 047; Q-2 → 030; Q-3 → 069) |
