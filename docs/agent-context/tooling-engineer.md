# tooling-engineer — orientation cache

2026-12-26, 052 G1 (on `911797a8`): `cli`, `client` and `mcp` `vitest.config.ts` all set `testTimeout: 30_000`: a file's
first test through the `fetch` double parses `openapi.yaml` (about 0.3 s here, over 5 s on the CI runner). Green: cli
595, client 258, mcp 718, gateway 166 + 2 skipped (need `TCMS_GATEWAY_TEST_ADMIN_URL`; its install needs
`NODE_AUTH_TOKEN`). SDK and parser not re-read.

2026-12-26, 052 T1 (on `97e1b083`): hosted transport is `mcp/src/http.ts` `createHost` / `handle`; a non-`initialize`
`POST` with an unknown `mcp-session-id` answers `404`, with none `400`. Errors there are `{error}` JSON, not JSON-RPC.
SDK 1.32.1 (lockfile): its client does not re-initialize on `404`; whether Claude Code does is not run. Smoke: the
`src/http.test.ts` real listener; `node mcp/dist/main.js --http --port N` with `TCMS_URL`.

2026-12-25, 051 C1 (on `442fba58`): `openapi.yaml` carries `getToday`, `getReleaseProof`, `getReleaseChanges`; 13 schemas
(the 12 plus `ReleaseCaseOutcome`, lifted out of `ReleaseCase.outcome` under the name ContractGen already gave the C#
enum). No adapter change (plan 051 D8: no CLI or MCP tool). Factories `today…` / `proof…` / `releaseProof` / `releaseChange…`
in the packages' fixtures, `aToday…` / `aProof…` in the web's. SDK and parser not re-read. `Tcms.ContractGen.Tests` red
until 051 B1 regenerates.

2026-12-23, 049 T1 (on `b6f61062`, uncommitted tree): `tcms_read_home` / `tcms_write_digest` in `mcp/src/home.ts`,
`tcms home` in `cli/src/{reads,home}.ts`, `HOME_PERIODS` in `client/src/core/home.ts`; 65 tools, 124 commands.
`@modelcontextprotocol/sdk` 1.32.1. A new tool also moves: `writes.test.ts`'s tool count, `writeConformance`'s
`INVOCATIONS`, `gen:tool-scopes`, the surface spec. Smoke entry: `npx vitest run --root mcp src/home src/writeConformance
src/toolScopes src/server src/writes.test src/reads.test`. A refusal's `errors` is a map (field → messages); an array in a
stub crashes `result.ts`. Not run: `packages/gateway` (private registry). Both `guideCopies.test.ts` red until G1.
2026-12-23, 049 Q7 (on `b6f61062`, uncommitted tree): Home acceptance tests are `home.acceptance.test.ts` in `cli/src`
and `mcp/src` (3 + 4, listed, type-checked, never run); T1 turns them green (plan 049 Q7 As built has the names they
fix). Both `guideCopies.test.ts` will be red until G1 lists the new surface (049 D20). `tsc -p` builds leave test files
out: check new ones with `npx tsc --ignoreConfig --noEmit --strict …` naming the file. SDK and parser not re-read.
2026-12-23, 049 C1 (on `b6f61062`, uncommitted tree): `openapi.yaml` carries Home (`getNeedsYou`, `getActivity`,
`getAiShare`, `writeDigest`, `requestDigest`; `ServerAgent.dailyDigest`). Adapters untouched (T1: `tcms_read_home`,
`tcms_write_digest`, gated `project:contribute`, `tcms home`). Factories `needsYou…`, `homeActivity`, `aiShare`,
`digest…` in the packages' fixtures (`aNeedsYou…` in the web's); list wrappers default empty. SDK and parser not re-read
(no registration written). Red on arrival: `frontend` `StacksSettingsPage.test.tsx` default procedure and `PackJourneys`
J5 (plan 046 D33). `HEAD`-only check of a red: `git archive HEAD` into a temp dir and link `node_modules`.
2026-12-23, 046 T1 (on `41f73439`, uncommitted tree): findings are on both surfaces (surface spec ~~§3.23~~ §3.24): `release findings|finding|finding-save|finding-note`, `tcms_read_findings`, `tcms_write_finding`; no log, close, reopen or assign. **61 tools, 123 commands.** Shared rules (unknown report members refused, `rowVersion`, 20 files, number → id) in `client/src/core/finding.ts`; `draftsBeside` in `core/files.ts`; printing in `cli/src/finding.ts`; `mcp/src/finding.ts`. Argument helpers (`oneOf`, `onlyArguments`, `picked`, `releaseIdOf`) are in `mcp/src/input.ts`; `projectUploadLink` in `mcp/src/uploadLink.ts`. Entry: `npx vitest run --root <cli|mcp> src/findings`. Both `guideCopies.test.ts` red until the guide lists them (plan 046 D20, G1). `cd packages` in a subshell: a gate run from the repo root walks up out of the worktree. Unverified against a server.
2026-12-23, 046 C1 (on `41f73439`, uncommitted tree): `openapi.yaml` carries findings (`listFindings`, `createFinding`, `getFinding`, `updateFinding`, `assignFinding`, `addFindingNote`, `listSimilarToFinding`, `logFinding`, `closeFinding`, `reopenFinding`, `getFindingFile`, `removeFindingFile`; 20 schemas; `rowVersion` is the concurrency member; plan 046 `As built` and D16/D17 have the readings). Adapters untouched (T1: no log, close or assign arm). `TestVerdict.finding` sits on the verdict itself, so `testVerdictSummary` drops it with `runEvidence`. Factories `finding…` / `similar…` in the packages' fixtures, `aFinding…` in the web's (`aUserRef`, not `anUserRef`). The walkers need no change. To add a large contract block, a script with one asserted replacement per anchor is quicker than many edits. Red on arrival: `frontend` `RunbookJourneys.test.tsx` J2 (no double for `/issues/{key}/refinement`).
2026-12-23, 047 T1 (on `fc683af9`, uncommitted tree): `tcms_read_case_suggestions` (`mcp/src/reads.ts`) and `tcms_write_case_suggestions` (`writes.ts`); CLI `issue cases KEY [--stack --release]` (`cli/src/reads.ts`, printing `issueCases.ts`). 56 tools; `@modelcontextprotocol/sdk` 1.32.1; `issueKeyOf` is in `mcp/src/input.ts`. A new tool also moves: `writes.test.ts` count, `writeConformance.test.ts` `INVOCATIONS`, `gen:tool-scopes`, the surface spec, `frontend/src/features/help/sections.tsx` (`mcp` `guideCopies.test.ts`; red until it names these two, plan 047), and `reads.test.ts`/`server.test.ts` when it raises its result ceiling.

2026-12-23, 047 Q6 (on `fc683af9`, uncommitted tree): case-suggestion acceptance tests are `cli/src/issueCases.acceptance.test.ts` and `mcp/src/caseSuggestions.acceptance.test.ts`, built and listed, never run; T1 turns them green. They fix the tool inputs (`issue`, `view`, `stack` + `release`, `action`, `suggestions[]`, `testCase`, `reason`) and the `issue cases` output shape: plan 047 Q6 As built. MCP SDK and parser not re-read (no registration written).

2026-12-23, 047 C1 (on `fc683af9`, uncommitted tree): `openapi.yaml` carries case mapping (`listCaseSuggestions`, `suggestCases`, `acceptCaseSuggestion`, `rejectCaseSuggestion`, `getCaseSuggestionMaterial`, `requestCaseSuggestions`, `addIssueTestCases`, `getReleaseIssueCases`; `ReleaseIssue.cases`; `issueKey`/`reason` on proposals). Adapters untouched (T1); `AiProposalInput.issueKey`/`reason` wait in `UNOFFERED`. Factories `caseSuggestion…`, `releaseCase…`, `caseCounts`, `proposalSummary` (web: `a…`, `anAiProposal`, `anAiProposalSummary`). Shape readings: plan 047 D15. Nothing run against a server. `modules/ModulesJourneys.test.tsx` AC7 TP-007 is red on `fc683af9` itself.
2026-12-23, 045 T1 (on `fc683af9`, uncommitted tree): runbooks and runs are on both surfaces (surface spec §3.21): `release runbook|runbook-save|run-start|run-result|run-finish|runs`, `pack-save --no-screen`; `tcms_read_runbook`, `tcms_write_runbook`, `tcms_write_runbook_run`. **57 tools, 118 commands.** Shared rules (unknown members refused, `replaces`/test id pairing, outcome/surface, drafts) in `client/src/core/runbook.ts`; printing in `cli/src/runbook.ts`; `mcp/src/runbook.ts`; the upload-link `curl` line moved to `mcp/src/uploadLink.ts`. 403 `assistant-not-allowed`, 409 `runbook-changed` / `run-finished` copy in `core/refusal.ts`. No endpoint of the group takes `Idempotency-Key` or `If-Match`. Entry: `npx vitest run --root <cli|mcp> src/runbook`. Both `guideCopies.test.ts` red until plan 045 G1 adds the guide lines (D20). Unverified against a server.

2026-12-23, 045 Q6 (uncommitted tree): runbook acceptance tests are `runbook.acceptance.test.ts` in `cli/src` and `mcp/src` (built and listed, never run). They fix the flags and tool inputs, plan 045 D18.

2026-12-23, 045 C1 (on `fc683af9`, uncommitted tree): `openapi.yaml` carries runbooks and runbook runs (15 operations, 33 schemas; plan 045 `As built` under C1 has the shape choices). Adapters untouched (T1). `runEvidence` sits on `TestVerdict` itself (D16), so `testVerdictSummary` drops it. Factories `runbook…`, `run…`, `packCheck…` in both fixture files (web: `a…`/`an…`). The walkers need no change for new schemas: check new factories with a throwaway test calling `violationsOf`. A one-line `description:` starting with a backtick needs double quotes or `gen:api` fails. Check a contract for a generator or C# break without touching the tree: run `tools/Tcms.ContractGen` from a scratch folder holding `backend/Tcms.slnx`, `backend/src/Tcms.Http/Contract/` and `docs/specs/openapi.yaml`.
2026-12-23, 048 T1 (on `fc683af9`, uncommitted tree): story refinement is on both surfaces (surface spec §3.21):
`issue refinement` (`cli/src/refinement.ts` renders), `tcms_read_refinement` / `tcms_write_refinement`
(`mcp/src/refinement.ts`). **56 tools, 113 commands.** `guideCopies.test.ts` is red in both packages until
`frontend/src/features/help/sections.tsx` lists them (plan 048 D20, G1). A new raised result ceiling moves
the lists in `mcp/src/server.test.ts` and `reads.test.ts`. Unverified against a server.

2026-12-23, 048 Q4 (on `fc683af9`, uncommitted tree): refinement acceptance tests are `refinement.acceptance.test.ts` in `cli/src` and `mcp/src` (built and listed, never run); T1 turns them green. They fix the tool inputs and the printed words, plan 048 D17. In a test helper, the SDK's `listTools()` tool fits `{ inputSchema: { properties?: object | undefined } }`, not `Record<string, unknown>`.

2026-12-23, 048 C1 (on `fc683af9`, uncommitted tree): `openapi.yaml` carries story refinement (`getRefinement`, `proposeRefinement`, `acceptRefinementItems`, `rejectRefinementItems`, `getRefinementMaterial`, `requestRefinement`; 24 `Refinement*` schemas plus 3 enums; `BoardIssueCard.refinementWaiting`). Adapters untouched (T1). Factories `refinement…` in the packages' fixtures, `aRefinement…` in the web's; type aliases only in `frontend/src/api/types.ts`. Readings in plan 048 D14. The contract is OpenAPI 3.1 written with `nullable: true`; a response's inline objects get named component schemas here, so no generated C# name shifts. To try the C# generator without writing B-task files: `rsync` `backend/` (no `bin`, `obj`) and `openapi.yaml` to a temp dir and run it there. Piping a gate into `tail` hides its exit code: `set -o pipefail`.

2026-12-23, 044 T1 (on `19fdb2af`, uncommitted tree): area packs are on both surfaces (surface spec §3.20): `release pack` / `release pack-save` (`cli/src/releasePack.ts` renders; `asBlock` in `output.ts` keeps line breaks and drops control characters), `tcms_read_pack` / `tcms_write_pack` (`mcp/src/releasePack.ts`), `packAreaId` in `client/src/core/releasePack.ts`, 409 copy for `entry-held` / `entry-changed` in `core/refusal.ts`. **54 tools, 112 commands.** A new tool or command also moves: both `writeConformance.test.ts` tables, `mcp/src/writes.test.ts` count, the raised-result lists in `server.test.ts` and `reads.test.ts`, `gateway/src/tools.generated.json`, the surface spec, and `frontend/src/features/help/sections.tsx` (both `guideCopies.test.ts`; red after T1 because its prompt barred `frontend/`, plan 044 D19). Unverified against a server.

2026-12-22, 044 Q5 (on `19fdb2af`, uncommitted tree): pack acceptance tests are `releasePack.acceptance.test.ts` in `cli/src` and `mcp/src` (built and listed, never run). They fix the tool inputs, plan 044 D17: `release` is the release id; `area` must also take the id or `none` for the writing job. Packages gate without running: `npm run build && npm run lint --workspaces && npx vitest list --root <pkg> <file>`.

2026-12-22, 044 C1 (on `19fdb2af`, uncommitted tree): `openapi.yaml` carries area packs (`getReleasePack`, `getPackPrompt`, `getPackMaterial`, `savePackEntry`, `setPackNote`, `requestPackWrite`; `CheckedSurface.EVIDENCE`; `sheetWritten`/`sheetTotal`, `Stack.testProcedure`, `AiJob.subjectId`/`subjectKey`). Adapters untouched (T1) except the `evidence` word in `cli/src/releaseContents.ts`. Factories `releasePack`, `packIssue`, `packEntry`, `packMaterial`, `packPrompt`… in both fixture files (web: `a…`). Rules the spec left open are plan 044 D15. Check a flow-style edit for split descriptions by parsing the YAML for keys that contain a space and hold null (20 such already on `19fdb2af`). A throwaway factory check is a temporary `client/src/test/*.test.ts` over `violationsOf` + `contractDocument()`. Beyond a C1 gate, `frontend/src/api/contract*.test.ts` checks the web's use of the contract.

2026-12-22, 043 T1 (on `2083052f`, uncommitted tree): release testing is on both surfaces (surface spec §3.19): `release show --passed-keys|--failed-keys`, `release area --start`, `issue edit --must-test|--no-must-test`, `tcms_read_release {contents}` with states and key lists, `set-area {started}`, `mustTest`, `failedVerdict`. `currentVerdict` / `testKeys` in `client/src/core/releaseContents.ts` (a `CLEARED` row is no verdict); `asData` (one line of other people's text) is in `cli/src/output.ts`. `fileOf` also finds verdict files. `403 person-required` has its own copy in `core/refusal.ts`: the surfaces only ever hold a token. No verdict, production, smoke or close command, by design. CLI and MCP doubles are contract-checked, so build issue types and workflows from `issueType()` / `projectWorkflow()`, never literals. MCP tool descriptions are near the 2000-byte cap: `tcms_read_issue` 1957, `tcms_write_issue` 1868. Unverified against a server.

2026-12-22, 043 C1 (on `2083052f`): `openapi.yaml` carries release testing (10 operations: verdicts, smoke test and its files, production, close; `ForbiddenOrPersonRequired`; `NeedStage.PRODUCTION`, `NeedLink.failed`, `mustTest`, `failedIn`, `failedVerdict`). Adapters untouched (T1) except the `PRODUCTION` word in `cli/src/needs.ts`; `'IssueInput.mustTest'` waits in `UNOFFERED`. Readings in plan 043 D16. A member added to a stage enum breaks the `satisfies Record` maps in `cli/src/needs.ts` and `frontend/src/lib/labels.ts`, and a flow-style `{ … description: a, b }` in the contract silently splits at the comma: quote it.

2026-12-22, 042 T1 (on `5c58242a`): needs and the joint cut are on both surfaces (surface spec §3.18): `issue need`/`unneed`, `release cut --with … --accept-unmet`, `cli/src/needs.ts` (unmet rule, need printing), `tcms_write_issue` `need`/`unneed`, `needRow` in `mcp/src/reads.ts`. `tcms_write_issue` is now a `deletes` tool: a new delete arm also moves `gateway/src/tools.generated.json` (`npm run gen:tool-scopes -w @tcms/mcp`), the destructive list in `mcp/src/server.test.ts` and both `writeConformance.test.ts` tables. An MCP tool description is capped at 2000 bytes (`writes.test.ts`); `tcms_write_issue` is at about 1870. A key that is a path segment of a DELETE is shape-checked in the adapter. `release cut` refuses unmet needs with `UnmetNeeds` → exit 6.

2026-12-22, 042 Q4 (on `5c58242a`): needs acceptance tests in `packages/{cli,mcp}/src/issueNeeds.acceptance.test.ts`, listed and not run; T1 turns them green. They fix `tcms_write_issue {action: need|unneed, issue, needs}` and the `issue show` headings `Needs` / `Needed by` (plan 042 Q4 `As built`). `npm run build` type-checks test files too (`tsconfig.json` includes `src`).

2026-12-22, 042 C1 (on `5c58242a`): `openapi.yaml` carries issue needs and the joint cut (`addIssueNeed`, `removeIssueNeed`; `NeedStage`, `NeedLink`, `CardNeed`, `IssueNeed`, `NeedPair`, `CutRef`; `409 release-needs-unmet`). Adapters untouched (T1); plan 042 D14 has the readings. Factories: `needLink`, `cardNeed`, `issueNeed`, `needPair`, `cutRef` (web: `a…`/`an…`). A newly required member on a nested item (`ReleaseIssue.tasks[]`) breaks inline literals in older tests: default it in the factory first. Web walker is `frontend/src/api/contractBodies.ts` (`responseSchemaOf` / `requestBodyOf`, lower-case method), not the packages' `contractDocument()`.

2026-12-22, 041 T1 (on `562a0ff2`): the release cut is on both surfaces (surface spec §3.17): `release cut` / `release area` / `release move-part` in `cli/src/writes.ts`, contents rendering in `cli/src/releaseContents.ts`, `tcms_read_release {contents}` (grouped, paged), `tcms_write_release` `set-area` / `move-part`; grouping, the read-and-send-back `PUT …/areas` body and owner lookup in `client/src/core/releaseContents.ts`. `CommandContext.confirm` / `Declined` is how a command asks after showing something. Still 52 tools; `gateway/src/tools.generated.json` holds only name/write/deletes, so a new arm does not change it. Gate filters `src/releaseCut`; a changed arm list also pins in `mcp/src/writes.test.ts`. Unverified against a real server.

2026-12-22, 041 Q4 (on `562a0ff2`): release-cut acceptance tests in `packages/{cli,mcp}/src/releaseCut.acceptance.test.ts`, listed and not run; T1 turns them green. They fix the syntax of `release area`, `release move-part`, `tcms_read_release {contents}` and the `set-area` / `move-part` arms (plan 041 Q4 `As built`).

2026-12-22, 041 C1 (on `562a0ff2`): `openapi.yaml` carries the release cut (`getCutPreview`, `cutRelease`, `getReleaseContents`, `setReleaseArea`, `moveReleaseIssue`; `cutBy` on releases, `releaseAreaLimit` on project settings, `422 release-frozen` on `deleteIssue`). Adapters untouched (T1). `CutInput` / `ReleaseAreaInput` members are all required, nullable; contents list only `IN` issues (plan 041 D13, D14). The new operations say ``Requires `key` ``. Factories: `releaseContents`, `cutPreview`, `cutResult` … in both fixture files. Contract walker for a throwaway factory check: `violationsOf(contractDocument().components.schemas.X, body)`.

2026-12-22, 050 T1: module switches are on the surface. `ToolDefinition.module` + `isListed(tool, held, modules)` / `offModule` (`mcp/src/tool.ts`), `Reach.modules`, `module-off` in `client/src/core/refusal.ts`; surface spec §3.15. A new tool of Time, Staffing, Clients or Billing must name its module. There is no `cli/src/reads.test.ts`.

2026-12-22, 050 Q3 (on `aa859fc2`): module-switch acceptance tests in `packages/{cli,mcp}/src/modules.acceptance.test.ts`, listed and not run; T1 turns them green. An MCP test turns a module off by overriding `/me/permissions` with `{...permissions(keys), modules: allModules({…})}` (`mcp/src/test/harness.ts`).

2026-12-22, 050 C1 (on `7f3ad2c1`): `openapi.yaml` carries the module switches (`CompanyModules`, `modules` on `/me/permissions`, `PUT /company/modules`; `403` `module-off` via responses `ForbiddenOrModuleOff`/`ModuleOff`; no CLI or MCP command yet, T1 adds the hiding). Test builders: `permissions` + `allModules` in `packages/client/src/test/fixtures.ts`.

Baseline: `fe9ce407` + 039 T3, 2026-12-21 (the job runner, see "Assistant gateway"). Before it: `5560277d` + 039 T2 (the gateway, see "Assistant gateway"; `packages/mcp` gained `toolScopes.ts`, 51 tools / 24 write). Earlier: `e09de225` + 039 C1 (`openapi.yaml` carries the AI surface: tag `assist`, 16 operations, 14 schemas, scheme `gatewaySecret` (operation-level `security`) for `/assist/gateway/**`; no CLI or MCP command, so the surface document and the counts below are unchanged; `packages/gateway` is T1's, built 2026-12-21). Earlier: `07798581` + 038 T1 (CLI and MCP issue reads serve `branchName`, `pullRequests`, `mergeWaiting`; board cards serve `mergeWaiting`; connections are not on the surface). Earlier: `f0bf2e63` + 038 C1 (GitHub connections and pull requests on an issue in `openapi.yaml`). Earlier: `036975c9` + 037 T1 (CLI, MCP and the core are on stacks, open releases, Blocked and the three-column board; `frontend/` is not). Keys, gates and refusal date from
034 T1; other sections from `e784e811`, 2026-09-07.
040 C1 (2026-12-22, content in `f5456fd0`): `openapi.yaml` carries issue sorting (7 operations, `Issue.suggested`/`sortingPending`, `areaId` for `featureId`); no CLI or MCP command yet (T1), six `IssueInput`/`IssueUpdate` fields sit in `shapesContract.test.ts` `UNOFFERED` until then.
Trust this as a lead, not evidence; `CLAUDE.md`, `docs/specs/openapi.yaml` and
`docs/specs/2026-08-08-mcp-tool-and-command-surface.md` outrank it.

## Version lane
- Node ≥ 22.12, TypeScript `~6.0.2`, `strict`. `@modelcontextprotocol/sdk` **^1.32.0**, installed 1.32.1
  (`#volatile` — a lockfile bump moves it with nothing else moving; re-read `packages/mcp/package.json`).
- `@vitest/coverage-v8` is **not** declared: `npm i --no-save @vitest/coverage-v8@<vitest version>`.
- No CLI parser library: `node:util` `parseArgs` in **strict** mode, fed by a per-command
  `OptionSpec`. An undeclared flag is a usage error, not a silent `true`.
- Lint is `oxlint` at 0 warnings; tests are Vitest. No Docker, no backend needed.

## Build, run & test
- `cd packages && npm run build` is the gate. **Never `--workspaces`** — that runs alphabetically,
  so `cli` typechecks against a stale `client` dist. The root script names client → cli → mcp.
- `npm run lint --workspaces`, `npm run test:run --workspaces`,
  `npm run pack:release -- --version 0.0.0 --out /tmp/rel` (a CI gate).
- ~~Run all of it on `shanks` through `~/bin/tcms-remote` — standing directive. Targeted
  `npx vitest run <file>` locally is for debugging only.~~ → superseded 2026-12-16: gates run locally.
- Live smoke for files and comments: `scripts/smoke-files.mjs` (header says how). A throwaway stack:
  `docker compose -p <own name> --env-file <copy of .env.example with other ports> up -d --build
  postgres migrate backend`; `TCMS_BASE_URL` = the API's address, or the upload link 404s.
- Smoke by hand: `node cli/dist/main.js help`, `node cli/dist/main.js format <entity>`,
  `node mcp/dist/main.js --help`. `tcms format` is the one offline command.

## Layout
- One npm workspace root at `packages/`, deliberately **not** the repo root. Three packages:
  `@tcms/client` (generated `schema.ts` + the shared core), `@tcms/cli`, `@tcms/mcp`.
- The contract document for this surface is
  `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` — §3 is the tool table, §3.4 the issue
  verbs, §6 the CLI, §8 what the checks are.
- The **core** is `client/src/core/`: one file per concern, no folders under it. 022 T3a added
  `markdown.ts` (TCMS spec markdown, both directions) and `processes.ts` (the five processes),
  both pure and both exported from `client/src/index.ts`.
- `mcp/src/process.ts` is the `tcms_process` tool, built exactly like `shape.ts`; `mcp/src/server.ts`
  holds the `prompts` capability, `ListPrompts`/`GetPrompt`, and the `tcms://process/{name}`
  resources beside `tcms://shape/{entity}`.
- Registries: `mcp/src/tools.ts` (`whoami` + `shape` + `READ_TOOLS` + `WRITE_TOOLS`) and
  `cli/src/commands.ts` (`READS` + `WRITES`). Everything else derives from those two lists — **and
  that is load-bearing rather than tidy**: 012 T5 added 8 commands and 2 tools, and neither
  `commands.ts` nor `server.ts` needed a line, consent prompt for the new delete arm included.
- ~~Sizes as of 022 T3b: **45 tools** and **94 CLI commands**~~ → 036 T1: **51 tools** and ~~103~~ 037 T1: **105 CLI commands** (+`issue block`, `issue unblock`; the tool count is unchanged)
  (+`stack list`, five stack writes, `issue edit`; −`release create|publish|delete`, `issue release`). Earlier: 035 T1: **51 tools** (guide:
  Reading 23, Writing 24) and **100 CLI commands**. Three places carry a count and all three are pinned: `writes.test.ts`'s
  `is 51 tools`, `sections.tsx`'s `51 tools` prose (two places), and §6/§3 of the surface document. `sections.tsx` also carries
  three GROUP headings (`Orientation — 4`, `Reading — 21`, `Writing — 20`) that **nothing pins** —
  the test compares the names and the total, so a heading contradicting its own list ships green.
  012 did it and so did some slice between 016 and 022: `Writing` said 19 over a list of 20 until
  022 T3b counted them. **Count the list items by hand every time**; note also that the guide's
  three groups are NOT the registry's split (`tcms_report` is under Writing, `tcms_triage` under
  Reading), so `READ_TOOLS.length` is 22 while the guide's Reading list is 21. **§3's TABLE is not pinned either**: 013 T4 moved the
  heading's count to 30 and never added rows 29 and 30, and it sat wrong for two slices; 016 T1
  added them.
- **`findCommand` tries three words, two, then one.** `issue cases set` is the only three-word name
  and `issue cases` is a real command, so shortest-first would resolve the write to the read with
  `set` as the issue key. `guideCopies.test.ts`'s parse has the same ceiling and had to move with it.

## Seams to reuse
- **TCMS spec markdown** — `client/src/core/markdown.ts`, the only text↔`DocBlockInput[]`
  converter and deliberately not an endpoint. `blocksFromMarkdown(text, {mode, current?,
  dropLinked?})` → `{blocks, labels, warnings}` or throws `MarkdownError` (extends
  `TcmsClientError`, so `describeFailure` maps it to `invalid_input`) naming the line;
  `markdownFromBlocks(blocks)`; `anchorsFor(labels, page)` resolves a label to a block id **by
  index**, because the response is the page in the order the blocks were sent. The `{#…}` anchor is
  a UUID (an existing block's id, kept) or a label (a new block); the UUID test runs first and that
  order is the rule. The linked-block refusal lives here, not behind a prompt: an edit that drops a
  block cases claim is refused naming the block and the `sourceKey`s, unless `dropLinked`.
- **The process catalogue** — `client/src/core/processes.ts`: `PROCESSES` (five), `processNamed`,
  `processGuideFor` (long form, rendered like `guideFor`), `processCatalogue` (one line each).
  A step carries `does · tool? · cli? · permission? · check · trap?`; `cli` absent means **the CLI
  genuinely has no such command** — `tcms_orient` and `tcms_report` have none — and the renderer
  says so rather than leaving the step looking complete.
- **One shape catalogue, five renderers**: `client/src/core/shapes.ts`. `jsonSchemaFor` (MCP),
  `optionSpecFor` / `usageFor` / `flagOf` (CLI), `templateFor`, `guideFor`. A field added there
  reaches both adapters; a field hand-written on one is what `writes.test.ts` and `format.test.ts`
  exist to catch. `FieldSpec.type` gained `'number'` in 011 T5 for `estimateHours` (`format: double`).
- **Envelope**: reads answer `{items, page, size, total, hasMore, truncated}` (`reads.ts`'s `window`
  / `paged`); writes answer the contract resource; refusals are composed once in
  `client/src/core/outcome.ts` + `refusal.ts` and rendered by `mcp/src/result.ts`.
- **The markdown route through both adapters** — MCP `tcms_write_doc_page {markdown}` and CLI
  `doc create/edit --from`. The MCP argument takes the TEXT and the CLI flag takes a **PATH**
  (`-` is stdin, `readTextFile` in `cli/src/context.ts`); that asymmetry is the medium, not an
  inconsistency. Both refuse `markdown` + `blocks` together, both answer/print **`anchors`**
  (label → block id, the only place a label's id exists), and both read the page first on an edit
  — for the linked-block refusal **and** for `DocPageInput.title`, which the contract requires of
  any body edit (`core/rewrite.ts`'s `docPageInputFrom`, added by 022 T3b). **The version still
  does not come from that read**; `--lock-version` / `lockVersion` is still demanded.
- **`verifies` on a proposal**: MCP takes `[{page, block, relationship?}]` and resolves `page`;
  the CLI takes `--verifies DOC-7:<blockId>`, repeatable, and files `VERIFIES` only. The block id
  is **not** checked client-side (it is checked at accept); `relationship` **is**, against the
  catalogue's enum, because a fixed three-word vocabulary needs no project state to judge.
- **`spec import`** (`cli/src/writes.ts`) is the surface's only composite write and is CLI-only by
  decision (design §6). Its `Idempotency-Key`s are `sha256(bundle)[0..32]` + `-page` / `-case-<i>`
  / `-plan`, so an unchanged re-run replays; a refusal prints the ledger of what landed to stderr
  and rethrows so `main` maps the exit code.
- **Write mechanics** are declared, never inferred: `ToolArm.kind` / `Command.write.kind` ∈
  create · edit · state · delete, and `client/src/core/mutation.ts` (`createIntent` / `editIntent`)
  is the only place a header is generated.
- **Paging**: `PAGING_PROPERTIES` + `clampPageSize` (default 25, max 200). Most list endpoints are
  unpaginated on the wire, so the window is client-side and bounds the *model's* context.
- ~~**Release version → id**: `releaseOf` / `releaseIn` take a version.~~ → 036 T1: **`STACK [VERSION]`**.
  `releaseOf(context, stack, version?)` (`cli/src/reads.ts`) and `releaseIn(session, stack, version?)`
  (`mcp/src/reads.ts`) return `{stack, release}`; no version is the stack's open release. The pure rules
  (names, refusals, the three release words) are `client/src/core/stacks.ts`: `stackNamed`, `stackToSet`,
  `clearsStack`, `releaseOfStack`, `releaseWordOf`, `releasePlanFor`. `stackOf`/`stacksOf` (CLI) and
  `stacksIn` (MCP) fetch `GET …/stacks`; both adapters throw the core's `TcmsClientError`, which maps to
  `invalid_input` (CLI exit 2).
- **Board name → id**: `boardOf` (`cli/src/reads.ts`) and `boardIn` (`mcp/src/reads.ts`), each
  imported by its own package's `writes.ts` rather than copied. Optional — one board is defaulted,
  two or more is a refusal listing them (plan 012 D-t). Same shape for labels: `labelIds` /
  `labelIdsIn` resolve names against `GET …/labels`, and an assignee name against
  `GET …/members` (`project:read`; `/users` is off this surface per §3.3).
- **Display keys, never UUIDs**: `resolveId` / `classify` / `resolveProject` in
  `client/src/core/resolve.ts`. Per-project vocabulary (execution status, issue type, issue status)
  is taken as a **name** and resolved against the project's own list — `namedIn` in
  `mcp/src/writes.ts`, `namedInWorkflow` in `cli/src/writes.ts`.
- **Config**: `TCMS_URL` + `TCMS_TOKEN` (CLI: also `--url`, `--timeout`, `--project`). No config
  file, no keychain. The MCP HTTP transport takes the credential per request instead.
- Fixtures for every doubled resource: `client/src/test/fixtures.ts`, `Partial<T>` in and `T` out.
  **`contractBodies.ts` is NOT that file** — it is the schema walker, its marked region is
  `violationsOf` and friends, and it holds no response bodies at all. Plan 016 T1's own prompt said
  to put fixtures in its shared region; there is nowhere in it for one to go.
- **A read tool may be `any`-gated too.** `tcms_read_timesheet` (016 T1) is the first: `time:log`
  reads your own period, `time:approve` reads the approvals queue, and one noun with two audiences
  is one tool with a `narrow(held)` sentence rather than two tools differing by a boolean.

- **038 C1 (GitHub, contract only):** operations `listGithubConnections`, `connectGithub` (201 first, 200 on
  rotation; the secret is only ever in that response), `disconnectGithub` (204, idempotent),
  `receiveGithubDelivery` (`/hooks/github/{hookId}`, `security: []`, free-form body, bodiless 401).
  Schemas `GithubConnection`, `GithubConnectionSecret`, `IssuePullRequest`, `PullRequestState`,
  `MergeWaitingReason`; `Issue` gained `pullRequests`, `branchName`, `mergeWaiting`, `BoardIssueCard`
  gained `mergeWaiting`. Fixtures: `issuePullRequest` / `githubConnection` / `githubConnectionSecret`
  (packages), `anIssuePullRequest` / `aGithubConnection` / `aGithubConnectionSecret` (frontend, whose
  `api/types.ts` gained the five aliases). `shapesContract.test.ts` stayed green: nothing offers these
  fields until T1. `contractBodies.ts` needed no edit (no new schema keyword).

## Conventions observed
- `projectId` / `companyId` appear in **no** tool schema (§4.1); they come from the session.
- A tool's `gate` is a **listing** rule, never authorization — the server always decides.
  `mode: 'any'` is for a gate whose keys a real role holds only some of (`tcms_write_backlog`,
  `tcms_write_release` since 034), and such a tool carries a `narrow(held)` sentence.
- 11 `PROJECT` keys (roles spec §A2–§A3). Manager-only: `MANAGER_ONLY_PERMISSIONS` in
  `client/src/core/refusal.ts`, pinned to §A3 by `core.test.ts`; the 403 copy and the MCP
  instructions read it. `ToolArm.permissionFor` is gone.
- `client/src/test/retiredKeys.test.ts` fails on a retired key or role in any literal under
  `packages/*/src`.
- `writeConformance.test.ts` compares an arm's key with the operation's ``Requires `key` `` sentence
  in `openapi.yaml`: change the two together.
- Every tool description ≤ 2 KB; `additionalProperties: false` on every input schema.
- A conformance table with no entry for a registry row **fails**, never skips —
  `INVOCATIONS` in both `writeConformance.test.ts` files, `TOOL_FOR` / `COMMAND_FOR`.
- **The catalogue↔surface pins are what a catalogue-before-adapter task collides with.**
  `mcp/src/writes.test.ts` ("declares every field the catalogue offers") and
  `cli/src/format.test.ts` ("gives every field a flag the command actually takes") both go red the
  moment a `FieldSpec` has no argument behind it. ~~022 T3a's `PENDING_ON_THE_SURFACE` maps~~ →
  **both deleted by 022 T3b**; the two checks are now bare `expect(gaps).toEqual([])`. **A field
  added to `shapes.ts` reddens both adapters' suites in the same run**; budget for it.
- **`contractExchange` checks the body a command SENT, not only the one a stub served**, and it is
  the check that finds an adapter composing something the contract refuses. 022 T3b hit it twice on
  its first run: `DocPageInput.title` missing from a whole-body page edit (a defect predating the
  slice, on both surfaces, invisible because no test drove such an edit to the `PATCH`), and a
  `relationship` outside the enum being forwarded rather than refused.
- A shortfall is recorded in a named map with what it costs (`CREATE_WITHOUT_A_KEY`, `UNOFFERED`),
  and each map is pinned both ways so a stale entry fails too. **`UNOFFERED` is the one that finds
  a contract amendment nobody wired**: `shapesContract.test.ts` fails when a property of a shape's
  contract schema is on neither adapter, and it is what caught `IssueInput.releaseId` in 013 T4.
- **`ToolArm.kind: 'delete'` is the consent gate and nothing else checks it.** `delete` and `state`
  both imply no header, so `writeConformance.test.ts` passes either way; `annotationsFor` reads the
  kind for `destructiveHint` and `server.ts` refuses when there is no channel to ask on, and the
  CLI's `main.ts` raises its confirmation off the same field. A delete declared `state` ships with
  no prompt and nothing red. Plan 013 T4 spelled both release deletes `state`; T4 corrected it and
  wrote a test per surface that asserts the kind directly.
- **`ReadinessSummary.casesPassed`/`casesFailed` are null, not zero, when `hasRun` is false**, and
  every rendering has to keep them that way — `tcms release list` prints the words `no run yet`. A
  `?? 0` between the wire and a cell turns *nothing has been tested* into *nothing failed*, and no
  type in this tree would notice. The `readinessSummary()` fixture defaults to the untested state
  for exactly that reason.
- Superseded prose is struck through and kept. A path named in a comment must exist —
  `client/src/test/citedFiles.test.ts` scans `packages/**`, `frontend/src/**`, `docs/specs/*.yaml`
  and `backend/{src,tests,tools}/**/*.cs` (033 S1; `.java` names resolve against
  `docs/dotnet-port/java-inventory.tsv`), so a stale citation in another stack reddens *this* job.
  The roots and `proseOf` are in `client/src/test/corpus.ts`, shared with `tierClaims.test.ts`.
- `frontend/src/features/help/sections.tsx` is pinned by `guideCopies.test.ts` in **both** packages:
  its tool list, its command list and its `N tools` count. A registry change means editing it —
  measured in 012 T5, where it was one of three files outside `packages/*/src` that a registry
  change forced. The other two: `client/src/test/fixtures.ts` (a factory per resource, because
  §203's exchange check compares every doubled body to `openapi.yaml`) and `mcp/src/server.test.ts`
  (§213's exact `tools/list` comparison — its expected side is now `TOOLS.filter(isListed)`, since
  `tcms_write_backlog` is the first tool an `Agent` credential is correctly not shown).
- **A success can carry bad news and must still be a success.** `tcms board move` prints a WIP
  breach and exits 0; `tcms rank` prints a rebalance and exits 0; both reach the model as data on
  the MCP side. A non-zero exit would make a WIP limit something a CI step fails on.
- **Cross-field input rules are refused locally, before the request** — `rank`'s exactly-one-of
  `--after`/`--before`, `doc link`'s exactly-one-of `--case`/`--suite`. The endpoint answers 400
  either way; what is gained is a message naming the flags a person typed rather than the JSON
  fields they never composed.

## Known unknowns
- `#volatile`: the installed MCP SDK version; the live API's actual behaviour (every check here
  reads `openapi.yaml`, not a running server).
- §8.1's permission check reads an operation's prose for the literal word `Requires`. Neither the
  tracker nor the **board** nor the **release** operations use it, so that assertion is **skipped**
  for the eight `tcms_write_issue` arms, all four of `tcms_write_backlog`'s and all four of
  `tcms_write_release`'s — recorded in the contract document §3.4, §3.5 and §3.6.
- `PATCH /labels/{labelId}` declares no `If-Match` and `Label` carries no `lockVersion`, so
  `tcms_write_backlog.label-update` is in `CREATE_WITHOUT_A_KEY` with what it costs. **013 T4 added
  two more of the same shape** — `tcms_write_release.update` and `tcms_write_issue.release`, both
  `PATCH`es with no version on the wire — so the map now has five members across the two packages
  and the pattern is the contract's rather than any one endpoint's.
- ~~Nothing in `packages/` has been exercised against a live instance~~ → 035 T1 ran the file and
  comment verbs against a local stack. The rest of the surface is still only checked against doubles.

## Lane: the .NET port tools (`scripts/dotnet-port/`, plan 025 T1)
~~Live.~~ → retired by 033 I1: the scripts are deleted and the TSVs are frozen in `docs/dotnet-port/`.
- Python ≥ 3.12 via `uv run` (uv 0.13.16 here; system Python is 3.9). Pins live in each script's
  PEP 723 block: `tree-sitter==0.27.0`, `tree-sitter-java==0.23.5`, `pyyaml==6.0.5` (`#volatile`).
  `_java.py`'s block is the one `tests/conftest.py` reads; keep the five blocks identical.
- Gate: `uv run --with pytest pytest scripts/dotnet-port/tests -q`, `uv run scripts/dotnet-port/inventory.py`,
  `uv run scripts/dotnet-port/check.py [--module a,b] [--strict]`. No Docker, no backend; ~3 s.
- `uv run --with pytest` gives pytest only, so `conftest.py` `uv pip install --target`s the pins into
  `$TMPDIR/tcms-dotnet-port-deps-<hash>` and puts it on `sys.path`. Needs `uv` on PATH.
- Outputs in `docs/dotnet-port/` (~~`backend-dotnet/port/`~~ → moved 2026-12-19, frozen): three generated TSVs (overwritten) and `ledger.tsv`
  (hand-kept; `inventory.py` only appends, byte-preserving). Columns and rules: `scripts/dotnet-port/README.md`.
- Measured at T1 (`b3f89e4e` + T1): 2,972 types (main 2,108 · test 864); 310/310 operations map to
  exactly one Java method, 0 `java_only`; 292 queries; only **96** records match a schema by exact
  name (166 more are `<Schema>View`, 41 enums share a schema name — not pre-filled).
- `check.py` finds C# types by regex (`class|record|struct|interface|enum`, comments stripped,
  `bin/`/`obj/` skipped); a nested type is `Ns.Outer.Inner` or `Outer+Inner`.

## Contract seams (035)
- Edit `openapi.yaml`, then `npm run gen:api` in `frontend/` **and** `packages/client/`. A required
  field added to a schema breaks typed literals in **frontend tests** as well as the factories, and
  literals served through a double fail only at run time: `cd frontend && npx tsc -b`, then the tests
  that serve the shape.
- Problem `type`s are bare slugs (`disk-nearly-full`, `not-your-draft`, `link-expired`).
- Shared upload refusals: `components/responses/UploadTooLarge` and `DiskNearlyFull`.
- A raw-body operation is `'*/*'` + `format: binary`; `contractBodies.ts` reads it as unchecked, like
  multipart.
- Adapters (035 T1): `client/src/core/files.ts` (open, upload, claim, download, the id check) and
  `cli/src/download.ts` (safe names, temp file then rename). A binary download answers through the
  harness `Answer.bytes`, which is not contract-compared.
- `ToolDefinition.hosted` + `shapedFor`: a tool's second shape where the server cannot see the
  caller's disk. `Session.localFiles` is false unless the stdio entry says so. Registry checks read
  the local shape only.
- `ToolArm.rule` / `write.rule`: a 403 that is about whose thing it is, not a missing key.
  `ToolArm.consequence`: the consent text for a delete that is not soft. `Picture` (mcp `result.ts`)
  is the one image answer. `TIMEOUTS.transfer` is 600 s. 413 is `invalid_input`; 507 is not retryable.
- `contractExchange.test.ts` fails a test file that builds its own `fetch`: extend the file's stub.
- **036 C1 (stacks, three release states)** — the contract moved, the adapters did not (T1 is next).
  `ReleaseStatus` is `OPEN|CUT|CLOSED`; no `createRelease`/`deleteRelease`/`publishRelease`, no `ReleaseInput`.
  Nine new operations (`listStacks`, `createStack`, `updateStack`, `reorderStacks`, `archiveStack`,
  `unarchiveStack`, `deleteStack`, `includeInRelease`, `excludeFromRelease`); stacks write
  `project:settings`, list `project:read`, releases `project:contribute`, include/exclude `issue:write`.
  Issue inputs: `stackId` + `release: TARGET|NONE` (no `releaseId`); `IssueReleaseState` TARGETING|IN.
  `Roadmap` is `{lanes:[RoadmapLane{stack,releases}], unscheduled}`; `listIssues?releaseId=` was added.
  `releaseStack` is on `IngestionInput`, `TestRunInput`, `TestRun`. Refusal `type`s are bare slugs
  (`stack-name-taken`, `stack-in-use`, `stack-has-history`, `stack-order-incomplete`,
  `release-version-taken`, `release-frozen`, `epic-has-no-stack`, `stack-archived`,
  `release-needs-stack`, `release-not-open`, `release-wrong-stack`). Stack operations lead with the key
  in backticks and do not say `Requires`. Three `UNOFFERED` lines wait for T1 (`IssueInput.stackId`,
  `IssueInput.release`, `TestRunInput.releaseStack`). `Roadmap`, not `RoadmapView`, is the schema name.
- **036 T1 (stacks on the surface)** — no tool added. `tcms_read_release` = stacks list (no args) / `{stack,[version],
  [readiness]}` / `{roadmap}`; `tcms_write_release` is `update` only, gate `all` `project:contribute`, no `narrow`;
  `tcms_write_issue` lost its `release` arm and gained catalogue fields `stack` (name|null → `stackId`) and `release`
  (`target|in|null`) on create/update; `tcms_write_run` create takes `releaseStack`. **`release` is up to two calls**:
  `target` = PATCH `TARGET` then `…/exclude`; `in` = `…/include` alone (after the PATCH when a stack is also set);
  null = PATCH `NONE`. CLI: `stack list|add|rename|archive|unarchive|delete`, `release list|show|edit` by stack,
  `issue edit --stack --release` (only those two flags), `issue create|run create --stack`. `release` flag words are
  `target|in|none`; `none` also clears `--stack`. **`result post` does not exist** — the stack rides on `run create`.
  `reorderStacks` is on neither surface. Pins moved: `server.test.ts`'s destructive list lost `tcms_write_release`;
  `frontend/src/features/help/sections.tsx` carries the command list (`guideCopies.test.ts`, both packages) and is
  outside `packages/` — edit it with any registry change. Surface doc §3.14.
- **037 C1 (three-column board)** — the contract moved, the adapters did not (T1 is next). New: `blockIssue`, `unblockIssue`
  (`issue:write`; `422 issue-done`, `400` on the reason); schemas `IssueBlock {reason,since,by}`, `BlockInput {reason 1–500}`,
  `BoardOpenRelease`, `IssueStatusRole` (TO_DO|WORKING|IN_REVIEW|DONE), `BoardKind`. `IssueStatusRef.blocking` gone, `role`
  (required, nullable, read-only) in; `blockedFromStatus` gone everywhere, `Issue.blocked` (required) and `IssueSummary.blocked`
  (optional) in. The project board card is **`BoardIssueCard`** (not `BoardCard`, which is `work`'s composite): `blocked, stack
  (StackRef), releaseState, releaseVersion, epicTitle` all required-nullable. `Board`/`BoardSummary.kind`,
  `BoardContents.openReleases`, `CardMoveInput.stackId`, `IssueInput.statusId`, `blocked` query on `listIssues` and
  `getBoardCards`. New problem `type`s: `issue-done`, `status-not-allowed`, `status-has-role`, plus 036's `release-wrong-stack`
  / `stack-archived` on the move. Workflow operations are `getProjectWorkflow` / `putProjectWorkflow` /
  `deleteWorkflowStatus`, the board read is `getBoardConfig`. `IssueInput.statusId` is in `UNOFFERED` with a standing reason (no
  consumer on either surface). Fixtures: `role: null`, `blocked: null`, card five nulls, `kind: 'BUILDING'`, `openReleases: []`.
- Files: `Attachment.url` is `""` on a draft; `X-Filename` is percent-encoded UTF-8 (plan 035 D15, D16).

## Blocked and the board move (037 T1)
- **Core** `client/src/core/boardMove.ts`: `isReleaseColumn(column)` (the column whose **default** status has role `DONE`), `stackForMove`
  (refuses a non-release column, `none`/null, unknown and archived — all before the request), `movedDoneWithoutRelease(result)` (reads the
  answer: status role `DONE` and `stack`/`releaseVersion` null), `noReleaseSentence(key, how)`, `blockReasonOf` (trim, 1–500), `blockedSentence`.
- **Surface names**: CLI `issue block KEY --reason`, `issue unblock KEY` (reads the issue first, only to say *Unchanged*), `issue list --blocked`,
  `board show --blocked`, `board move KEY --column C [--stack NAME]`. MCP `tcms_write_issue` arms `block` / `unblock` (`state`, `issue:write`,
  not catalogue actions: `reason` is `BlockInput`'s) and `move-card` + `stack`; `tcms_read_issue` / `tcms_read_board` take `blocked`.
  The "in no release" sentence goes to **stderr** on the CLI (exit 0) and is `notice` on the MCP answer (OQ2). `stack`'s MCP description is the
  catalogue's plus a move-card sentence (`withMoveCardStack`) — editing the catalogue text would reach `issue create --help` too.
- **The guide is in `frontend/src/features/help/sections.tsx`**, and `cli/src/guideCopies.test.ts` reads it: a new CLI command needs a `tcms …`
  line there or the cli package goes red. T1 added three; the `frontend/` suite was not run (no `node_modules` in that worktree).
- Registries pinned by name: `cli/src/writeConformance.test.ts` and `mcp/src/writeConformance.test.ts` `INVOCATIONS` need a row per new write.
- Surface doc `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`: the `tcms_write_issue` arms table, the issue and board command tables and the
  registry count (105) were updated; no separate `*-tool-contract.md` exists for this surface.

## Session log
- 2026-12-21 · delta (B4's server; `packages/` carried C1's contract) · 037 T1: Blocked, `--stack`, the no-release notice and the reads. Arrived
  **green on build** (the plan said red) and red on one test (`mcp reads` board list lacked `kind`). Left green: client 229 · cli 291 · mcp 345 incl.
  new tests, build, lint 0, `pack:release` verified. Not run against a server. `npm ci` was run.
- 2026-12-20 · delta (contract, both schema copies, both fixture factories, `shapesContract` `UNOFFERED`; adapters untouched) ·
  037 C1: two operations, five schemas, `role`/`blocked`/`kind`/`openReleases`/card fields, `stackId` on a move, `statusId` on
  create, `blocked` filters; `blocking` and `blockedFromStatus` removed. Gate green (3 files, 13 tests). **Left red for later
  tasks:** the backend (B1), `frontend/` and `packages/cli` + `mcp` call sites (FE1/FE2, T1) — not run, `frontend/` has no
  `node_modules` here. Both `contractBodies.ts` untouched. Nothing run against a server.
- 2026-12-20 · delta (the `4e414a76` backend work, C1's contract; `packages/` untouched since C1) · 036 T1: CLI and MCP on
  stacks. Arrived **red** (cli 16, mcp 8 `tsc` errors, as C1 recorded); left green (client 212 · cli 265 · mcp 318, build,
  lint 0, `pack:release` verified). Branch coverage over the changed ranges: cli reads 29/33, cli writes 35/38, mcp reads
  15/15, mcp writes 19/20, `core/stacks.ts` 34/34. Found by the tests: a catalogue field breaks `format.test.ts` until
  the CLI command takes it; `0/0` in a new `ISSUES` column tripped the "never 0/0" assertion (now `N in, M targeting`);
  the three `UNOFFERED` lines closed. Not run against a live server. `npm ci` was not re-run (existing `node_modules`).
- 2026-12-20 · delta (contract, both schema copies, both fixture factories; adapters untouched) · 036 C1:
  nine operations, eight schemas, three removed operations, `resultsWithoutStack`, roadmap lanes.
  Gate green (3 files, 13 tests). **Left red for later tasks:** `tsc` in `frontend/` (26),
  `packages/cli` (16), `packages/mcp` (8); the C# models (B1). `shapesContract.test.ts` needed
  `UNOFFERED` edits: a contract property added with no adapter always does. Both `contractBodies.ts`
  were not touched. Nothing run against a server.
- 2026-12-20 · delta (contract, adapters) · 035 T1: files and comments on the CLI and MCP; surface
  document §3.13. Gate green; all packages 741 (client 196 · cli 239 · mcp 306); live smoke 39/39.
- 2026-12-20 · delta (contract, both schema copies, both fixture factories) · 035 C1: ten operations,
  five schemas, `attachments` on `Issue` / `IssueComment`. Gate green. `cli`/`mcp` adapters not
  touched; no `.NET` command run (C# models are 035 B1's).
- 2026-12-20 · delta (roles spec, contract, schema copies, fixtures had moved) · 034 T1: client, CLI
  and MCP on the 11 keys. Arrived **red** (`processes.test.ts`, the `mcp` typecheck); left green
  (client 186 · cli 203 · mcp 272). Found by the tests: an `all` gate half held listed the held key
  as missing in the instructions (`missingFrom`). The assistant now holds `project:contribute`, so it
  can approve over REST; no tool offers it (plan 034 D37). Not run against a live instance.
- 2026-12-20 · delta (roles spec, both matrix copies, `roleMatrix.ts`) · 034 S1: §A3's `PROJECT` table
  is now `MEM · AS · AG · MGR · CA · IA`, 41 keys; the old matrix is §A8 (the parser reads every table
  between `### A3.` and `### A4.`, struck or not). `tsc -p client` typechecks the test files, so a
  column rename reaches `tierClaims.test.ts` and `mcp`'s tests. Left red for T1: `processes.test.ts`,
  the `mcp` typecheck.
- 2026-12-20 · delta (contract, both schema copies, both fixture factories) · 034 C1: project keys
  59 → 11 (`PermissionKey` 41 members), `Role.name` eight names, five new operations and six schemas.
  Gate green; `responseCredentials.test.ts` needs a `BY_DECISION` entry for any new response property
  named like a credential. `openapi-typescript@7` (`#volatile`, 7.13.0 here) drops a `required` that
  sits in another `allOf` branch than its property: write the schema flat when every field must be
  required. Operation prose still names the retired keys and `writeConformance.test.ts` reads it
  (034 D11, T1). The `cli`/`mcp` suites were not run.
- 2026-12-19 · delta (the Java tree deleted by 033 I1; `packages/*/src` adapters not re-read) · 033 S1:
  the citation and tier-claim checks read the .NET tree. Arrived **red** (4 tests in the two checks);
  left green (101 tests with `src/core`). Full `packages` suite not run.
- 2026-12-16 · full (new lane) · 025 T1: `scripts/dotnet-port/` built — `_java.py`, `_contract.py`,
  `_tsv.py`, `inventory.py`, `check.py`, README, 28 tests (branch coverage 87–100% per file). Ran
  beside B1 in the same worktree; committed by the queue.
- 2026-10-04 · 023 A1: project colour in `openapi.yaml` (`ProjectColor`, `setProjectColor`), both schema copies regenerated, both `Project` fixtures carry `color`; `UNOFFERED` covers only catalogued schemas, no project entity, nothing added.
- 2026-09-07 · delta (baseline `6a8db463` had been amended to `22f118b9`; the only tree difference
  was this file, so effectively TRUST) · 022 T3b: the adapters. **45 tools** (`tcms_process`),
  **94 CLI commands** (`process`, `doc adopt`, `spec import`), the `prompts` capability with
  `tcms://process/*` beside the shapes, `markdown`/`anchors`/`dropLinked`/`adopt` on
  `tcms_write_doc_page`, `as: 'markdown'` on `tcms_open_doc_page`, `verifies` on `case propose`,
  and the plan's six document fields on both surfaces. Both `PENDING_ON_THE_SURFACE` maps deleted.
  Arrived **green** (595: cli 182 · client 170 · mcp 243); left green at **642** (cli 203 ·
  client 170 · mcp 269). Four things the plan did not predict, three found by an existing check:
  `ProposalLinkInput.relationship` is **required** in the generated type (`openapi-typescript`
  reads a default as always-present), so it is sent explicitly rather than omitted — `doc link`'s
  precedent; `contractExchange` then refused a value outside the enum, so the client **validates
  `relationship` locally** rather than forwarding a typo; the same check found
  `DocPageInput.title` missing from every whole-body page edit either adapter has ever made, which
  is a defect older than this slice and is repaired by a fourth projection in `core/rewrite.ts`
  (`docPageInputFrom` — the one `packages/client` core change this task made, and it is the shared
  rule rather than an adapter's); and `writes.test.ts`'s existing lockVersion test needed a page
  read stubbed because that repair added one. Nothing here has been run against a live instance.
- 2026-09-07 · delta (contract doc, `openapi.yaml`, generated schema, both adapters' `writes.ts` /
  `reads.ts`, fixtures and `shapesContract.test.ts` had moved under 017–022 T2; `core/shapes.ts`
  had not) · 022 T3a: `core/markdown.ts`, `core/processes.ts`, `CASE_SHAPE.verifies`, the plan
  shape's six document-body fields, `DOC_PAGE_SHAPE.markdown`. Arrived **green** (563 packages
  tests: cli 182 · client 138 · mcp 243); left green at **595** (client 170). Four things the plan
  did not predict, three of them found by an existing check: the two catalogue↔surface pins cannot
  stay green while the catalogue leads the adapters, so both gained a
  `PENDING_ON_THE_SURFACE` map (T3b deletes them); `shapesContract`'s **nested** pin compared the
  surface name to the contract's and had to learn `FieldSpec.contract` the way `contractSiteOf`
  already had, or `verifies[].page` could not render to `pageId`; the CLI command is `case propose`
  and both the plan and design §4.3 called it `case file`; and `tcms_orient` / `tcms_report` reach
  **no** CLI command, so two process steps are MCP-only. `usageFor`'s "cannot be spelled in argv"
  line indented each name rather than the line, which was invisible until the plan had three such
  fields. Verified by hand as well as by suite: both worked examples in
  `docs/specs/assets/spec-formatter/` parse to exactly the labelled-block counts their README
  claims (52 and 32) and round-trip identically. **Nothing here is reachable from either adapter
  until T3b** — the catalogue describes fields no tool yet accepts, which is what the two maps say.
- 2026-09-04 · delta (contract doc, `openapi.yaml`, generated schema, `shapes.ts`, both registries
  and `sections.tsx` had all moved under 014 and 015; the cache's baseline predated both) · 016 T1:
  the time verbs. **Six** CLI commands (`time list|queue|rollup|log|submit|approve` — the plan said
  five and had no way to obtain another person's period id, so `time queue` was added) and **four**
  MCP tools (`tcms_read_timesheet`, `tcms_read_time_rollup`, `tcms_write_timesheet`,
  `tcms_approve_timesheet`). Arrived **green** (528 packages tests); left green at 528. Three things
  the plan did not predict, and all three were the existing checks rather than reading: the fixtures
  do not live in `contractBodies.ts`, `guideCopies.test.ts` forced `sections.tsx` again, and §3's
  table in the surface doc had been two rows short since 013 T4. **The endpoints 404 until 016 T3
  lands** — contract-first, no stub, nothing here has been run against a live instance.
- 2026-09-01 · delta (contract doc + `openapi.yaml` + generated schema; no hand-written
  `packages/*/src` file had moved) · 013 T4: the release verbs. **Ten** CLI commands
  (`release list|show|create|edit|publish|delete`, `roadmap`, `issue cases`, `issue release`,
  `issue cases set` — the plan's deliverable line said eight and its own Step 2 spelled ten),
  `tcms_read_release`, `tcms_write_release`, and `cases` + `release` arms on `tcms_write_issue`.
  Arrived **green** (500 packages tests); left green at 500. Three things the plan did not predict
  and all three were found by an existing check rather than by reading: `findCommand`'s two-word
  ceiling, `shapesContract.test.ts`'s `UNOFFERED` on `IssueInput.releaseId`, and that the release
  deletes had to be `kind: 'delete'`. Nothing here has been run against a live instance.
- 2026-08-31 · delta (contract doc + generated schema) · 012 T5: the board verbs. 8 CLI commands
  (`board list|show|move`, `backlog`, `rank`, `label list|add|set`), `tcms_read_board`,
  `tcms_write_backlog`, and `move-card` + `label` arms on `tcms_write_issue` — the three-way split
  §2's rule forces (D-j). Arrived **green**; left green, 448 packages tests. **A second agent was
  running 012 T6 in the same checkout throughout**, with its work staged in the index; both commits
  used `git commit --only -- <paths>` and nothing was lost, but that is the arrangement CLAUDE.md
  forbids and it cost one red `citedFiles` run on the other lane's uncommitted comment.
- 2026-08-31 · full · Created. 011 T5: `tcms_write_work_item` → `tcms_write_issue` (2 arms → 4),
  new `tcms_read_issue`, `WORK_ITEM_SHAPE` → `ISSUE_SHAPE`, `GET /work-items` → `GET /board`, five
  new CLI `issue` commands. Arrived **red** — 011 T1 had removed `WorkItem` from the contract and
  left `packages/` uncompiled against it.

## 038 T1 — pull requests on the reads (2026-12-21)
- Words live once in `client/src/core/pullRequests.ts` (`mergeWaitingSentence`, `mergeWaitingCell`, `pullRequestKind`); both adapters import them.
- CLI `issue show`: `Branch:`, `Merge waiting:` rows + a pull-request table; `asData` in `cli/src/reads.ts` strips control characters from other
  people's text. `board show`: `MERGE` column. MCP: `pullRequestRow` (one key per field + `kind`), `mergeWaitingMeans` on an issue and on a board card.
- Counts unchanged: 51 tools, 105 commands. Fixture: `issuePullRequest` in `client/src/test/fixtures.ts`.
- A new credential-shaped response string needs a `BY_DECISION` entry in `client/src/test/responseCredentials.test.ts`
  (`GithubConnectionSecret.secret` was one; C1 missed it and the client suite was red until T1).
- Surface doc paragraph: "Pull requests on an issue (plan 038 T1)" after the 037 paragraph in `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` §3.

## Contract edits (039 C1)
- `openapi.yaml` flow-style `{ description: … }` and plain `description:` scalars break the YAML parse at a
  `: ` inside them (`gen:api` fails with "bad indentation of a mapping entry" at line:col) — quote them.
- Paged list = `allOf [PageMeta, {required: [items], properties: {items}}]` (`AiJobPage`, `DocPage` style).
- A credential-shaped string (`token`, `secret`, `apikey`, `credential` substrings) in a response schema needs a
  `BY_DECISION` entry in `packages/client/src/test/responseCredentials.test.ts`, with its reason.
- Fixtures: `packages/client/src/test/fixtures.ts` (`assistStatus`…) and `frontend/src/test/fixtures.ts`
  (`anAssistStatus`…); shared `contractBodies.ts` region did not need an edit for new schemas/paths.
- The C# models (`ContractModels.g.cs`) and `Tcms.ContractTests` lag until the backend task regenerates them.

## packages/gateway (039 T1, 2026-12-21)
- Standalone npm project, excluded from the workspace by `"!gateway"` in `packages/package.json`. `@akotrulev/*` at
  exact `0.1.0`, `.npmrc` reads `${NODE_AUTH_TOKEN}`; locally `NODE_AUTH_TOKEN="$(gh auth token)" npm ci`.
- Lockfile written by `npx npm@11` (npm 10.9.9 crashes on a fresh vitest 4 tree); `npm ci` under 10 works.
- `npm run live-check` = `scripts/live-check.mjs` -> `dist/index.js` (build first); `-- --dry-run` uses a loopback stub
  (`src/stub.ts`). Exit 0 pass / 1 failed / 2 config. Env `LIVE_PROVIDER`, `LIVE_MODEL`, `LIVE_KEY`.
- Built on byo `buildOwnPlug` + `runKeyTest` and `createAgent`; no `ai` SDK needed. Gate: build, `vitest run`, 89 % branches.

## Assistant gateway (039 T2)
- `packages/gateway` is its own npm project (not in the `packages` workspace): Anvil `@akotrulev/*` 0.1.0, `pg` 8.23.1.
  `npm ci` works on npm 10; write its lockfile with `npx -y npm@11 install --save-exact` (npm 10 crashes on add).
- Entry `src/main.ts`; `src/gateway.ts` `createTcmsGateway`; env `TCMS_GATEWAY_*` in `src/config.ts` (plan 039 §2 plus
  `TCMS_GATEWAY_HOST`). Errors are `application/problem+json` with `code`.
- A new or removed MCP tool: `npm run gen:tool-scopes -w @tcms/mcp` (writes `src/tools.generated.json`), else
  `packages/mcp/src/toolScopes.test.ts` fails.
- Smoke/test: `cd packages && npm ci && npm run build`, then `cd gateway && npm run build && npx vitest run --coverage`
  (`src/test/rig.ts` spawns `mcp/dist`). Postgres cases need `TCMS_GATEWAY_TEST_ADMIN_URL` (throwaway only: it drops
  schema `gateway` and role `tcms_gateway`). Fixture: `test/fixtures/chat-frames.json`.
- Anvil reopens the MCP session when `forward`'s headers change, so the exchanged credential is cached.
- **Jobs (039 T3)**: `src/jobs/` (`run.ts` one run path, `runner.ts` poll + report, `route.ts` run route, `timers.ts`);
  tests `src/jobs.test.ts`. `createTcmsGateway` returns `{fetch, jobs}`. Waits go through `Timers`: the rig's
  `fakeClock` is both clock and timers. `src/test/stubTcms.ts` has the job endpoints (`jobs.queue`, `claimStatus`,
  `reportStatus`); `src/stub.ts` takes `calls`, `usage`, `hold`, `echoKey`.
- Errors: `application/problem+json` from `src/problem.ts`. Spans: `gateway.job.run` via `@opentelemetry/api` **1.9.1**
  (the trace SDK declares `<1.10.0`), `@opentelemetry/sdk-trace` 2.11.0; Anvil's telemetry refuses span names not its own.
- The MCP server's refused delete reads as `upstream_error` "Refused: … Nothing was deleted" inside the tool result.
