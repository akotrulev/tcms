/**
 * `@tcms/client` — the typed TCMS API client and the command core.
 *
 * Phase 4 of `docs/plans/2026-08-08-mcp-server-wip-plan.md`. Two adapters sit on top of this
 * package and neither of them contains a request: `@tcms/cli` (phases 5 and 7) and the MCP server
 * (phase 8). Everything whose divergence between those two would be a defect — an edit that
 * forgot `If-Match`, a refusal that named a role it should not have, a create without an
 * idempotency key — lives here, once. See
 * `docs/specs/2026-08-08-mcp-tool-and-command-surface.md` §1 and §4.
 */
export { createTcmsClient } from './client.js';
export type { TcmsClient, TcmsClientOptions } from './client.js';

export { TIMEOUTS } from './budgets.js';
export type { TimeoutClass } from './budgets.js';

export { API_PREFIX, resolveBaseUrl } from './http.js';
export type { TcmsRequestOptions, TokenSource, TransportOptions } from './http.js';

export {
  TcmsApiError,
  TcmsClientError,
  TcmsTimeoutError,
  isAbort,
  isTransient,
  retryAfterMs,
} from './errors.js';

export type { components, operations, paths } from './schema.js';

/* ---- the command core: the rules that must not diverge between the CLI and MCP ---- */

export {
  KEY_PREFIXES,
  classify,
  isUuid,
  parseDisplayKey,
} from './core/identifiers.js';
export type { DisplayKey, Identifier, KeyedEntity } from './core/identifiers.js';

export { MAX_IDEMPOTENCY_KEY, newIntentKey, requireIntentKey } from './core/idempotency.js';

export { ifMatchFor, isVersionConflict, versionOf } from './core/concurrency.js';
export type { Concurrency, NoVersionReason } from './core/concurrency.js';

export { createIntent, editIntent, requireExplicitVersion } from './core/mutation.js';
export type { CreateIntent, CreateOptions, EditVersion, WriteKind } from './core/mutation.js';

export { caseInputFrom, docPageInputFrom, planInputFrom, suiteInputFrom } from './core/rewrite.js';

export { HOME_PERIODS } from './core/home.js';
export type { HomePeriod } from './core/home.js';

export {
  RELEASE_WORDS,
  clearsStack,
  releaseOfStack,
  releasePlanFor,
  releaseWordOf,
  stackNamed,
  stackToSet,
} from './core/stacks.js';
export type { ReleasePlan, ReleaseWord } from './core/stacks.js';

export {
  MAX_BLOCK_REASON,
  blockReasonOf,
  blockedSentence,
  isReleaseColumn,
  movedDoneWithoutRelease,
  noReleaseSentence,
  stackForMove,
} from './core/boardMove.js';

export { mergeWaitingCell, mergeWaitingSentence, pullRequestKind } from './core/pullRequests.js';

export { REQUIRED_CASE_FIELDS, requireProposableCase } from './core/proposal.js';

export {
  MarkdownError,
  anchorsFor,
  blocksFromMarkdown,
  markdownFromBlocks,
} from './core/markdown.js';
export type { MarkdownOptions, MarkdownPage } from './core/markdown.js';

export {
  PROCESSES,
  processCatalogue,
  processGuideFor,
  processNamed,
} from './core/processes.js';
export type { ProcessArgument, ProcessSpec, ProcessStep } from './core/processes.js';

export {
  CASE_SHAPE,
  ISSUE_SHAPE,
  READ_ENUMS,
  SHAPES,
  bindsRequired,
  fieldsFor,
  flagOf,
  guideFor,
  isRequired,
  jsonSchemaFor,
  mechanicsFor,
  optionSpecFor,
  shapeOf,
  spellableInArgv,
  templateFor,
  usageFor,
  violationsOfShape,
} from './core/shapes.js';
export type {
  ActionKind,
  ActionSpec,
  CliBinding,
  EntityShape,
  FieldScope,
  FieldSpec,
  Requirement,
} from './core/shapes.js';

export { isProcessEntryPoint } from './core/entrypoint.js';

export {
  COMMENT_DELETE_RULE,
  COMMENT_EDIT_RULE,
  FILE_REMOVE_RULE,
  MAX_DRAFTS_PER_CLAIM,
  attachFiles,
  bodyWithFiles,
  claimDrafts,
  contentTypeOf,
  deleteComment,
  downloadFile,
  editComment,
  fileOf,
  referenceTo,
  removeFile,
  requireFileId,
  transferFailure,
} from './core/files.js';

export { MANAGER_ONLY_PERMISSIONS, describeReach, describeRefusal } from './core/refusal.js';
export type { RefusalCopy, RefusedOperation } from './core/refusal.js';

export { describeFailure } from './core/outcome.js';
export type { Failure, FailureCode, FailedOperation } from './core/outcome.js';

export {
  DEFAULT_PAGE_SIZE,
  MAX_PAGE_SIZE,
  clampPageSize,
  eachItem,
  hasMore,
} from './core/paging.js';
export type { Page, PageMeta } from './core/paging.js';

export {
  currentVerdict,
  groupContents,
  testKeys,
  releaseAreaAt,
  releaseAreaBody,
  releaseOwnerToSet,
} from './core/releaseContents.js';
export type { ContentsAudience, ContentsGroup } from './core/releaseContents.js';

export { sortingValueToSet } from './core/sorting.js';
export { packAreaId } from './core/releasePack.js';
export {
  MAX_RUN_FILES,
  RUN_OUTCOMES,
  RUN_REPORT_RULE,
  RUN_SURFACES,
  requireRunbookId,
  runFinishInput,
  runOutcome,
  runbookTestInput,
  uploadRunFiles,
} from './core/runbook.js';
export {
  FINDING_REPORT_MEMBERS,
  FINDING_REPORT_RULE,
  FINDING_STATUSES,
  MAX_FINDING_FILES,
  findingNumbered,
  findingReportInput,
  requireFindingId,
  uploadFindingFiles,
} from './core/finding.js';
export type { SortingList } from './core/sorting.js';

export { resolveId } from './core/resolve.js';
export type { ResolveOptions } from './core/resolve.js';

export { resolveProject } from './core/project.js';
export type { ResolveProjectOptions, ResolvedProject } from './core/project.js';
