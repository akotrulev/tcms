<!-- orientation-cache v1 -->
# documenter — orientation cache

**Last verified:** 2026-12-23 (047 DOC1; only case suggestions, proposals, release case results, their screens, tools, commands and the release and test-case guides re-read) · **Baseline commit:** `e12dc2f2` (047 G1; DOC1's work is committed on top by the queue)

Trust this as a lead, not evidence; `CLAUDE.md` outranks it.

## Stack
- `backend/` .NET 10 (ASP.NET Core minimal APIs, EF Core 10, DbUp, one project per module), `frontend/` React 19,
  `packages/` `@tcms/client` · `cli` · `mcp`. Postgres 17 with forced RLS. The Java is deleted (033 I1).
- Routing and composition: `backend/src/Tcms.Server/TcmsApp.cs`; verbs: `Program.cs`; contract: `docs/specs/openapi.yaml`.

## Knowledge base
- `docs/business-model/INDEX.md`: 6 areas, reverse-engineered before the .NET port. Area map: AREA-001 identity-access,
  002 company-project-administration, 003 test-repository, 004 test-execution, 005 review-collaboration,
  006 documentation, 007 work (issue descriptions, comments, files), 008 storage (disk use), 009 releases (members and
  pipelines), 010 stacks-setup (Managers), 011 boards (037: Board and Refinement, six statuses, release effect, Blocked), 012 pull-requests (038: connect a GitHub repository, how a pull request names an issue, effects, the waiting mark). Id high water: AREA-012, FLOW-003, ENT-004, DEC-002; questions:
  identity-access Q12, work Q10, storage Q2, releases Q5, stacks-setup Q3, boards Q7, pull-requests Q7.
- AREA-013 connect-ai (039): guide in the current shape, near the length limit (split managers out before adding); entity ENT-005. High water AREA-013, ENT-005; connect-ai Q7. Screens `frontend/src/features/{assistant,account,settings/ServerAgentPage.tsx}`; rules `backend/src/Tcms.Assist/`, `packages/gateway/src/`.
- AREA-014 operations-modules (050): the four switches; high water AREA-014. What Time, Staffing, Clients and Billing do is in no guide (only `docs/features.md`). Screens `frontend/src/features/{admin/ModulesPage.tsx,modules/ModuleOffPage.tsx}`; rules `backend/src/Tcms.Identity/CompanyModule*.cs`.
- Coverage: AREA-001 is in the current guide shape, re-traced for the 034 role changes only (SSO, LDAP, social
  sign-in not described). 002–006 are in the old shape, role statements corrected, not re-traced; `doc-lint.py`
  does not recognise them. 007 to 011 are in the current shape; the backlog and time are in no guide.
- Board screens (037): `frontend/src/features/board/` (`ProjectBoardView`, `PickStackDialog`, `BlockDialog`, `MoveToMenu`, `Swimlane` for the release groups), `features/tracker/BlockedBanner.tsx`, Settings → Workflow `features/settings/WorkflowSettingsPage.tsx`, Settings → Boards `BoardSettingsPage.tsx` and `ColumnEditor.tsx`; rules `backend/src/Tcms.Tracker/Boards/` (`BoardListing`, `BoardMoveService`, `StackDrop`), `Workflow/TransitionService.cs` (the one status mover and the release effect), `Issues/IssueBlockService.cs`; seed and upgrade `backend/db/migrations/V21`, `V22`; CLI `packages/cli/src/writes.ts` (`issue block`, `board move --stack`), MCP `packages/mcp/src/writes.ts` (`tcms_write_issue` actions). Stale outside the KB: `frontend/src/features/help/sections.tsx:515-530` (three boards, Blocked column) and a comment at `packages/cli/src/reads.ts:1131`.
- Pull request screens (038): Settings → Code repositories `features/settings/RepositoriesSettingsPage.tsx` (`GitHubCell`) and `GitHubSetupDialog.tsx`; issue `features/tracker/PullRequestsPanel.tsx` (panel, `MergeWaitingBanner`); card mark in `features/board/BoardCardFace.tsx`; labels `lib/labels.ts`. Rules `backend/src/Tcms.Tracker/PullRequests/` (`PullRequestRules` is pure and holds the effects and the five Complete checks; `PullRequestHandler`; `BranchName`), receiver and connections `backend/src/Tcms.Integration/GitHub/`, the automation mover `TransitionService.MoveByAutomationAsync`; shared words `packages/client/src/core/pullRequests.ts`; sender `scripts/github-hook/send.py` (`--updated-at`). The hook address is the invitation base URL plus `/api/v1/hooks/github/<id>`. The nav label is *Code repositories*, and the GitHub cell has no visible heading. Eight Q1 tests stay red by decision (D17, D20, D27): the guide follows the spec.
- Release screens (036): `frontend/src/features/releases/`, Settings → Stacks `features/settings/StacksSettingsPage.tsx`, issue fields
  `features/tracker/StackField.tsx`, `ReleaseField.tsx`; rules `backend/src/Tcms.Tracker/Releases/` and `Issues/IssueReleaseRules.cs`;
  CLI `packages/cli/src/{reads,writes}.ts`. Cut is reachable since 041; Closed only by import until F10. Only the Jira import carries versions.
- AREA-016 release-testing (041): the cut, the cut release's page, owners and parts, the limit; ENT-006; high water AREA-016, ENT-006, release-testing Q6. Screens `features/releases/{CutReleasePage,CutWaitingList,ReleaseContentsView,ReleaseAreaGroup}.tsx`, `features/board/CutButton.tsx`, `features/settings/AreaLimitPanel.tsx`; rules `Tcms.Tracker/Releases/{ReleaseCutService,CutRules,AreaSplit,ReleaseAreaService}.cs`.
- AREA-017 release-needs (042): needs, the cut's warning, the joint cut; high water AREA-017, release-needs Q6. Screens `features/tracker/NeedsPanel.tsx`, `features/board/BoardCardFace.tsx` (`NeedsMark`), `features/releases/{CutReleasePage,CutNeedsLists,cutNeeds,ReleaseContentsRow}`; rules `Tcms.Tracker/Releases/{NeedCheck,CutRules}.cs`, `Issues/IssueNeed{Service,Reader}.cs`; CLI `packages/cli/src/{needs,writes}.ts`.
- AREA-018 release-verdicts, AREA-019 release-shipping (043): verdicts, must-test, area states; production, smoke test, close and carry-over; ENT-007 (test state), ENT-006; high water AREA-019, ENT-007, verdicts Q5, shipping Q6. Screens `features/releases/{VerdictDrawer,SmokeTestDrawer,ReleaseStepDialog,ReleaseStepButtons,ReleaseTestingPanel,CarriedList}.tsx`, `tracker/TestingSection.tsx`; rules `Tcms.Tracker/Releases/{TestStateRules,TestVerdictService,ReleaseStepRules,ReleaseStepService,SmokeTestService}.cs`, messages `Tcms.Http/ProblemResults.cs`. release-testing, release-needs and boards are at their length limit.
- AREA-020 release-packs (044): sheets, prompt, hold rule, writing; DEC-004; high water AREA-020, DEC-004, release-packs Q6. The procedure task is in `stacks-setup.md`. Screens `features/releases/{SheetStatus,WriteAll,useWritePacks,PackViewPage,PackEntryCard,PackEntryEditor,PackNote,CopyPromptButton}`, `features/settings/TestProcedurePanel.tsx`; rules `Tcms.Tracker/Releases/Packs/`, `Tcms.Assist/Jobs/WritePack*`; CLI `packages/cli/src/releasePack.ts`; MCP `packages/mcp/src/releasePack.ts`. The command line's token saves are not held.
- AREA-021 story-refinement (048): proposals on epics and stories; ENT-008, DEC-005; high water AREA-021, ENT-008, DEC-005, story-refinement Q6 (about 2,350 words). Screens `frontend/src/features/tracker/{RefinementPanel,RefinementItemRow}.tsx`, `features/board/{useBoardRefinement,CardRefinementState,AskProposalDialog}`; rules `Tcms.Tracker/Refinement/`, `Tcms.Assist/{RefinementRequests,Jobs/RefineStory*}`; CLI `packages/cli/src/refinement.ts`; MCP `packages/mcp/src/refinement.ts`.
- AREA-022 release-runs, AREA-023 runbooks (045): runs of a part, waiting, recording; runbooks; ENT-009, DEC-006, DEC-007; high water AREA-023, ENT-009, DEC-007, release-runs Q4, runbooks Q3. Screens `features/releases/{RunPage,RunResults,RunAssumptions,RunPanel,RunMarks,PackRuns}.tsx`, `features/runbooks/`; rules `Tcms.Tracker/Releases/{Runs,Runbooks}/`, `Tcms.Tracker/Attachments/RunFiles.cs`; CLI `packages/cli/src/runbook.ts`; MCP `packages/mcp/src/runbook.ts`.
- AREA-024 release-cases (047): suggested and proposed cases per issue, results on a cut release, filling a verdict, running; ENT-010, DEC-008; high water AREA-024, ENT-010, DEC-008, release-cases Q8 (about 2,400 words). Screens `features/tracker/{LinkedCasesPanel,CasesToReview,SuggestCasesNotices}.tsx`, `features/releases/{ReleaseCases,useRunCases}`, `features/proposals/ProposalPage.tsx`; rules `Tcms.Tracker/Releases/Cases/`, `Tcms.Repository/Proposals/`, `Tcms.Assist/Jobs/SuggestCases*`; CLI `packages/cli/src/issueCases.ts`; MCP `packages/mcp/src/{reads,writes}.ts`. Environment for screenshots: none.
- Length by the lint's count (`check_length` over `doc.reader_lines()`): `release-testing.md`, `boards.md`, `work.md`, `release-needs.md`, `connect-ai.md` and `release-packs.md` are within 50 words of 2,500: any addition needs a cut. `releases.md` has about 180 words of room, `release-verdicts.md` about 220. Task sections take five outcomes and *See also* six entries.
- The lint wants an `**Example**` inside a task, not only under *How it is calculated*.
- Screenshots: pending; the lab serves `master`, so it shows a plan's screens only after the merge.
- `product` plugin skills sit under `<plugin cache>/product/skills/`; area guides hold at most 2500 words
  (identity-access is at the limit: any addition there needs a cut).
- The lint's jargon rule reads "api" inside an address; put operator addresses in a fenced block.

## Documents that describe the backend (033 DOC1)
- `CLAUDE.md`, `README.md`, `docs/specs/tenancy-invariants.md`, `parallel-work-rules.md`, `docs/agent-context/*.md`.
- Left to DOC2: `docs/features.md`, `deploy/README.md`, `docs/business-model/`, the delivery note.
- `doc-lint.py` lints guides and delivery notes only: over these documents it has nothing to check.

## Public copy
- `scripts/publish-public/public.patch` rewrites `CLAUDE.md`'s CI section and drops its `shanks` lines. An edit there
  needs the patch re-anchored; check with `publish.sh --out` from a scratch clone whose `master` holds the change.

## Session log
- 2026-12-23 · 047 DOC1 · master already merged; new guide release-cases (the release guides are full), ENT-010, DEC-008, pointers in seven guides, glossary, features.md, delivery note 047; screenshots pending; plan filed. No browser or app run.
- 2026-12-23 · 045 DOC1 · master already merged; new guides release-runs and runbooks (release-packs is full), ENT-009, DEC-006, DEC-007, ENT-006 and ENT-007 rows, release-verdicts and release-packs corrected, glossary, features.md, delivery note 045; screenshots pending; plan filed. No browser or app run.
- 2026-12-23 · 048 DOC1 · master already merged; new guide story-refinement (boards and work are full), ENT-008, DEC-005, board/work/connect-ai pointers, glossary, features.md, delivery note 048; screenshots pending; plan filed. No browser or app run.
- 2026-12-23 · 044 DOC1 · master already merged; new guide release-packs (the release guides are full), DEC-004, ENT-005 and ENT-006 rows, stacks-setup task, release-verdicts *Evidence only*, glossary, features.md, delivery note 044; screenshots pending; plan filed. No browser or app run.
- 2026-12-22 · 043 DOC1 · master already merged; new guides release-verdicts and release-shipping (the older release guides are full), ENT-007, ENT-006, glossary, features.md, delivery note 043; screenshots pending; plan filed. No browser or app run.
- 2026-12-22 · 042 DOC1 · master already merged; new guide release-needs (AREA-017), release-testing pointers and prefixed refusals, ENT-006, glossary, features.md, delivery note 042; screenshots pending; plan filed. No browser or app run.
- 2026-12-22 · 041 DOC1 · new guide release-testing (AREA-016), ENT-006, delivery note 041, glossary, features.md; screenshots pending; plan filed. No browser or app run.
- 2026-12-22 · 040 DOC1 · merged master (user's go-ahead); new guide issue-sorting (AREA-015), DEC-003, delivery note 040; high water AREA-015, DEC-003; screens `features/tracker/SortingPanel.tsx`, `IssueSummaryLine.tsx`, `features/settings/ClassificationProposals.tsx`, `features/assistant/AiWorkPage.tsx`; rules `Tcms.Tracker/Sorting/`; screenshots pending; plan filed.
- 2026-12-22 · 050 DOC1 · new guide operations-modules, delivery note 050, features.md section, glossary Called in code; screenshots pending; plan filed.
- 2026-12-22 · 039 DOC1 · new guide connect-ai (AREA-013), ENT-005, delivery note 039, CLAUDE.md (profile assist, gateway CI job; `public.patch` re-anchored), features.md; screenshots pending; plan filed. The lint rejects inline code and `database` in delivery notes.
- 2026-12-21 · 038 DOC1 · new guide pull-requests (AREA-012; work and boards are full); stacks-setup text and Q2 updated (a repository's stack is now read); boards See also; glossary F5 Called in code plus Branch name; features.md section, assistants, repositories, CLI and MCP lines; delivery note 038 (with the eight red tests listed as awaiting a rewrite); screenshots pending; plan not filed (H1 below). The doc lint's source-file and jargon rules reject `send.py`, `Payload URL` and `JSON` even in a fenced block: say *the sender script* and *the address*.
- 2026-12-21 · 037 DOC1 · new guide boards (AREA-011, split from work, whose guide is near the length limit); glossary Called in code for the five F4 rows; features.md board section replaced, CLI and MCP lines; delivery note 037; screenshots pending; plan filed. work.md was left at its length (only a pointer added).
- 2026-12-20 · 036 DOC1 · merged master first; guides releases + stacks-setup (new, split by person), glossary Called in code, features.md section,
  delivery note 036; screenshots pending; plan filed.
- 2026-12-19 · 033 DOC1 · documents moved to the .NET backend; no guide written; no screenshots (no screen).
- 2026-12-20 · 035 DOC1 · guides work + storage (new), features.md, delivery note 035; screenshots pending; plan filed.
- 2026-12-20 · 034 DOC1 · access guide, role statements, features.md, delivery note 034; screenshots pending; plan filed.
