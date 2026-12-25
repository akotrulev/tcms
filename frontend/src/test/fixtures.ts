/**
 * Complete response bodies, one factory per shape, for the tests that mock `api.*`.
 *
 * ## Why these are shared and complete rather than written per file
 *
 * §196 removed every `as TestCase` from the tree and named the population it could not reach: a
 * body handed to a spy through `as never`, which constrains nothing. `contractDoubles.ts` compares
 * those bodies against `openapi.yaml` at the moment they are served, and it found 629 disagreements
 * across 33 files — most of them a fixture standing in for a response with a third of its fields.
 *
 * A per-file repair would have written those fields out 33 times, which is 33 places for the next
 * required field to be missing from. So each shape lives here once, complete, **typed to the
 * contract and never cast** (§79's rule, as §196 restated it): the day the contract gains a required
 * field, this file is a build error and nothing else is.
 *
 * ## The values are inert on purpose
 *
 * A factory's defaults are the least interesting body the contract admits — empty arrays, nulls
 * where a field is nullable, `DRAFT` where a lifecycle must be named, zero counts. A test says what
 * it is about by overriding, and a reader can therefore tell the two apart: anything a test names is
 * load-bearing for that test, and anything it does not is scenery the contract requires.
 *
 * This is the opposite of a "realistic" fixture, deliberately. A plausible default is a claim about
 * the domain that no test asserts and every test inherits, and when one of them starts depending on
 * it, the dependency is invisible.
 */
import type {
  AgentTaskContext,
  Artifact,
  Assistant,
  Attachment,
  CompanyStorage,
  SystemStorage,
  UploadLink,
  BillingSummary,
  Budget,
  BudgetBurn,
  BurnUpReport,
  Client,
  ClientBillingRow,
  ClientBillingSummary,
  ClientContact,
  ClientDetail,
  ClientProject,
  ClientRef,
  CumulativeFlowReport,
  CycleTimeReport,
  ExcludedHours,
  Expense,
  Invoice,
  InvoiceDetail,
  InvoiceEntry,
  InvoiceLine,
  Money,
  RateCard,
  RateCardEntry,
  RateCardSlot,
  AuditEvent,
  AuthResult,
  Configuration,
  CurrentUser,
  DocPageSearchHit,
  DocPageSummary,
  ExecutionAssignmentChange,
  ExecutionBulkResult,
  ExternalLink,
  FeatureImportPlan,
  IdentityProvider,
  InvitationPreview,
  IssueLink,
  IssuePullRequest,
  AiJob,
  AiJobClaimed,
  AiJobPage,
  AiJobResult,
  AiJobRun,
  AssistantCredential,
  AssistModel,
  AssistStatus,
  CurrentAssistant,
  ServerAgent,
  ServerAgentInput,
  GithubConnection,
  GithubConnectionSecret,
  NotificationChannel,
  NotificationDelivery,
  NotificationSubscription,
  PlanStatistics,
  Project,
  ProjectRepository,
  ProjectSettings,
  ReviewImpact,
  SocialIdentity,
  SocialIdentityList,
  SocialProviderList,
  SocialRedirect,
  OrgChart,
  OrgChartAssignment,
  OrgChartPerson,
  OrgChartProject,
  ResultCounts,
  SsoProviderChoice,
  Role,
  RoleAssignment,
  RoleAssignmentChange,
  ProjectInvitationInput,
  ProjectInvitation,
  CiCredentialInput,
  CiCredential,
  IssuedCiCredential,
  Suite,
  Team,
  TrackerBinding,
  TrackerConnectedMember,
  TrackerIdentity,
  TrackerIssue,
  User,
  UserInvitation,
  UserRef,
  HomeActor,
  NeedsYouItem,
  NeedsYou,
  TodayItem,
  Today,
  ProofCase,
  ProofIssue,
  ProofTotals,
  ReleaseProof,
  ReleaseChange,
  ReleaseChanges,
  HomeIssue,
  HomeRelease,
  HomeRun,
  DoneItem,
  AiWorkDone,
  Digest,
  DigestInput,
  DigestRequestInput,
  HomeActivity,
  ChangeCounts,
  ShareWeek,
  Baseline,
  ProjectAiShare,
  AiShare,
  ImportRow,
  TestCase,
  TestStep,
  StepResult,
  CaseSearchHit,
  TestCaseSummary,
  TestExecution,
  RunSchedule,
  TestPlan,
  TestPlanSummary,
  TestRun,
  BoardCard,
  BoardClaim,
  BoardCoverage,
  Issue,
  IssueComment,
  IssueDocLink,
  IssueSearchHit,
  IssueStatusRef,
  CarriedIssue,
  FailedIn,
  ReleaseStepInput,
  ReleaseStepResult,
  ReleaseTesting,
  SmokeTest,
  SmokeTestInput,
  TestVerdict,
  TestVerdictInput,
  TestVerdictSummary,
  IssueSummary,
  IssueTypeRef,
  ProjectWorkflow,
  BacklogRow,
  BoardConfig,
  BoardContents,
  BoardIssueCard,
  BoardLane,
  BoardSummary,
  CardElsewhere,
  CardMoveResult,
  LinkedCasesSummary,
  IssueCompletion,
  IssueLabel,
  RankResult,
  CaseVerification,
  IssueRef,
  IssueTestCase,
  ReadinessSummary,
  ReportSufficiency,
  Release,
  ReleaseBlocker,
  ReleaseReadiness,
  ReleaseStories,
  ReleaseSummary,
  ReleaseTests,
  Stack,
  StackInput,
  StackOrder,
  StackRef,
  StackUpdate,
  Roadmap,
  RoadmapEpic,
  RoadmapLane,
  RoadmapRelease,
  DroppedField,
  ImportBlocker,
  ImportPreview,
  ImportRun,
  ImportRunSummary,
  PreviewStatusRow,
  PreviewTypeRow,
  SourceProject,
  Absence,
  Allocation,
  EpicTimeRollup,
  PersonCapacity,
  PersonProfile,
  ProjectStaffingView,
  SelfCapacity,
  Skill,
  StaffingCapacityView,
  TimeEntry,
  TimeRollup,
  TimesheetPeriod,
  TimesheetQueueEntry,
  CutInput,
  CutRef,
  CardNeed,
  IssueNeed,
  NeedLink,
  NeedPair,
  CutPreview,
  CutResult,
  ReleaseArea,
  ReleaseAreaInput,
  ReleasePack,
  PackIssue,
  PackEntry,
  PackQuestion,
  PackEntryInput,
  PackMaterial,
  PackIssueMaterial,
  PackPrompt,
  PackNoteInput,
  PackWriteInput,
  PackWriteResult,
  Refinement,
  RefinementRound,
  RefinementItem,
  RefinementNeed,
  RefinementInput,
  RefinementIssueInput,
  RefinementOutcome,
  RefinementOutcomeItem,
  RefinementAcceptInput,
  RefinementAcceptItem,
  RefinementNeedInput,
  RefinementAcceptResult,
  RefinementCreated,
  RefinementRejectInput,
  RefinementMaterial,
  RefinementMaterialComment,
  RefinementMaterialParent,
  RefinementMaterialChild,
  RefinementAllowedType,
  RefinementMaterialPage,
  RefinementRequestInput,
  RefinementRequest,
  ReleaseContents,
  ReleaseIssue,
  ReleasePartInput,
  AiProposal,
  AiProposalSummary,
  CaseSuggestion,
  CaseSuggestionsOutcome,
  CaseSuggestionMaterial,
  CaseSuggestionRequest,
  ReleaseIssueCases,
  ReleaseCase,
  CaseCounts,
  RunbookSummary,
  Runbook,
  RunbookNotes,
  RunbookTest,
  CarriedCheck,
  CarriedCheckInput,
  RunbookNotesInput,
  RunbookTestInput,
  RunbookRevision,
  RunStart,
  RunSummary,
  RunbookRun,
  RunResultInput,
  RunResult,
  RunFinish,
  RunFinishIssue,
  RunFinishAssumption,
  RunDeviation,
  RunIssue,
  RunMark,
  RunRef,
  RunAssumption,
  RunAssumptionInput,
  PackCheck,
  PackCheckTest,
  RunbookExcerpt,
  RunbookExcerptTest,
  RunEvidence,
  FindingMark,
  FindingSummary,
  Finding,
  FindingReport,
  FindingInput,
  FindingUpdate,
  FindingNote,
  FindingNoteInput,
  FindingAssign,
  FindingLog,
  FindingClosure,
  SimilarIssue,
  SimilarToFinding,
  FindingSummaryPage,
} from '../api/types'

/** A fixed instant, so a body carrying a timestamp does not carry a different one each run. */
export const AT = '2026-01-01T00:00:00Z'

export function aProject(overrides: Partial<Project> = {}): Project {
  return {
    id: 'p1',
    key: 'PRJ',
    name: 'Project',
    archived: false,
    caseCount: 0,
    myRole: 'Member',
    color: 'project-1',
    ...overrides,
  }
}

/**
 * Review gating **off** by default, which is the state most screens are tested in.
 *
 * It is also the state most of them were accidentally in: nine test files answered
 * `/projects/{id}/settings` with the *project* body, so every flag read as `undefined` — falsy, and
 * indistinguishable from a decision until a test wanted the other branch.
 */
export function projectSettings(overrides: Partial<ProjectSettings> = {}): ProjectSettings {
  return {
    projectId: 'p1',
    reviewEnabledCase: false,
    reviewEnabledSuite: false,
    reviewEnabledPlan: false,
    // B1's fourth review subject (005 S9b). `false` like its three siblings — off is the state
    // most screens are tested in, and it is what a freshly provisioned project carries.
    reviewEnabledDoc: false,
    requiredPeerReviews: 1,
    authorMayApproveOwnWork: false,
    editAfterApproval: 'RETAIN',
    requireApprovedCaseForRun: false,
    // D33's issue close gate. `false` like its siblings, and the same reason twice over: it is what
    // a freshly provisioned project carries (A6 — a one-person company must not dead-end), and it
    // is the state the transition menu is tested in unless a test asks for the other.
    reviewEnabledIssue: false,
    // 016 D-g's switch, and the one default here that is `true`: it is what a freshly provisioned
    // project carries, and every screen that hides a time surface hides it on this being false.
    // A `false` default would test four screens in the state almost no project is in.
    trackTime: true,
    // Plan 041. 9 is what a project with no settings row reads; `null` is "Never split".
    releaseAreaLimit: 9,
    ...overrides,
  }
}

/**
 * One connected assistant (015 D26) — live, never used, scoped to every project the owner can see.
 *
 * `revokedAt: null` is the state the profile's list is mostly read in; pass a timestamp for the
 * revoked row, which stays in the list rather than disappearing from it.
 */
export function anAssistant(overrides: Partial<Assistant> = {}): Assistant {
  return {
    id: 'as1',
    name: 'claude-code',
    projectId: null,
    projectKey: null,
    lastUsedAt: null,
    revokedAt: null,
    createdAt: AT,
    ...overrides,
  }
}

/** One repository a project spans. `primary` is the server's, computed from `position`. */
export function aProjectRepository(
  overrides: Partial<ProjectRepository> = {},
): ProjectRepository {
  return {
    id: 'repo1',
    name: 'acme-storefront',
    url: 'git@github.com:northwind/acme-storefront.git',
    defaultBranch: 'main',
    subdirectory: '/',
    buildCommand: 'npm ci && npm run build && npm test',
    position: 0,
    primary: true,
    // A hint only (plan 036): null until a Manager picks the stack the code ships in.
    stackId: null,
    ...overrides,
  }
}

/**
 * The composite an assistant is handed (015 D4).
 *
 * `story`, `epic` and the two arrays are all **absent or empty** by default, which is the shape a
 * task with no story parent in a project with no repositories actually has — the state the panel's
 * every-row-optional layout exists for.
 */
export function anAgentTaskContext(
  overrides: Partial<AgentTaskContext> = {},
): AgentTaskContext {
  return {
    issue: anIssue({ agentEligible: true }),
    specExcerpts: [],
    repositories: [],
    needs: [],
    failedVerdict: null,
    ...overrides,
  }
}

export function aCaseSummary(overrides: Partial<TestCaseSummary> = {}): TestCaseSummary {
  return {
    id: 'c1',
    key: 'TC-1',
    keySeq: 1,
    title: 'A case',
    suiteId: null,
    suiteName: null,
    priority: 'MEDIUM',
    lifecycleStatus: 'DRAFT',
    automationStatus: 'MANUAL',
    stepFormat: 'STRUCTURED',
    owner: null,
    createdBy: null,
    features: [],
    tags: [],
    healthSignals: [],
    lastResult: null,
    updatedAt: AT,
    ...overrides,
  }
}

/** One cross-project search hit (§249) — a waypoint, so deliberately fewer fields than a summary. */
export function aCaseSearchHit(overrides: Partial<CaseSearchHit> = {}): CaseSearchHit {
  return {
    id: 'c1',
    key: 'TC-1',
    keySeq: 1,
    title: 'A case',
    projectId: 'p1',
    projectKey: 'PRJ',
    projectName: 'A project',
    lifecycleStatus: 'DRAFT',
    automationStatus: 'MANUAL',
    priority: 'MEDIUM',
    updatedAt: AT,
    ...overrides,
  }
}

export function aCase(overrides: Partial<TestCase> = {}): TestCase {
  return {
    ...aCaseSummary(),
    objective: null,
    description: null,
    expectedOutcome: null,
    preconditions: [],
    postconditions: [],
    declinedPreconditions: [],
    declinedPostconditions: [],
    steps: [],
    gherkinSource: null,
    // Null for every case nobody imported, which today is all of them (§255) — the columns exist
    // from `V69` and the writer arrives with the import endpoint.
    importedFrom: null,
    severity: null,
    estimatedDurationSec: null,
    automationKey: null,
    automationTags: [],
    notAutomatableReason: null,
    classificationValueIds: [],
    relatedDocuments: [],
    attachments: [],
    flake: null,
    currentVersionNo: 1,
    lockVersion: 0,
    ...overrides,
  }
}

/**
 * One authored step (§255) — the least interesting one the contract admits.
 *
 * `keyword`, `docString` and `dataTable` are all null by default, which is a **structured** step
 * with test data and an expected result and no block argument: the shape most of the suite's cases
 * are about. A test that is about the Gherkin lens says so by naming a keyword.
 */
export function aStep(overrides: Partial<TestStep> = {}): TestStep {
  return {
    id: 's1',
    position: 0,
    keyword: null,
    action: 'A step',
    testData: null,
    expectedResult: null,
    docString: null,
    dataTable: null,
    ...overrides,
  }
}

/**
 * One step of a pinned case version, with whatever verdict has been recorded against it.
 *
 * The step half is history and the result half is current — `StepResult`'s own description — which
 * is why they are one shape rather than two lists a client joins by `stepId`.
 */
export function aStepResult(overrides: Partial<StepResult> = {}): StepResult {
  return {
    stepId: 's1',
    position: 0,
    keyword: null,
    action: 'A step',
    testData: null,
    expectedResult: null,
    docString: null,
    dataTable: null,
    statusId: null,
    comment: null,
    evidence: [],
    ...overrides,
  }
}

export function aSuite(overrides: Partial<Suite> = {}): Suite {
  return {
    id: 's1',
    key: 'TS-1',
    name: 'A suite',
    // The three arms a suite resolves through (B1 / 005 S1), each zero and summing to `caseCount`:
    // a suite is filed ∪ added ∪ tagged, and a fixture that filled one of them would make every
    // test that never mentions membership assert against a suite that has some.
    filedCount: 0,
    addedCount: 0,
    taggedCount: 0,
    caseCount: 0,
    tagRules: [],
    caseIds: [],
    lifecycleStatus: 'DRAFT',
    preconditions: [],
    postconditions: [],
    lockVersion: 0,
    ...overrides,
  }
}

export function aPlanSummary(overrides: Partial<TestPlanSummary> = {}): TestPlanSummary {
  return {
    id: 'pl1',
    key: 'TP-1',
    keySeq: 1,
    name: 'A plan',
    status: 'DRAFT',
    milestoneName: null,
    milestoneDate: null,
    caseCount: 0,
    passRate: null,
    coverage: null,
    // Zero of zero, not "none met": a plan with no exit criteria is the ordinary state and both
    // numbers are counts rather than a nullable ratio (B1 / 005 S5).
    exitCriteriaMet: 0,
    exitCriteriaTotal: 0,
    ...overrides,
  }
}

export function aPlan(overrides: Partial<TestPlan> = {}): TestPlan {
  return {
    ...aPlanSummary(),
    description: null,
    scopeText: null,
    outOfScopeText: null,
    entryCriteria: [],
    exitCriteria: [],
    sections: [],
    suiteIds: [],
    caseIds: [],
    configurations: [],
    tags: [],
    currentVersionNo: 1,
    lockVersion: 0,
    // Not archived — the working-list state, which is what every plan fixture wants by default
    // (V65, audit D2). Pass `archived: true` to build the other one.
    archived: false,
    ...overrides,
  }
}

export function noCounts(overrides: Partial<ResultCounts> = {}): ResultCounts {
  return { passed: 0, failed: 0, blocked: 0, skipped: 0, notRun: 0, total: 0, ...overrides }
}

/**
 * The six counts and no others.
 *
 * `RETEST`, `UNTESTED` and `WIP` are real status kinds and **none of them is a count**: the server
 * folds all three into `notRun` (`ExecutionViews`), and `ResultCounts` declares six fields whose
 * comment says the parts sum to the total. Four test files served a seventh, `retest`, and one
 * served `executed` and `untested` as well — a vocabulary the API has never had.
 */
export function aConfiguration(overrides: Partial<Configuration> = {}): Configuration {
  return { id: 'cfg1', name: 'Default', isDefault: true, attributes: {}, ...overrides }
}

export function aRun(overrides: Partial<TestRun> = {}): TestRun {
  return {
    id: 'r1',
    // Null is a real answer here and the honest default: a scheduled run and an ingested one have
    // no actor at all, which is what `TestRun.createdBy` being nullable records (B1 / 005 S1).
    createdBy: null,
    key: 'TR-1',
    name: 'A run',
    planId: null,
    planKey: null,
    configuration: aConfiguration(),
    status: 'NOT_STARTED',
    releaseVersion: null,
    buildNumber: null,
    commitSha: null,
    branch: null,
    source: 'MANUAL',
    startedAt: null,
    completedAt: null,
    counts: noCounts(),
    // B7 — null is "no request recorded", which is what a run created before `V61` or by an
    // ingested report carries. A test about the provenance line passes its own.
    scopeRequest: null,
    ...overrides,
  }
}

/**
 * One execution as `GET …/executions/{id}` and both writes on it serve it.
 *
 * The least interesting execution the contract admits: materialised, no verdict, nobody assigned,
 * no steps, no evidence — which is exactly the state `RunCreateService` writes and therefore the
 * one every test about *changing* an execution should be overriding away from.
 */
export function anExecution(overrides: Partial<TestExecution> = {}): TestExecution {
  return {
    id: 'ex1',
    caseId: 'c1',
    caseKey: 'TC-1',
    caseTitle: 'A case',
    caseVersionNo: 1,
    status: null,
    assignee: null,
    executedBy: null,
    executedAt: null,
    durationMs: null,
    defects: [],
    quarantined: false,
    comment: null,
    releaseVersion: null,
    stepFormat: 'STRUCTURED',
    preconditions: [],
    postconditions: [],
    steps: [],
    evidence: [],
    lockVersion: 0,
    ...overrides,
  }
}

export function planStatistics(overrides: Partial<PlanStatistics> = {}): PlanStatistics {
  return {
    planId: 'pl1',
    planKey: 'TP-1',
    planName: 'A plan',
    planVersionNo: 1,
    aggregationPolicy: 'LATEST',
    counts: noCounts(),
    coveragePercent: 0,
    stale: false,
    computedAt: AT,
    byConfiguration: [],
    bySuite: [],
    blockers: [],
    notRun: [],
    exitCriteria: [],
    trend: [],
    ...overrides,
  }
}

/**
 * A status ref — id, name, kind, position and `role`, which is what a *transition target*
 * carries.
 *
 * `role` is null by default: a status a manager added has none, and exactly four statuses per
 * project hold one (plan 037) — a test about the release effect passes `role: 'DONE'`.
 *
 * The name is the project's own, so the default is a plausible one rather than a code: there is
 * no enum behind it any more (011 D-c) and a fixture spelling `TODO` would be a project nobody
 * has.
 */
export function aStatusRef(overrides: Partial<IssueStatusRef> = {}): IssueStatusRef {
  return { id: 's1', name: 'Backlog', kind: 'NOT_STARTED', position: 0, role: null, ...overrides }
}

export function anIssueType(overrides: Partial<IssueTypeRef> = {}): IssueTypeRef {
  return { id: 'ty1', name: 'Story', level: 'STORY', countsTowardCompletion: true, ...overrides }
}

/**
 * A card on any of the three boards — ~~`aWorkItem`~~, renamed with the shape (011 D-a/D-c).
 *
 * `allowedTransitions` is empty by default, which is the inert value and also the honest one: a
 * card that can go nowhere is what a derived card and an epic both are, and a test that wants a
 * movable card says so.
 */
export function aBoardCard(overrides: Partial<BoardCard> = {}): BoardCard {
  return {
    id: 'PRJ-1',
    derived: false,
    kind: 'ISSUE',
    title: 'An item',
    status: { name: 'Backlog', kind: 'NOT_STARTED' },
    priority: 'MEDIUM',
    overdue: false,
    projectId: 'p1',
    projectKey: 'PRJ',
    allowedTransitions: [],
    ...overrides,
  }
}

/**
 * A card on a **project** board — the 012 M2 shape, which is not {@link aBoardCard}'s.
 *
 * `allowedTransitions` is empty by default for `aBoardCard`'s reason. ~~And here it carries a
 * second one: an Epic reaches this shape with an empty set whatever the target (D-r).~~ →
 * superseded (021 R10): an epic's status is stored and it moves like a story, so an empty set is
 * now only the inert default and no longer a claim about epics.
 */
export function aBoardIssueCard(overrides: Partial<BoardIssueCard> = {}): BoardIssueCard {
  return {
    key: 'PRJ-1',
    title: 'An item',
    typeName: 'Story',
    typeLevel: 'STORY',
    iconCode: 'story',
    countsTowardCompletion: true,
    columnId: 'col-1',
    status: aStatusRef(),
    rank: '1024',
    labels: [],
    allowedTransitions: [],
    agentEligible: false,
    subtaskTotal: 0,
    subtaskDone: 0,
    parentKey: null,
    // Plan 037: the five fields a card gained. All null is a card with no mark, no stack and no
    // release — the state of work nobody has tagged. `releaseState` and `releaseVersion` are null together.
    blocked: null,
    // Plan 038: null unless a merged pull request is waiting on something.
    mergeWaiting: null,
    stack: null,
    releaseState: null,
    releaseVersion: null,
    epicTitle: null,
    elsewhere: [],
    // Null, not a zeroed summary: the key is always present so a reader can tell "not served"
    // (021 T4 has not landed) from "none linked", and a zeroed summary would claim the second.
    linkedCases: null,
    allStoriesDone: false,
    hasAcceptanceCriteria: false,
    needs: [],
    neededBy: [],
    failedIn: null,
    refinementWaiting: 0,
    ...overrides,
  }
}

/**
 * A completion, **with its basis**, which is the whole reason it is on the wire (D8).
 *
 * `COUNT` rather than `ESTIMATE` by default: an estimate basis is the case where every counted issue
 * carries an estimate, so it is the narrower state and a fixture asserting against it should say so.
 */
export function aCompletion(overrides: Partial<IssueCompletion> = {}): IssueCompletion {
  return { percent: 0, basis: 'COUNT', done: 0, total: 0, excludedSpikes: 0, ...overrides }
}

export function aBoardLane(overrides: Partial<BoardLane> = {}): BoardLane {
  return { key: null, label: 'No epic', cards: [], completion: aCompletion(), ...overrides }
}

/**
 * A board's cards.
 *
 * `breaches` is empty by default — the normal case, and the one a test that is not about WIP limits
 * should be starting from.
 */
export function boardContents(overrides: Partial<BoardContents> = {}): BoardContents {
  return {
    boardId: 'b1',
    swimlaneBy: 'NONE',
    lanes: [aBoardLane()],
    breaches: [],
    // Empty unless a column claims the `DONE`-role status (plan 037), which the default one does not.
    openReleases: [],
    ...overrides,
  }
}

export function aBoardSummary(overrides: Partial<BoardSummary> = {}): BoardSummary {
  // `statusCount` is allowed to differ from `columnCount` in both directions: a column may claim
  // several statuses, and since 021 R7 a board may claim only a subset of the project's.
  return {
    id: 'b1', name: 'Team board', kind: 'BUILDING', columnCount: 4, swimlaneBy: 'NONE', statusCount: 4, ...overrides,
  }
}

/**
 * The status × board matrix (021 R7) — which boards show each status.
 *
 * One covered row and **nothing uncovered**, which is what a freshly seeded project answers:
 * `uncovered` is the warning this read exists to raise, so a default carrying one would make every
 * test that never mentions coverage inherit a broken project.
 */
export function aBoardCoverage(overrides: Partial<BoardCoverage> = {}): BoardCoverage {
  const status = aStatusRef()
  return {
    projectId: 'p1',
    rows: [{ status, claims: [aBoardClaim({ columnName: status.name })] }],
    uncovered: [],
    ...overrides,
  }
}

export function aBoardClaim(overrides: Partial<BoardClaim> = {}): BoardClaim {
  return { boardId: 'b1', boardName: 'Team board', columnId: 'col-1', columnName: 'Backlog', ...overrides }
}

/** The descendants a board does not show, and the board that does (021 §2.5). */
export function aCardElsewhere(overrides: Partial<CardElsewhere> = {}): CardElsewhere {
  return { boardId: 'b2', boardName: 'QA board', count: 1, ...overrides }
}

/**
 * A card's linked-case roll-up (021 D-k).
 *
 * The five counts **sum to `total`**, and this factory keeps them summing: a caller overriding
 * `failing` alone would produce a summary the server cannot serve, and a test built on one would
 * pass against arithmetic the screen will never see. Override the whole set together.
 *
 * The default is a **mixed** card rather than a clean one — four passing, one failing, one blocked
 * — because a factory whose default is all-green makes every test drive the one branch where the
 * distinctions this summary exists for do not matter.
 */
export function aLinkedCasesSummary(
  overrides: Partial<LinkedCasesSummary> = {},
): LinkedCasesSummary {
  return { total: 6, passing: 4, failing: 1, blocked: 1, notRun: 0, ...overrides }
}

/** A palette row for an issue — the project is named because the search crosses projects (D-j). */
export function anIssueSearchHit(overrides: Partial<IssueSearchHit> = {}): IssueSearchHit {
  return {
    key: 'PRJ-1',
    title: 'An issue',
    typeLevel: 'STORY',
    projectId: 'p1',
    projectName: 'A project',
    status: aStatusRef(),
    ...overrides,
  }
}

export function aBoardConfig(overrides: Partial<BoardConfig> = {}): BoardConfig {
  return {
    id: 'b1',
    projectId: 'p1',
    name: 'Team board',
    kind: 'BUILDING',
    swimlaneBy: 'NONE',
    columns: [
      {
        id: 'col-1',
        name: 'Backlog',
        position: 0,
        wipLimit: null,
        statuses: [aStatusRef()],
        defaultStatusId: 's1',
      },
    ],
    ...overrides,
  }
}

/**
 * A row in the ranked backlog. **No epic appears here** (D-r) — an epic's status is derived from its
 * stories, so it has nothing to be ranked against.
 */
export function aBacklogRow(overrides: Partial<BacklogRow> = {}): BacklogRow {
  return {
    key: 'PRJ-1',
    title: 'An item',
    typeName: 'Story',
    typeLevel: 'STORY',
    iconCode: 'story',
    position: 1,
    rank: '1024',
    status: aStatusRef(),
    labels: [],
    ...overrides,
  }
}

/** Where a rank write landed. `rebalanced` is false by default — a respace is the rare answer. */
export function aRankResult(overrides: Partial<RankResult> = {}): RankResult {
  return { key: 'PRJ-1', rank: '1536', rebalanced: false, ...overrides }
}

/** A move that landed with no breach — the ordinary case; a test about WIP passes one in. */
export function aCardMoveResult(overrides: Partial<CardMoveResult> = {}): CardMoveResult {
  return { card: aBoardIssueCard(), ...overrides }
}

export function anIssueLabel(overrides: Partial<IssueLabel> = {}): IssueLabel {
  return { id: 'lab1', name: 'needs-design', color: 'label-3', ...overrides }
}

// ---------------------------------------------------------------- releases (013) ----

export function aStackRef(overrides: Partial<StackRef> = {}): StackRef {
  return { id: 'st1', name: 'Backend', ...overrides }
}

/** An active stack with its open release, as `POST …/stacks` answers (plan 036). */
export function aStack(overrides: Partial<Stack> = {}): Stack {
  return {
    id: 'st1',
    projectId: 'p1',
    name: 'Backend',
    position: 0,
    archivedAt: null,
    openRelease: { id: 'rel1', version: '2.4', targetDate: null, status: 'OPEN' },
    issueCount: 0,
    testProcedure: null,
    ...overrides,
  }
}

export function aStackInput(overrides: Partial<StackInput> = {}): StackInput {
  return { name: 'Backend', ...overrides }
}

export function aStackUpdate(overrides: Partial<StackUpdate> = {}): StackUpdate {
  return { name: 'Backend', ...overrides }
}

export function aStackOrder(overrides: Partial<StackOrder> = {}): StackOrder {
  return { stackIds: ['st1'], ...overrides }
}

export function aRelease(overrides: Partial<Release> = {}): Release {
  return {
    id: 'rel1',
    projectId: 'p1',
    stackId: 'st1',
    stackName: 'Backend',
    version: '2.4',
    description: null,
    targetDate: null,
    status: 'OPEN',
    cutAt: null,
    cutBy: null,
    closedAt: null,
    closedBy: null,
    productionAt: null,
    productionBy: null,
    testing: null,
    includedCount: 0,
    targetingCount: 0,
    createdAt: AT,
    updatedAt: null,
    ...overrides,
  }
}

/**
 * A version nothing has run against — `hasRun: false` and both counts **null**.
 *
 * The one default in this file chosen for a reason beyond "least interesting": `ReleaseVerdict` says
 * an untested version and a passing one are not the same claim, so a fixture defaulting
 * `casesPassed` to `0` would let a `?? 0` anywhere between the wire and a rendered meter pass every
 * test in the tree. The inert default is the one that catches the defect.
 */
export function aReadinessSummary(overrides: Partial<ReadinessSummary> = {}): ReadinessSummary {
  return {
    verdict: 'NOT_TESTED',
    storiesDone: 0,
    storiesTotal: 0,
    linkedCases: 0,
    hasRun: false,
    casesPassed: null,
    casesFailed: null,
    resultsWithoutStack: 0,
    ...overrides,
  }
}

/** A row in `releases.html`'s table — its readiness is inline, never a second read. */
export function aReleaseSummary(overrides: Partial<ReleaseSummary> = {}): ReleaseSummary {
  return {
    id: 'rel1',
    stackId: 'st1',
    stackName: 'Backend',
    version: '2.4',
    description: null,
    targetDate: null,
    status: 'OPEN',
    cutAt: null,
    closedAt: null,
    includedCount: 0,
    targetingCount: 0,
    createdAt: AT,
    cutBy: null,
    closedBy: null,
    productionAt: null,
    productionBy: null,
    testing: null,
    readiness: aReadinessSummary(),
    ...overrides,
  }
}

/** A release area of a cut release (plan 041): "No area", one part, nobody's. */
export function aReleaseArea(overrides: Partial<ReleaseArea> = {}): ReleaseArea {
  return {
    areaId: null,
    part: 1,
    name: null,
    owner: null,
    startedAt: null,
    testState: 'TO_DO',
    sheetWritten: 0,
    sheetTotal: 0,
    runCount: 0,
    running: false,
    ...overrides,
  }
}

type ReleaseTask = ReleaseIssue['tasks'][number]

/**
 * One issue of a release's contents — no area, no audience, nothing waiting to be sorted, no verdict.
 * A task given without `needs` is served with none, and without `mustTest` as not marked.
 */
export function aReleaseIssue(
  overrides: Partial<Omit<ReleaseIssue, 'tasks'>> & {
    tasks?: (Omit<ReleaseTask, 'needs' | 'mustTest'> &
      Partial<Pick<ReleaseTask, 'needs' | 'mustTest'>>)[]
  } = {},
): ReleaseIssue {
  const { tasks = [], ...rest } = overrides
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    type: anIssueType(),
    priority: 'MEDIUM',
    summary: null,
    assignee: null,
    areaId: null,
    audienceId: null,
    part: 1,
    suggested: [],
    proposedArea: null,
    sortingPending: false,
    needs: [],
    status: aStatusRef(),
    mustTest: false,
    testState: 'TO_TEST',
    verdict: null,
    mergeWaiting: null,
    cases: aCaseCounts(),
    run: null,
    findings: [],
    ...rest,
    tasks: tasks.map((task) => ({ needs: [], mustTest: false, ...task })),
  }
}

/** An open release's contents with nothing in them — pass `status: 'CUT'`, `cutAt` and `cutBy` for a cut one. */
export function aReleaseContents(overrides: Partial<ReleaseContents> = {}): ReleaseContents {
  return {
    releaseId: 'rel1',
    stackId: 'st1',
    stackName: 'Backend',
    version: '2.4',
    status: 'OPEN',
    cutAt: null,
    cutBy: null,
    areaLimit: 9,
    audiences: [],
    areas: [],
    releaseAreas: [],
    issues: [],
    productionAt: null,
    productionBy: null,
    closedAt: null,
    closedBy: null,
    smokeTest: null,
    testing: aReleaseTesting(),
    carried: [],
    waitingCount: 0,
    openFindingCount: 0,
    ...overrides,
  }
}

export function aCutPreview(overrides: Partial<CutPreview> = {}): CutPreview {
  return {
    contents: aReleaseContents(),
    nextVersion: '2.5',
    targetingCount: 0,
    waiting: [],
    inTesting: [],
    needs: [],
    ...overrides,
  }
}

export function aCutInput(overrides: Partial<CutInput> = {}): CutInput {
  return { seenKeys: ['ACME-1'], holdBack: [], nextVersion: null, nextTargetDate: null, ...overrides }
}

/** The answer to a cut: the release now `CUT`, and the stack's new open one. */
export function aCutResult(overrides: Partial<CutResult> = {}): CutResult {
  return {
    contents: aReleaseContents({ status: 'CUT', cutAt: AT, cutBy: aUserRef() }),
    next: aRelease({ id: 'rel2', version: '2.5' }),
    also: [],
    ...overrides,
  }
}

/** The other end of a need (plan 042): a Backend issue in its open release, not behind. */
export function aNeedLink(overrides: Partial<NeedLink> = {}): NeedLink {
  return {
    key: 'ACME-2',
    title: 'Remember the session on the server',
    stack: { id: 'st1', name: 'Backend' },
    status: aStatusRef(),
    stage: 'OPEN',
    releaseId: 'rel1',
    version: '2.4',
    mergeWaiting: null,
    behind: false,
    failed: false,
    ...overrides,
  }
}

/** A need as a board card names it. */
export function aCardNeed(overrides: Partial<CardNeed> = {}): CardNeed {
  return { key: 'ACME-2', behind: false, ...overrides }
}

/** One link with both ends: a Frontend issue needs {@link aNeedLink}'s Backend one. */
export function anIssueNeed(overrides: Partial<IssueNeed> = {}): IssueNeed {
  return {
    issue: aNeedLink({
      key: 'ACME-1',
      title: 'Keep me signed in',
      stack: { id: 'st2', name: 'Frontend' },
      releaseId: 'rel3',
      version: '3.1',
    }),
    needs: aNeedLink(),
    ...overrides,
  }
}

/** The keys of {@link anIssueNeed}'s link, as a cut acknowledges it. */
export function aNeedPair(overrides: Partial<NeedPair> = {}): NeedPair {
  return { key: 'ACME-1', needsKey: 'ACME-2', ...overrides }
}

/** A further release of a joint cut, as `CutInput.also` names it. */
export function aCutRef(overrides: Partial<CutRef> = {}): CutRef {
  return {
    releaseId: 'rel3',
    seenKeys: ['ACME-2'],
    holdBack: [],
    nextVersion: null,
    nextTargetDate: null,
    ...overrides,
  }
}

export function aReleaseAreaInput(overrides: Partial<ReleaseAreaInput> = {}): ReleaseAreaInput {
  return { areaId: null, part: 1, ownerId: null, name: null, ...overrides }
}

export function aReleasePartInput(overrides: Partial<ReleasePartInput> = {}): ReleasePartInput {
  return { part: 1, ...overrides }
}

/** A verdict on an issue of a cut release (plan 043): passed, a screen checked, no note and no file. */
export function aTestVerdict(overrides: Partial<TestVerdict> = {}): TestVerdict {
  return {
    id: 'ck1',
    releaseId: 'rel1',
    stackName: 'Backend',
    version: '2.4',
    result: 'PASS',
    checked: 'SCREEN',
    note: null,
    recordedBy: aUserRef(),
    recordedAt: AT,
    attachments: [],
    runId: null,
    runNumber: null,
    byRun: false,
    runEvidence: null,
    findingId: null,
    findingNumber: null,
    finding: null,
    ...overrides,
  }
}

/**
 * {@link aTestVerdict} as a release's contents carry it: a count in place of the files.
 * A summary made by spreading a whole verdict drops `runEvidence` and `finding`, which only a whole
 * verdict carries.
 */
export function aTestVerdictSummary(
  overrides: Partial<TestVerdictSummary> & { runEvidence?: unknown; finding?: unknown } = {},
): TestVerdictSummary {
  const { attachments, runEvidence: _, finding: __, ...verdict } = aTestVerdict()
  const { runEvidence: ___, finding: ____, ...rest } = overrides
  return { ...verdict, fileCount: attachments.length, ...rest }
}

export function aTestVerdictInput(overrides: Partial<TestVerdictInput> = {}): TestVerdictInput {
  return { result: 'PASS', checked: 'SCREEN', ...overrides }
}

export function aSmokeTest(overrides: Partial<SmokeTest> = {}): SmokeTest {
  return {
    id: 'ck9',
    result: 'PASS',
    note: null,
    recordedBy: aUserRef(),
    recordedAt: AT,
    attachments: [],
    ...overrides,
  }
}

export function aSmokeTestInput(overrides: Partial<SmokeTestInput> = {}): SmokeTestInput {
  return { result: 'PASS', ...overrides }
}

/** The counts of a release with nothing in it. */
export function aReleaseTesting(overrides: Partial<ReleaseTesting> = {}): ReleaseTesting {
  return {
    toTest: 0,
    passed: 0,
    failed: 0,
    retest: 0,
    notTested: 0,
    mustTestBlocking: [],
    ...overrides,
  }
}

/** A failed issue that closing 2.4 moved to 2.5. */
export function aCarriedIssue(overrides: Partial<CarriedIssue> = {}): CarriedIssue {
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    releaseId: 'rel2',
    version: '2.5',
    verdict: aTestVerdictSummary({ result: 'FAIL', note: 'Signed out after a reload.' }),
    ...overrides,
  }
}

export function aFailedIn(overrides: Partial<FailedIn> = {}): FailedIn {
  return { releaseId: 'rel1', stackName: 'Backend', version: '2.4', ...overrides }
}

export function aReleaseStepInput(overrides: Partial<ReleaseStepInput> = {}): ReleaseStepInput {
  return { unpassedKeys: [], ...overrides }
}

/** The answer to marking one cut release in production. */
export function aReleaseStepResult(overrides: Partial<ReleaseStepResult> = {}): ReleaseStepResult {
  return {
    releases: [
      aReleaseContents({
        status: 'CUT',
        cutAt: AT,
        cutBy: aUserRef(),
        productionAt: AT,
        productionBy: aUserRef(),
      }),
    ],
    ...overrides,
  }
}

export function aReleaseStories(overrides: Partial<ReleaseStories> = {}): ReleaseStories {
  return { done: 0, total: 0, inProgress: 0, notStarted: 0, excludedSpikes: 0, ...overrides }
}

/** Null counts by default, for {@link aReadinessSummary}'s reason. */
export function aReleaseTests(overrides: Partial<ReleaseTests> = {}): ReleaseTests {
  return {
    hasRun: false,
    linkedCases: 0,
    resultsWithoutStack: 0,
    withResult: null,
    passed: null,
    failed: null,
    blocked: null,
    untested: null,
    latestExecutedAt: null,
    latestRunId: null,
    latestRunName: null,
    executedBy: null,
    ...overrides,
  }
}

export function aReleaseBlocker(overrides: Partial<ReleaseBlocker> = {}): ReleaseBlocker {
  return {
    key: 'PRJ-1',
    title: 'An issue',
    type: anIssueType(),
    status: aStatusRef(),
    casesPassed: 0,
    casesFailed: 0,
    casesBlocked: 0,
    casesUntested: 0,
    failedCaseKeys: [],
    ...overrides,
  }
}

export function aRoadmapEpic(overrides: Partial<RoadmapEpic> = {}): RoadmapEpic {
  return {
    key: 'PRJ-9',
    title: 'An epic',
    startDate: null,
    targetDate: null,
    statusKind: 'NOT_STARTED',
    completionPercent: null,
    ...overrides,
  }
}

export function aReleaseReadiness(overrides: Partial<ReleaseReadiness> = {}): ReleaseReadiness {
  return {
    releaseId: 'rel1',
    version: '2.4',
    status: 'OPEN',
    verdict: 'NOT_TESTED',
    stories: aReleaseStories(),
    tests: aReleaseTests(),
    blockers: [],
    epics: [],
    scopeAddedAfterCreation: 0,
    ...overrides,
  }
}

export function aRoadmapRelease(overrides: Partial<RoadmapRelease> = {}): RoadmapRelease {
  return {
    id: 'rel1',
    version: '2.4',
    targetDate: null,
    date: null,
    status: 'OPEN',
    verdict: 'NOT_TESTED',
    epics: [],
    ...overrides,
  }
}

export function aRoadmapLane(overrides: Partial<RoadmapLane> = {}): RoadmapLane {
  return { stack: aStackRef(), releases: [], ...overrides }
}

/**
 * No lanes by default — the state of a project whose Manager removed every stack. A new project
 * starts with "Main" (plan 036), so a test of the ordinary roadmap passes a lane.
 */
export function aRoadmap(overrides: Partial<Roadmap> = {}): Roadmap {
  return { lanes: [], unscheduled: [], ...overrides }
}

export function anIssueRef(overrides: Partial<IssueRef> = {}): IssueRef {
  return { key: 'PRJ-1', title: 'An issue', typeLevel: 'STORY', ...overrides }
}

/** The three `last*` members are required and nullable together — a case never run is three nulls. */
export function anIssueTestCase(overrides: Partial<IssueTestCase> = {}): IssueTestCase {
  return {
    caseId: 'c1',
    caseKey: 'TC-1',
    title: 'A case',
    lastResultKind: null,
    lastExecutedAt: null,
    lastReleaseVersion: null,
    ...overrides,
  }
}

/** A waiting suggestion of an existing case (plan 047). */
export function aCaseSuggestion(overrides: Partial<CaseSuggestion> = {}): CaseSuggestion {
  return {
    id: 'sg1',
    caseId: 'c1',
    caseKey: 'TC-1',
    caseTitle: 'A case',
    reason: 'It checks the behaviour the issue changes.',
    createdAt: AT,
    createdBy: aUserRef(),
    ...overrides,
  }
}

export function aCaseSuggestionsOutcome(
  overrides: Partial<CaseSuggestionsOutcome> = {},
): CaseSuggestionsOutcome {
  return { items: [{ caseKey: 'TC-1', added: true, skipped: null }], ...overrides }
}

/** An issue with no area, no sheet and nothing linked, decided or proposed. */
export function aCaseSuggestionMaterial(
  overrides: Partial<CaseSuggestionMaterial> = {},
): CaseSuggestionMaterial {
  return {
    key: 'PRJ-1',
    title: 'An issue',
    type: anIssueType(),
    summary: null,
    description: null,
    acceptanceCriteria: [],
    comments: [],
    parent: null,
    tasks: [],
    sheet: null,
    areaId: null,
    areaName: null,
    candidates: [],
    candidatesTruncated: false,
    linked: [],
    decided: [],
    proposedTitles: [],
    ...overrides,
  }
}

export function aCaseSuggestionRequest(
  overrides: Partial<CaseSuggestionRequest> = {},
): CaseSuggestionRequest {
  return { jobId: 'job1', ...overrides }
}

/** A linked case with no result for the release: the five result members are null together. */
export function aReleaseCase(overrides: Partial<ReleaseCase> = {}): ReleaseCase {
  return {
    caseId: 'c1',
    caseKey: 'TC-1',
    title: 'A case',
    lifecycleStatus: 'APPROVED',
    outcome: 'NOT_RUN',
    statusKind: null,
    runId: null,
    runKey: null,
    executedBy: null,
    executedAt: null,
    ...overrides,
  }
}

export function aReleaseIssueCases(overrides: Partial<ReleaseIssueCases> = {}): ReleaseIssueCases {
  return { cases: [], suggestedResult: null, openRun: null, ...overrides }
}

/** Nothing linked and nothing to review. */
export function aCaseCounts(overrides: Partial<CaseCounts> = {}): CaseCounts {
  return {
    linked: 0,
    passed: 0,
    failed: 0,
    blockedOrSkipped: 0,
    notRun: 0,
    stale: 0,
    toReview: 0,
    caseIds: [],
    ...overrides,
  }
}

/** A proposal's row in the review queue, for no issue. */
export function anAiProposalSummary(overrides: Partial<AiProposalSummary> = {}): AiProposalSummary {
  return {
    id: 'ap1',
    title: 'A proposed case',
    verdict: 'UNVERIFIED',
    verdictSource: 'NONE',
    status: 'PENDING',
    createdAt: AT,
    filedByAgent: true,
    stepCount: 0,
    issueKey: null,
    reason: null,
    ...overrides,
  }
}

export function anAiProposal(overrides: Partial<AiProposal> = {}): AiProposal {
  return {
    id: 'ap1',
    projectId: 'p1',
    title: 'A proposed case',
    verdict: 'UNVERIFIED',
    verdictSource: 'NONE',
    verifies: [],
    status: 'PENDING',
    createdAt: AT,
    filedByAgent: true,
    issueKey: null,
    reason: null,
    ...overrides,
  }
}

export function aCaseVerification(overrides: Partial<CaseVerification> = {}): CaseVerification {
  return { caseId: 'c1', issues: [], ...overrides }
}

/** A row in a list — the work table, an epic's children, a story's sub-tasks. */
export function anIssueSummary(overrides: Partial<IssueSummary> = {}): IssueSummary {
  return {
    key: 'PRJ-1',
    title: 'An issue',
    type: anIssueType(),
    status: aStatusRef(),
    projectId: 'p1',
    projectKey: 'PRJ',
    agentEligible: false,
    ...overrides,
  }
}

/**
 * One issue.
 *
 * `completion` is **absent** by default and not a zeroed object: it is epics-only on the wire, and
 * a fixture that always carried one would let a story page render a meter the server can never
 * send it (D8).
 */
export function anIssue(overrides: Partial<Issue> = {}): Issue {
  return {
    key: 'PRJ-1',
    seq: 1,
    title: 'An issue',
    type: anIssueType(),
    status: aStatusRef(),
    projectId: 'p1',
    projectKey: 'PRJ',
    watchers: [],
    children: [],
    allowedTransitions: [],
    createdAt: AT,
    agentEligible: false,
    // Null unless the issue carries the Blocked mark (plan 037): a reason, when, and who.
    blocked: null,
    attachments: [],
    // No stack and so no release: the state of an issue nobody has tagged, and the only one an epic
    // can be in (plan 036). `releaseState` is null exactly when `release` is.
    stackId: null,
    stack: null,
    releaseState: null,
    // Plan 038: no pull request names the issue, so no merge is waiting on anything. `branchName` is
    // what the server derives from the key and title above (key, `-`, the title cut to the rules).
    pullRequests: [],
    branchName: 'prj-1-an-issue',
    mergeWaiting: null,
    // Plan 040: nobody has sorted the issue, so it has no values, nothing suggested and no wait.
    area: null,
    audience: null,
    summary: null,
    proposedArea: null,
    suggested: [],
    sortingPending: false,
    // Plan 042: it needs nothing and nothing needs it.
    needs: [],
    neededBy: [],
    // Plan 043: not must-test, and no tester has recorded anything on it.
    mustTest: false,
    verdicts: [],
    // Plan 046: no finding was found in it and none was logged to it.
    findings: [],
    loggedFrom: [],
    ...overrides,
  }
}

/** One pull request that names an issue (plan 038): an open one that delivers, into the default branch. */
export function anIssuePullRequest(overrides: Partial<IssuePullRequest> = {}): IssuePullRequest {
  return {
    repository: 'northwind/acme-storefront',
    number: 412,
    title: 'PRJ-1 An issue',
    url: 'https://github.com/northwind/acme-storefront/pull/412',
    state: 'OPEN',
    baseBranch: 'main',
    intoDefaultBranch: true,
    delivers: true,
    fromFork: false,
    authorLogin: 'octocat',
    updatedAt: AT,
    ...overrides,
  }
}

/** A repository's GitHub connection (plan 038), as listed: connected, nothing delivered yet, nothing refused. */
export function aGithubConnection(overrides: Partial<GithubConnection> = {}): GithubConnection {
  return {
    repositoryId: 'repo1',
    hookUrl: 'https://tcms.example.com/api/v1/hooks/github/Zk3q0b1v8Xw2n5Yd',
    fullName: null,
    createdAt: AT,
    lastDeliveryAt: null,
    lastRefusedAt: null,
    ...overrides,
  }
}

/** What `connectGithub` answers — the connection and the one-time secret (plan 038). */
export function aGithubConnectionSecret(
  overrides: Partial<GithubConnectionSecret> = {},
): GithubConnectionSecret {
  return { connection: aGithubConnection(), secret: 'k3J8mQ0fT9xYb2LwA7dNcE5uPzR1sHvG', ...overrides }
}

/* ------------------------------------------------------------- assist (039) ---- */

export function anAssistModel(overrides: Partial<AssistModel> = {}): AssistModel {
  return { provider: 'anthropic', id: 'claude-sonnet-5-5', label: 'Claude Sonnet 5.5', ...overrides }
}

/** AI on, one model. Pass `{ enabled: false, models: [] }` for an instance with it off. */
export function anAssistStatus(overrides: Partial<AssistStatus> = {}): AssistStatus {
  return { enabled: true, models: [anAssistModel()], ...overrides }
}

/** A project with no server agent: `configured: false`, every nullable field null. */
export function aServerAgent(overrides: Partial<ServerAgent> = {}): ServerAgent {
  return {
    configured: false,
    enabled: false,
    provider: null,
    model: null,
    keyHint: null,
    monthlyTokenBudget: 2000000,
    tokensThisMonth: 0,
    keyRefusedCode: null,
    updatedAt: null,
    dailyDigest: true,
    ...overrides,
  }
}

export function aServerAgentInput(overrides: Partial<ServerAgentInput> = {}): ServerAgentInput {
  return {
    provider: 'anthropic',
    model: 'claude-sonnet-5-5',
    apiKey: 'sk-ant-test-0000',
    enabled: true,
    monthlyTokenBudget: 2000000,
    ...overrides,
  }
}

/** A job waiting for a person: never run, nothing spent, no payer. */
export function anAiJob(overrides: Partial<AiJob> = {}): AiJob {
  return {
    id: 'aj1',
    kind: 'agent.check',
    title: 'Check the server agent',
    state: 'WAITING',
    waitingReason: 'NO_SERVER_AGENT',
    requestedBy: null,
    payer: null,
    paidBy: null,
    provider: null,
    model: null,
    inputTokens: 0,
    outputTokens: 0,
    errorCode: null,
    summary: null,
    createdAt: AT,
    startedAt: null,
    finishedAt: null,
    subjectId: null,
    subjectKey: null,
    ...overrides,
  }
}

export function anAiJobPage(overrides: Partial<AiJobPage> = {}): AiJobPage {
  return { items: [anAiJob()], page: 0, size: 50, total: 1, ...overrides }
}

export function anAssistantCredential(overrides: Partial<AssistantCredential> = {}): AssistantCredential {
  return { token: 'eyJhbGciOiJIUzI1NiJ9.eyJ0eXAiOiJhdCthc3Npc3QifQ.c2ln', expiresAt: AT, ...overrides }
}

export function anAiJobRun(overrides: Partial<AiJobRun> = {}): AiJobRun {
  return {
    leaseId: 'ls1',
    jobId: 'aj1',
    kind: 'agent.check',
    instructions: 'Call tcms_whoami and name the project.',
    input: {},
    tools: ['tcms_whoami'],
    credential: anAssistantCredential(),
    maxSteps: 30,
    maxTokens: 200000,
    deadline: AT,
    ...overrides,
  }
}

export function anAiJobClaimed(overrides: Partial<AiJobClaimed> = {}): AiJobClaimed {
  return { ...anAiJobRun(), provider: 'anthropic', model: 'claude-sonnet-5-5', apiKey: 'sk-ant-test-0000', ...overrides }
}

export function anAiJobResult(overrides: Partial<AiJobResult> = {}): AiJobResult {
  return { outcome: 'DONE', model: 'claude-sonnet-5-5', inputTokens: 1200, outputTokens: 300, ...overrides }
}

export function aCurrentAssistant(overrides: Partial<CurrentAssistant> = {}): CurrentAssistant {
  return { tokenId: 'tk1', name: 'claude-code', projectId: null, ...overrides }
}

export function anIssueComment(overrides: Partial<IssueComment> = {}): IssueComment {
  return { id: 'c1', body: 'A comment', author: aUserRef(), createdAt: AT, attachments: [], ...overrides }
}

/** A file an issue holds. A draft is this with `url: ''`, a comment's file with its `commentId`. */
export function anAttachment(overrides: Partial<Attachment> = {}): Attachment {
  return {
    id: 'at1',
    filename: 'screenshot.png',
    contentType: 'image/png',
    sizeBytes: 1024,
    url: '/api/v1/issues/PRJ-1/attachments/at1/content',
    uploadedAt: AT,
    uploadedBy: null,
    commentId: null,
    ...overrides,
  }
}

export function anUploadLink(overrides: Partial<UploadLink> = {}): UploadLink {
  return { url: 'https://tcms.acme.test/api/v1/upload-links/secret', expiresAt: AT, ...overrides }
}

export function aCompanyStorage(overrides: Partial<CompanyStorage> = {}): CompanyStorage {
  return { totalBytes: 0, projects: [], ...overrides }
}

/** An empty disk with no files on it: enough room, so no warning. */
export function aSystemStorage(overrides: Partial<SystemStorage> = {}): SystemStorage {
  return { diskTotalBytes: 1_000_000, diskFreeBytes: 1_000_000, lowSpace: false, companies: [], ...overrides }
}

/** A spec link as `tracker` projects it — `stale` false, which is the state a fresh link is in. */
export function anIssueDocLink(overrides: Partial<IssueDocLink> = {}): IssueDocLink {
  return {
    id: 'dl1',
    targetKind: 'DOC_BLOCK',
    relationship: 'REFERENCES',
    stale: false,
    ...overrides,
  }
}

/**
 * A project's workflow — one status, one type, no transitions.
 *
 * Deliberately the least interesting workflow the contract admits: a test about the legal-move set
 * states its own, and one about a screen that merely needs a vocabulary does not inherit a
 * plausible six-status one it never asserted.
 */
export function aProjectWorkflow(overrides: Partial<ProjectWorkflow> = {}): ProjectWorkflow {
  return {
    projectId: 'p1',
    statuses: [aStatusRef()],
    types: [anIssueType()],
    transitions: [],
    ...overrides,
  }
}

export function aTeam(overrides: Partial<Team> = {}): Team {
  return { id: 't1', name: 'A team', leads: [], members: [], projects: [], ...overrides }
}

export function aUserRef(overrides: Partial<UserRef> = {}): UserRef {
  return { id: 'u1', displayName: 'A. Person', email: 'a.person@acme.test', avatarUrl: null, ...overrides }
}

export function aUser(overrides: Partial<User> = {}): User {
  return { ...aUserRef(), status: 'ACTIVE', lastLoginAt: null, teams: [], ...overrides }
}

/**
 * One role, complete rather than minimal like every factory here — `Role` has seven required
 * properties and a double serving a subset is a screen one commit away from a TypeError.
 *
 * `assignable` defaults to `true`: three seeded rows are non-assignable and none of them is what a
 * test that says "a role" means, so the default is the one a grant picker would actually offer.
 */
export function aRole(overrides: Partial<Role> = {}): Role {
  return {
    id: 'r1',
    name: 'Member',
    scope: 'PROJECT',
    builtIn: true,
    assignable: true,
    description: 'Does the everyday work on a project.',
    permissions: ['project:read', 'case:create', 'project:contribute'],
    ...overrides,
  }
}

/**
 * One grant. `user` and `team` are user *xor* team on the wire — the constraint the column carries
 * — so this defaults to the user arm and a team grant is `aRoleAssignment({ user: null, team })`
 * rather than an override that sets both.
 */
export function aRoleAssignment(overrides: Partial<RoleAssignment> = {}): RoleAssignment {
  return {
    id: 'ra1',
    role: aRole(),
    user: aUserRef(),
    team: null,
    projectId: null,
    projectName: null,
    grantedAt: AT,
    // Null is a real answer: a grant written by `provision-company` or by a directory sync has no
    // human actor, which is what `RoleAssignment.grantedBy` being nullable records (B1 / 005 S1).
    grantedBy: null,
    ...overrides,
  }
}

export function aRoleAssignmentChange(
  overrides: Partial<RoleAssignmentChange> = {},
): RoleAssignmentChange {
  return { roleId: 'r1', ...overrides }
}

export function aProjectInvitationInput(
  overrides: Partial<ProjectInvitationInput> = {},
): ProjectInvitationInput {
  return { email: 'dana@acme.test', displayName: 'Dana', ...overrides }
}

/** A person just invited onto a project: a Member grant and an `INVITED` membership. */
export function aProjectInvitation(
  overrides: Partial<ProjectInvitation> = {},
): ProjectInvitation {
  return {
    id: 'ra1',
    role: aRole(),
    user: aUserRef(),
    team: null,
    projectId: 'p1',
    projectName: 'Project',
    grantedAt: AT,
    grantedBy: null,
    status: 'INVITED',
    ...overrides,
  }
}

export function aCiCredentialInput(
  overrides: Partial<CiCredentialInput> = {},
): CiCredentialInput {
  return { name: 'pipeline', ...overrides }
}

/** A live credential that never expires. Its role is always `Automation Service`. */
export function aCiCredential(overrides: Partial<CiCredential> = {}): CiCredential {
  return {
    id: 'tok1',
    name: 'pipeline',
    tokenPrefix: 'tcms_0000000',
    ownerId: 'u1',
    roleId: 'r-automation',
    roleName: 'Automation Service',
    projectId: 'p1',
    expiresAt: null,
    lastUsedAt: null,
    revokedAt: null,
    createdAt: AT,
    ...overrides,
  }
}

export function anIssuedCiCredential(
  overrides: Partial<IssuedCiCredential> = {},
): IssuedCiCredential {
  return { ...aCiCredential(), secret: 'tcms_0000000-not-a-real-secret', ...overrides }
}

export function aUserInvitation(overrides: Partial<UserInvitation> = {}): UserInvitation {
  return { user: aUser(), issued: true, emailed: false, expiresAt: AT, ...overrides }
}

export function anOrgChartProject(overrides: Partial<OrgChartProject> = {}): OrgChartProject {
  return { id: 'p1', key: 'ATL', name: 'Atlas', archived: false, ...overrides }
}

/**
 * One matrix cell. `via` defaults to `DIRECT` with a null `viaTeam`, which is the pairing the
 * contract requires — `viaTeam` is non-null EXACTLY when `via` is `TEAM`, so a test driving the
 * team arm must set both.
 */
export function anOrgChartAssignment(
  overrides: Partial<OrgChartAssignment> = {},
): OrgChartAssignment {
  return { projectId: 'p1', roleName: 'Member', via: 'DIRECT', viaTeam: null, ...overrides }
}

/**
 * One person on the chart. `projects` is empty by default: somebody with no cell in any column the
 * READER can see is the ordinary row, not an edge case, and it is the row `OrgChartGaps` is about.
 */
export function anOrgChartPerson(overrides: Partial<OrgChartPerson> = {}): OrgChartPerson {
  return {
    ...aUserRef(),
    status: 'ACTIVE',
    teams: [],
    leadsTeams: [],
    companyRoles: [],
    projects: [],
    lastLoginAt: null,
    ...overrides,
  }
}

/**
 * `gaps` defaults to empty rather than being omitted, and the two are different claims.
 *
 * It is required on the wire (005 S6) and nullable in neither direction: an org chart with nothing
 * missing serves `[]`. A factory that left it out would make every chart test drive a shape the
 * server cannot send, and the Gaps panel's empty state — the one an administrator sees when the
 * answer is "nobody is missing a grant" — would be the branch nothing exercised.
 */
export function anOrgChart(overrides: Partial<OrgChart> = {}): OrgChart {
  return { teams: [], people: [], projects: [], gaps: [], ...overrides }
}

// ---- tracker integration (004) ----

/**
 * A project's binding. Non-secret by construction — there is no field on this shape that could
 * carry a credential, which is the half of D2 the fixtures can hold.
 */
export function aTrackerBinding(overrides: Partial<TrackerBinding> = {}): TrackerBinding {
  return {
    id: 'tb1',
    projectId: 'p1',
    provider: 'JIRA_CLOUD',
    baseUrl: 'https://acme.atlassian.test',
    externalProject: 'PAY',
    config: {},
    isDefault: true,
    enabled: true,
    createdAt: AT,
    updatedAt: AT,
    lockVersion: 0,
    ...overrides,
  }
}

/**
 * One person's connection, **theirs**.
 *
 * `secretHint` and `accountId` default to null, which is the least interesting body — and, on this
 * shape, the safest default for a fixture to have: a test asserting that a screen does not leak a
 * hint must set one deliberately, or it is asserting against a body that never had one.
 */
export function aTrackerIdentity(overrides: Partial<TrackerIdentity> = {}): TrackerIdentity {
  return {
    id: 'ti1',
    provider: 'JIRA_CLOUD',
    baseUrl: 'https://acme.atlassian.test',
    authMethod: 'PAT',
    secretHint: null,
    accountId: null,
    expiresAt: null,
    lastError: null,
    lastCheckedAt: null,
    enabled: true,
    createdAt: AT,
    updatedAt: AT,
    ...overrides,
  }
}

/** A row of the D19 list — a person, and a state per bound host. Nothing else exists on it. */
export function aTrackerConnectedMember(
  overrides: Partial<TrackerConnectedMember> = {},
): TrackerConnectedMember {
  return { user: aUserRef(), hosts: [], ...overrides }
}

/**
 * An issue **as fetched this request**. Everything on it is live: the key is today's, the title and
 * status were read with one person's credential, and none of it is stored anywhere.
 */
export function aTrackerIssue(overrides: Partial<TrackerIssue> = {}): TrackerIssue {
  return {
    provider: 'JIRA_CLOUD',
    id: '10042',
    key: 'PAY-991',
    title: 'An issue',
    statusCategory: 'TODO',
    statusName: 'To Do',
    url: 'https://acme.atlassian.test/browse/PAY-991',
    bindingId: 'tb1',
    ...overrides,
  }
}

/**
 * A stored link — **no key, no title, no status** (D5/D17), which is the whole shape of the
 * decision and the reason a chip has to fetch or degrade.
 *
 * The default `url` names a key (`PAY-991`) that the default `issueId` (`10042`) does not
 * mention, deliberately: the id-only test asserts the chip renders the id and never the URL's key,
 * and a fixture whose two halves agreed could not tell the two apart.
 */
export function anIssueLink(overrides: Partial<IssueLink> = {}): IssueLink {
  return {
    id: 'il1',
    provider: 'JIRA_CLOUD',
    host: 'https://acme.atlassian.test',
    issueId: '10042',
    url: 'https://acme.atlassian.test/browse/PAY-991',
    bindingId: 'tb1',
    createdAt: AT,
    createdBy: null,
    ...overrides,
  }
}

/** What a change to the review policy would land on (005 S7). All zero, nothing named. */
export function aReviewImpact(overrides: Partial<ReviewImpact> = {}): ReviewImpact {
  return {
    casesInReview: 0,
    suitesInReview: 0,
    plansInReview: 0,
    docsInReview: 0,
    awaitingFinalApproval: 0,
    draftDocPages: 0,
    plansBlockedFromRunning: [],
    ...overrides,
  }
}

export function aDocPageSummary(overrides: Partial<DocPageSummary> = {}): DocPageSummary {
  return { id: 'dp1', key: 'DOC-1', title: 'A page', slug: 'a-page', status: 'DRAFT', updatedAt: AT, ...overrides }
}

/**
 * One search hit. `snippet` is required on the wire and nullable — a page with no blocks matched on
 * its title alone — so it defaults to a fragment rather than to null: a factory whose default was
 * the absent case would make every search test drive the one branch that renders nothing.
 */
export function aDocPageSearchHit(overrides: Partial<DocPageSearchHit> = {}): DocPageSearchHit {
  return { ...aDocPageSummary(), snippet: 'a fragment of the page', ...overrides }
}

/**
 * One row of the artifact register.
 *
 * Complete rather than minimal, like every factory here: the contract's `Artifact` has eight
 * required properties, and a double serving a subset is a component one commit away from a
 * TypeError (§195). `supersededById` is nullable and defaults to `null` — a value on an `ACTIVE`
 * row is a state the server cannot produce.
 *
 * `writeOnce` is `false` here and required on the wire (C7): a row that cannot be corrected is the
 * exception, and a factory defaulting to it would make every register test drive a frozen row.
 */
export function anArtifact(overrides: Partial<Artifact> = {}): Artifact {
  return {
    id: 'af1',
    scope: 'PROJECT',
    category: 'SignOff',
    kind: 'EXTERNAL_URL',
    title: 'An artifact',
    description: null,
    status: 'ACTIVE',
    writeOnce: false,
    supersededById: null,
    inherited: false,
    url: 'https://docs.example.test/a',
    docPageId: null,
    filename: null,
    sizeBytes: null,
    updatedBy: { id: 'u1', displayName: 'L. Lead', email: 'l@x.test', avatarUrl: null },
    updatedAt: AT,
    ...overrides,
  }
}

export function anExternalLink(overrides: Partial<ExternalLink> = {}): ExternalLink {
  return { id: 'el1', targetKind: 'EXTERNAL_URL', relationship: 'VERIFIES', ...overrides }
}

/**
 * One notification channel (§218).
 *
 * `secretHint: null` and `subscriptions: []` are the inert defaults this file's header calls for,
 * and the first of them is more than scenery: null is what the contract says for a kind with no
 * credential of its own, so a webhook fixture that wants a hint must say so. **There is no `secret`
 * property to override** — `NotificationChannel` has none, deliberately, and a fixture that grew one
 * would be a build error here rather than a credential in a response body.
 */
export function aNotificationChannel(
  overrides: Partial<NotificationChannel> = {},
): NotificationChannel {
  return {
    id: 'nc1',
    projectId: 'p1',
    kind: 'SLACK',
    name: 'A channel',
    enabled: true,
    recipients: [],
    secretHint: null,
    subscriptions: [],
    createdAt: AT,
    updatedAt: AT,
    lockVersion: 0,
    ...overrides,
  }
}

/**
 * One event a channel wants.
 *
 * `minFailures: 0` is the contract's own default and means *every occurrence*, which is the least
 * interesting body the schema admits — a test that cares about the threshold says so.
 */
export function aNotificationSubscription(
  overrides: Partial<NotificationSubscription> = {},
): NotificationSubscription {
  return {
    id: 'ns1',
    eventType: 'execution.run_completed',
    minFailures: 0,
    ...overrides,
  }
}

/**
 * One delivery attempt.
 *
 * `eventType` is a bare **string** here because the contract types it as one — a historical row may
 * name an event this instance no longer sends. Serving a live enum member where the contract says
 * string is fine and is what this default does; the reverse is what would fail.
 */
export function aNotificationDelivery(
  overrides: Partial<NotificationDelivery> = {},
): NotificationDelivery {
  return {
    id: 'nd1',
    channelId: 'nc1',
    eventId: '11111111-1111-4111-8111-111111111111',
    eventType: 'execution.run_completed',
    status: 'SENT',
    attempt: 1,
    error: null,
    createdAt: AT,
    updatedAt: AT,
    ...overrides,
  }
}

export function aCurrentUser(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: 'u1',
    email: 'user@acme.test',
    displayName: 'A. User',
    isSystemAdmin: false,
    // True, because an account reached through `provision-company`'s invitation has one. The
    // account-security page's "set a password" branch is the exception and passes its own (005 S9a).
    hasPassword: true,
    teams: [],
    ...overrides,
  }
}

export function anAuthResult(overrides: Partial<AuthResult> = {}): AuthResult {
  return { token: 'token', expiresAt: AT, user: aCurrentUser(), ...overrides }
}

/**
 * A configured issuer, disabled — the state registration always produces.
 *
 * **There is no secret to override**, and that is the shape rather than an omission of this
 * factory's: `IdentityProvider` carries `clientSecretSet` and no property that could hold a
 * credential, so a fixture that grew one would be a build error here rather than a secret in a
 * response body.
 */
export function anIdentityProvider(overrides: Partial<IdentityProvider> = {}): IdentityProvider {
  return {
    id: 'f2000000-0000-4000-8000-000000000001',
    key: 'acme-sso',
    kind: 'OIDC',
    displayName: 'Acme Corporate SSO',
    issuerUri: 'https://issuer.acme.test/realms/acme',
    clientId: 'tcms',
    clientSecretSet: true,
    bindDn: null,
    bindPasswordSet: false,
    startTls: false,
    userSearchBase: null,
    userSearchFilter: null,
    userIdAttribute: null,
    emailAttribute: null,
    displayNameAttribute: null,
    jitProvisioning: false,
    autoLinkVerifiedEmail: false,
    groupClaim: null,
    enabled: false,
    createdAt: AT,
    updatedAt: AT,
    ...overrides,
  }
}

/**
 * A configured directory, disabled — `anIdentityProvider`'s other kind.
 *
 * The eight LDAP columns and the eight OIDC ones are one row and one schema, so this is the same
 * factory with the halves swapped rather than a second shape. `bindPasswordSet` is a boolean here
 * for `clientSecretSet`'s reason: no read path echoes either credential back.
 */
export function aDirectoryProvider(
  overrides: Partial<IdentityProvider> = {},
): IdentityProvider {
  return anIdentityProvider({
    id: 'f3000000-0000-4000-8000-000000000001',
    key: 'acme-directory',
    kind: 'LDAP',
    displayName: 'Acme Directory',
    issuerUri: 'ldaps://dc.acme.test:636',
    clientId: null,
    clientSecretSet: false,
    bindDn: 'cn=service,dc=acme,dc=test',
    bindPasswordSet: true,
    startTls: false,
    userSearchBase: 'ou=people,dc=acme,dc=test',
    userSearchFilter: '(|(userPrincipalName={0})(mail={0}))',
    userIdAttribute: 'objectGUID',
    emailAttribute: 'mail',
    displayNameAttribute: 'displayName',
    ...overrides,
  })
}

/**
 * One sign-in route, as discovery answers it: an id, a label, and which control to render —
 * `OIDC` navigates to the issuer, `LDAP` switches the form to a directory password.
 */
export function anInvitationPreview(
  overrides: Partial<InvitationPreview> = {},
): InvitationPreview {
  return {
    email: 'invitee@acme.test',
    displayName: 'Kim Invitee',
    passwordRequired: true,
    ...overrides,
  }
}

export function aSocialProviderList(
  overrides: Partial<SocialProviderList> = {},
): SocialProviderList {
  return { providers: ['GITHUB', 'GITLAB', 'GOOGLE'], ...overrides }
}

export function aSocialIdentity(overrides: Partial<SocialIdentity> = {}): SocialIdentity {
  return {
    provider: 'GITHUB',
    linkedAt: AT,
    lastLoginAt: null,
    emailAtLink: null,
    ...overrides,
  }
}

export function aSocialIdentityList(
  overrides: Partial<SocialIdentityList> = {},
): SocialIdentityList {
  return { identities: [], ...overrides }
}

export function aSocialRedirect(overrides: Partial<SocialRedirect> = {}): SocialRedirect {
  return { url: 'https://github.com/login/oauth/authorize?client_id=x&state=y', ...overrides }
}

export function anSsoProviderChoice(
  overrides: Partial<SsoProviderChoice> = {},
): SsoProviderChoice {
  return {
    id: 'f2000000-0000-4000-8000-000000000001',
    displayName: 'Acme Corporate SSO',
    kind: 'OIDC',
    ...overrides,
  }
}

/**
 * One recorded act (§242) — **a plain session act by default**: a person, no credential, one
 * target.
 *
 * The three shapes that matter are reached by overriding rather than by three factories, because
 * the distinctions are which fields are null and a factory per shape hides exactly that. A
 * token-driven act sets `actorTokenId`/`actorTokenName` **beside** the person, never instead of
 * them; an unattended job nulls both actor ids; a vanished membership nulls `actorUserName` while
 * `actorUserId` stays.
 */
/**
 * The result of a bulk assignment — §245's preview and its commit share one shape.
 *
 * The least interesting one the contract admits: a preview of nothing. `bulkOperationId` is null,
 * which is what a dry run and a commit that moved nothing both answer, and a test about either
 * overrides away from it.
 */
export function aBulkAssignResult(
  overrides: Partial<ExecutionBulkResult> = {},
): ExecutionBulkResult {
  return {
    dryRun: true,
    total: 0,
    changed: [],
    unchanged: [],
    skipped: [],
    bulkOperationId: null,
    ...overrides,
  }
}

/** One row of a preview — where a case lands, and who it lands on. */
export function anAssignmentChange(
  overrides: Partial<ExecutionAssignmentChange> = {},
): ExecutionAssignmentChange {
  return {
    executionId: 'ex1',
    caseKey: 'TC-1',
    assigneeId: 'user-2',
    assigneeName: 'A. Ana',
    ...overrides,
  }
}

export function anAuditEvent(overrides: Partial<AuditEvent> = {}): AuditEvent {
  return {
    id: 'ae-1',
    projectId: 'p1',
    actorUserId: 'user-1',
    actorUserName: 'A. Actor',
    actorTokenId: null,
    actorTokenName: null,
    action: 'case.updated',
    targetType: 'test_case',
    targetIds: ['c1'],
    changes: null,
    bulkOperationId: null,
    occurredAt: AT,
    ...overrides,
  }
}

/**
 * A run schedule (§247) — complete and typed to the contract, never cast.
 *
 * Every nullable field is spelled out rather than omitted, for `projectSettings`' reason one file
 * up: an omitted key reads as `undefined`, which is falsy and indistinguishable from a decision
 * until a test wants the other branch. Here that matters most for `lastFireError` and `nextFireAt`
 * — the two fields whose *absence* is what the screen renders differently.
 */
export function aRunSchedule(overrides: Partial<RunSchedule> = {}): RunSchedule {
  return {
    id: 'rs-1',
    projectId: 'p1',
    name: 'Nightly smoke',
    cronExpression: '0 0 3 * * MON-FRI',
    zoneId: 'Europe/Sofia',
    scope: { planId: null, caseIds: [], suiteIds: [], tags: ['smoke'] },
    configurationId: null,
    assigneeId: null,
    assigneeName: null,
    enabled: true,
    nextFireAt: AT,
    lastFiredAt: null,
    lastRunId: null,
    lastRunKey: null,
    lastFireError: null,
    createdAt: AT,
    createdBy: 'user-1',
    createdByName: 'O. Owner',
    ...overrides,
  }
}

/**
 * A `.feature` import plan (§255) — **the same shape a `PREVIEW` and an `APPLY` answer**.
 *
 * The default is the least interesting body the contract admits: `PREVIEW`, not applied, nothing to
 * do. A test says what it is about by overriding `scenarios` and `totals`, which are the two the
 * screen reads together — `totals` is the server's tally and is deliberately NOT derived from
 * `scenarios` here, because a fixture that computed it would make the screen's use of the server's
 * count untestable, and re-tallying on the client is exactly what `ImportTotals` exists to stop.
 */
export function anImportPlan(overrides: Partial<FeatureImportPlan> = {}): FeatureImportPlan {
  return {
    mode: 'PREVIEW',
    applied: false,
    scenarios: [],
    suites: [],
    conditions: [],
    orphans: [],
    totals: { create: 0, update: 0, skip: 0, refuse: 0 },
    ...overrides,
  }
}

/**
 * One row of that plan.
 *
 * `reason` defaults to null — the action that needs no explanation — so a test that sets one is
 * naming a sentence from `api-surface.md` §5.4 on purpose. Every other field is present and
 * nullable exactly as the contract has it, so a row for a whole-file refusal is written by nulling
 * `line`, `scenario` and `automationKey` rather than by leaving them out.
 */
export function anImportRow(overrides: Partial<ImportRow> = {}): ImportRow {
  return {
    path: 'features/orders.feature',
    line: 12,
    feature: 'Orders',
    scenario: 'Cancel an order',
    automationKey: 'Orders#Cancel an order',
    action: 'CREATE',
    reason: null,
    caseKey: null,
    preconditions: [],
    ...overrides,
  }
}

/**
 * The import shapes (014 M4). Inert like every factory here, and two of them deliberately so.
 *
 * `anImportPreview` has **no blockers and no statuses**: a preview that could not proceed is the
 * subject of exactly one kind of test, and a test that is about the mapping step should not inherit
 * a collision it never asserted. `anImportRun` is `COMPLETED` with every count at zero, which is the
 * least interesting run the contract admits — a test about the failure path names `FAILED` and its
 * `failureReason` on purpose.
 */
export function aSourceProject(overrides: Partial<SourceProject> = {}): SourceProject {
  return { key: 'PROJ', name: 'Storefront', issueCount: 0, ...overrides }
}

export function aPreviewTypeRow(overrides: Partial<PreviewTypeRow> = {}): PreviewTypeRow {
  return {
    sourceTypeName: 'Story',
    targetTypeId: 'it1',
    targetTypeName: 'Story',
    targetLevel: 'STORY',
    countsTowardCompletion: true,
    count: 0,
    ...overrides,
  }
}

/**
 * One source status.
 *
 * `matched` false and `suggestedStatusId` null is the **unmapped** row — the state the mapping step
 * exists to refuse to skip past — so a test asking for "a status" gets the interesting one for free
 * and a test about a pre-filled row says `matched: true` out loud.
 */
export function aPreviewStatusRow(overrides: Partial<PreviewStatusRow> = {}): PreviewStatusRow {
  return {
    sourceStatusName: 'To Do',
    count: 0,
    matched: false,
    suggestedStatusId: null,
    ...overrides,
  }
}

export function aDroppedField(overrides: Partial<DroppedField> = {}): DroppedField {
  return {
    name: 'Story Points',
    fieldType: 'number',
    valueCount: 0,
    reason: 'estimates here are hours; points have no conversion',
    ...overrides,
  }
}

export function anImportBlocker(overrides: Partial<ImportBlocker> = {}): ImportBlocker {
  return { kind: 'KEY_COLLISION', detail: 'Some keys already exist.', keys: [], ...overrides }
}

export function anImportPreview(overrides: Partial<ImportPreview> = {}): ImportPreview {
  return {
    projectId: 'p1',
    sourceProjectKey: 'PROJ',
    sourceKeyPrefix: 'PROJ',
    projectKeyPrefix: 'PRJ',
    totals: {
      issues: 0,
      labels: 0,
      comments: 0,
      historyEntries: 0,
      fixVersions: 0,
      sprintValues: 0,
    },
    types: [],
    statuses: [],
    droppedFields: [],
    blockers: [],
    ...overrides,
  }
}

export function anImportRun(overrides: Partial<ImportRun> = {}): ImportRun {
  return {
    id: 'ir1',
    projectId: 'p1',
    provider: 'JIRA_CLOUD',
    siteUrl: 'https://northwind.atlassian.net',
    accountEmail: 'ops@northwind.test',
    sourceProjectKey: 'PROJ',
    status: 'COMPLETED',
    startedAt: AT,
    finishedAt: AT,
    // Nullable, and null by default: a run nobody is named for is the state the report has to
    // survive, and a screen that read `startedBy.displayName` would only fail on it.
    startedBy: null,
    issuesImported: 0,
    releasesCreated: 0,
    commentsImported: 0,
    labelsCreated: 0,
    droppedValueCount: 0,
    labelPerSprint: false,
    backlogOrderPreserved: true,
    failureReason: null,
    droppedFields: [],
    statusMapping: [],
    people: [],
    ...overrides,
  }
}

export function anImportRunSummary(overrides: Partial<ImportRunSummary> = {}): ImportRunSummary {
  return {
    id: 'ir1',
    provider: 'JIRA_CLOUD',
    siteUrl: 'https://northwind.atlassian.net',
    sourceProjectKey: 'PROJ',
    status: 'COMPLETED',
    startedAt: AT,
    issuesImported: 0,
    statusesMapped: 0,
    labelsCreated: 0,
    droppedFieldCount: 0,
    ...overrides,
  }
}

/**
 * One timesheet row. **Not against an issue by default**, per this file's inert-defaults rule:
 * `subject` is present only on an ISSUE entry, so the least interesting body the contract admits is
 * a category one — and a test that is about the issue link says so by passing both.
 *
 * `editable: true`, because a fortnight nobody has submitted is what a person is normally looking
 * at. A test about the lock overrides it, and overrides it on the ROW: the contract serves it per
 * entry so that one rule has one home, and a fixture that flipped only the period's flag would be
 * describing a body the server cannot send.
 */
export function aTimeEntry(overrides: Partial<TimeEntry> = {}): TimeEntry {
  return {
    id: 'te1',
    periodId: 'tp1',
    subjectType: 'MEETING',
    spentOn: '2026-09-01',
    hours: 1,
    note: null,
    editable: true,
    ...overrides,
  }
}

export function aTimesheetPeriod(overrides: Partial<TimesheetPeriod> = {}): TimesheetPeriod {
  return {
    id: 'tp1',
    personId: 'u1',
    personName: 'Dana Petrov',
    startsOn: '2026-09-01',
    endsOn: '2026-09-15',
    state: 'OPEN',
    loggedHours: 0,
    // Zero unless the state is APPROVED (016 D-d) — carried apart from `loggedHours` and never
    // summed with it, which is why the default here is not a copy of it.
    approvedHours: 0,
    submittedAt: null,
    decidedAt: null,
    decidedByName: null,
    decisionNote: null,
    editable: true,
    entries: [],
    ...overrides,
  }
}

/**
 * One issue's estimate against its hours (016 D-d).
 *
 * **Every figure is zero and the estimate is null by default**, which is the panel's own empty
 * state rather than a convenience: an issue nobody has estimated and nobody has logged against is
 * the ordinary case, and a fixture carrying hours would let a test pass while asserting nothing
 * about which of the two numbers it read. `approvedHours` and `pendingHours` are separate on
 * purpose and nothing in the product sums them.
 */
export function aTimeRollup(overrides: Partial<TimeRollup> = {}): TimeRollup {
  return {
    issueKey: 'ACME-1',
    estimateHours: null,
    approvedHours: 0,
    pendingHours: 0,
    ...overrides,
  }
}

/**
 * An epic's totals and a row per counted child.
 *
 * `children: []` by default, and an epic with no children is a real state the panel renders — it
 * is what a freshly cut epic looks like, not a load that failed.
 */
export function anEpicTimeRollup(overrides: Partial<EpicTimeRollup> = {}): EpicTimeRollup {
  return {
    epicKey: 'ACME-100',
    estimateHours: 0,
    approvedHours: 0,
    pendingHours: 0,
    children: [],
    ...overrides,
  }
}

/**
 * One row of the approvals queue.
 *
 * `projectTotals` is empty by default and that is the honest inert value: it deliberately does not
 * add up to `period.loggedHours` (a project-less entry has no row, and neither has one against a
 * project the approver cannot see), so a default that mirrored the period's total would be a claim
 * the contract does not make.
 */
export function aTimesheetQueueEntry(
  overrides: Partial<TimesheetQueueEntry> = {},
): TimesheetQueueEntry {
  return {
    period: aTimesheetPeriod(),
    projectTotals: [],
    ...overrides,
  }
}

/* ----------------------------------------------------------------- staffing ---- */

/**
 * Somebody's contracted hours, and the one value in this file that is not the least interesting the
 * contract admits.
 *
 * `weeklyHours: 40` rather than `0`, because a profile exists precisely to record contracted hours
 * and a person contracted for none is not a body this product produces. The absence this file's rule
 * is really about is the *missing profile*, which is `profile: null` on `aPersonCapacity` — a
 * separate state, and the one that must never render as `0h` or as a default of 40 (017 correction 4).
 *
 * `experienceSince` is a date and `experienceYears` is derived from it server-side (017 D-b). The two
 * agree here, and a test that changes one changes both.
 */
export function aPersonProfile(overrides: Partial<PersonProfile> = {}): PersonProfile {
  return {
    personId: 'u1',
    weeklyHours: 40,
    jobTitle: null,
    location: null,
    experienceSince: null,
    experienceYears: null,
    ...overrides,
  }
}

export function aSkill(overrides: Partial<Skill> = {}): Skill {
  return { id: 'sk1', name: 'Playwright', ...overrides }
}

/**
 * One absence. `dayFraction: 1` is a whole day, which is the ordinary one; `member.html`'s *half
 * day* is `0.5` and a test about it says so (017 D-d).
 */
export function anAbsence(overrides: Partial<Absence> = {}): Absence {
  return {
    id: 'ab1',
    personId: 'u1',
    startsOn: '2026-08-29',
    endsOn: '2026-08-29',
    kind: 'LEAVE',
    dayFraction: 1,
    note: null,
    ...overrides,
  }
}

export function anAllocation(overrides: Partial<Allocation> = {}): Allocation {
  return {
    id: 'al1',
    projectId: 'p1',
    personId: 'u1',
    person: aUserRef(),
    percent: 50,
    startsOn: '2026-09-01',
    endsOn: '2026-11-30',
    note: null,
    ...overrides,
  }
}

/**
 * One person over one window, with a profile and **nothing allocated** — which is the emptiest body
 * the contract admits for somebody who exists, and is deliberately not the emptiest body it admits
 * at all.
 *
 * `utilisationPercent` is `null` and that is the default rather than a scenario: allocated capacity
 * is zero here, and 017 D-i is explicit that `0%` would claim this person is idle when the true
 * statement is that nobody has planned their time. A test about utilisation names both numbers.
 *
 * The no-profile state is `aPersonCapacity({ profile: null, capacityHours: null, absenceHours: null,
 * allocatedCapacityHours: null, approvedHours: null })` — five nulls together, because they arrive
 * together, and a fixture carrying only the first would describe a body the server cannot send.
 */
export function aPersonCapacity(overrides: Partial<PersonCapacity> = {}): PersonCapacity {
  return {
    person: aUserRef(),
    profile: aPersonProfile(),
    skills: [],
    capacityHours: 80,
    absenceHours: 0,
    allocatedPercent: 0,
    allocatedCapacityHours: 0,
    freePercent: 100,
    peakPercent: 0,
    peakOn: null,
    overAllocated: false,
    approvedHours: 0,
    utilisationPercent: null,
    freeFrom: '2026-09-01',
    allocations: [],
    absences: [],
    ...overrides,
  }
}

/**
 * The company view. `overAllocated` is served as its own list rather than filtered on the client, so
 * the panel and the row badge above it cannot disagree — and it is empty here beside an empty
 * `people`, which is the only pair that is self-consistent by default.
 */
export function aStaffingCapacityView(
  overrides: Partial<StaffingCapacityView> = {},
): StaffingCapacityView {
  return { from: '2026-09-01', to: '2026-11-30', people: [], overAllocated: [], ...overrides }
}

/**
 * The caller's own capacity (017 D-m). `hasProfile` is served explicitly so a screen can say *no
 * profile recorded* rather than *failed to load* — the two are identical from a null alone.
 */
export function aSelfCapacity(overrides: Partial<SelfCapacity> = {}): SelfCapacity {
  return {
    from: '2026-09-01',
    to: '2026-09-15',
    capacityHours: 80,
    absenceHours: 0,
    allocatedPercent: 0,
    hasProfile: true,
    ...overrides,
  }
}

/** This project's staffing. No row names another project (017 D-f). */
export function aProjectStaffingView(
  overrides: Partial<ProjectStaffingView> = {},
): ProjectStaffingView {
  return { from: '2026-09-01', to: '2026-11-30', allocations: [], people: [], ...overrides }
}

/**
 * A client organisation.
 *
 * **The default is a client with projects**, because the interesting assertions in this module are
 * about a company that has clients; the empty case is asserted by serving `[]` to `GET /clients`
 * rather than by a fixture, since "no clients" is the absence of a body and not a shape of one.
 *
 * No rate, no cost and no hours figure — none of them is on this schema, and none is on any other
 * in the `clients` tag. What a client's work is worth is M8's (scope §7).
 */
export function aClient(overrides: Partial<Client> = {}): Client {
  return {
    id: 'cl1',
    name: 'Acme Retail',
    location: 'Stockholm',
    industry: 'retail',
    notes: null,
    status: 'ACTIVE',
    accountManager: null,
    projectCount: 2,
    contactCount: 3,
    createdAt: '2026-03-04T09:00:00Z',
    ...overrides,
  }
}

/** The two fields a project card, an overview chip or a picker option renders. */
export function aClientRef(overrides: Partial<ClientRef> = {}): ClientRef {
  return { id: 'cl1', name: 'Acme Retail', ...overrides }
}

/**
 * A contact — a person to talk to, and **not an account**. There is no `userId` on this shape and
 * there never will be one without reopening scope D1.
 */
export function aClientContact(overrides: Partial<ClientContact> = {}): ClientContact {
  return {
    id: 'cc1',
    name: 'Hanna Lund',
    role: 'Product owner',
    email: 'hanna.lund@acme.test',
    phone: '+46 8 555 0142',
    ...overrides,
  }
}

/** A project on the client page — the four fields `Project` already carries, and no more. */
export function aClientProject(overrides: Partial<ClientProject> = {}): ClientProject {
  return { id: 'p1', key: 'ACME', name: 'Acme Storefront', archived: false, ...overrides }
}

/**
 * `client.html` in one document.
 *
 * **`projects` and `contacts` default to empty**, per this module's rule that a factory's defaults
 * are the server's answer for an empty resource: a client recorded a minute ago has neither, and a
 * test that needs them says so.
 */
export function aClientDetail(overrides: Partial<ClientDetail> = {}): ClientDetail {
  return { client: aClient(), contacts: [], projects: [], ...overrides }
}

/**
 * A monetary figure and its currency, always together (019 D-l).
 *
 * There is deliberately no factory that sums two of these. `billing.html` draws one `€52.4k` tile
 * while its own rate-card table carries a EUR client and a CHF client two rows apart, and a helper
 * that added across currencies would be the one place this feature could produce a number that is
 * wrong in both.
 */
export function money(overrides: Partial<Money> = {}): Money {
  return { amount: 0, currency: 'EUR', ...overrides }
}

/** One rate-card entry. `ALL_ROLES` by default — the least specific rung of the ladder (019 D-d). */
export function aRateCardEntry(overrides: Partial<RateCardEntry> = {}): RateCardEntry {
  return {
    id: 'rce1',
    scope: 'ALL_ROLES',
    personId: null,
    roleId: null,
    hourlyRate: 90,
    effectiveFrom: '2026-01-01',
    appliesTo: 'All roles',
    ...overrides,
  }
}

/** One card per client. `entries` defaults to empty — a card set a minute ago has none. */
export function aRateCard(overrides: Partial<RateCard> = {}): RateCard {
  return {
    id: 'rc1',
    client: aClientRef(),
    currency: 'EUR',
    entries: [],
    ...overrides,
  }
}

/**
 * A client and its card, **or a client and `null`** — `billing.html`'s *no rate card yet* row.
 *
 * The default is `null`, because that is the state every new client is in and the one a screen is
 * most likely to render wrongly.
 */
export function aRateCardSlot(overrides: Partial<RateCardSlot> = {}): RateCardSlot {
  return { client: aClientRef(), card: null, ...overrides }
}

/**
 * The money view of a budget, gated on `billing:read`.
 *
 * `HOURS` by default with no client and no priced figure — `billing.html`'s internal-project row,
 * which is the owner's own case and the one nothing may mark as deficient (019 D-p).
 */
export function aBudget(overrides: Partial<Budget> = {}): Budget {
  return {
    projectId: 'p1',
    projectKey: 'ACME',
    projectName: 'Acme Storefront',
    client: null,
    basis: 'HOURS',
    amountHours: 600,
    amountMoney: null,
    approvedHours: 0,
    pricedToDate: null,
    burnPercent: 0,
    ...overrides,
  }
}

/**
 * The **project-scope** burn, and it has no amount and no currency member at all (019 D-h).
 *
 * `basis: null` by default, which is a project with no budget — a state, not an error, and the one
 * where the overview draws no panel.
 */
export function aBudgetBurn(overrides: Partial<BudgetBurn> = {}): BudgetBurn {
  return { basis: null, budgetHours: null, approvedHours: 0, burnPercent: null, ...overrides }
}

/** A draft by default: no number, no issue stamp, nothing on it that only issuing writes. */
export function anInvoice(overrides: Partial<Invoice> = {}): Invoice {
  return {
    id: 'inv1',
    number: null,
    client: aClientRef(),
    periodStart: '2026-09-01',
    periodEnd: '2026-09-30',
    status: 'DRAFT',
    currency: 'EUR',
    total: money(),
    lineCount: 0,
    approvedHours: 0,
    issuedAt: null,
    issuedBy: null,
    ...overrides,
  }
}

/** One project, one rate, the hours at it. */
export function anInvoiceLine(overrides: Partial<InvoiceLine> = {}): InvoiceLine {
  return {
    projectId: 'p1',
    projectName: 'Acme Storefront',
    appliesTo: 'All roles',
    scope: 'ALL_ROLES',
    hours: 0,
    rate: 0,
    amount: money(),
    ...overrides,
  }
}

/**
 * One approved hour behind a line.
 *
 * `periodApprovedBy` is who decided that person's **period** — not who approved this project's
 * hours, and the difference is 019 D-f. A period spans projects while `time:approve` is
 * project-scope, so no field here claims per-project authority.
 */
export function anInvoiceEntry(overrides: Partial<InvoiceEntry> = {}): InvoiceEntry {
  return {
    timeEntryId: 'te1',
    spentOn: '2026-09-02',
    personName: 'Mira Sund',
    hours: 0,
    subjectKey: 'ACME-122',
    subjectTitle: 'Card capture',
    periodApprovedAt: '2026-09-03T08:00:00Z',
    periodApprovedBy: 'Rae Lindqvist',
    ...overrides,
  }
}

/** Hours that are not on a line, counted and named. Never silently dropped (019 D-g). */
export function excludedHours(overrides: Partial<ExcludedHours> = {}): ExcludedHours {
  return { reason: 'NOT_APPROVED', hours: 0, detail: '', ...overrides }
}

/**
 * `invoice.html` in one document.
 *
 * Every array defaults to empty, including `excluded` — an empty `excluded` means every approved
 * hour in the period is on a line, which is a real answer and the one a test should have to opt out
 * of rather than into.
 */
export function anInvoiceDetail(overrides: Partial<InvoiceDetail> = {}): InvoiceDetail {
  return {
    invoice: anInvoice(),
    billTo: null,
    termsDays: 30,
    lines: [],
    entries: [],
    excluded: [],
    budgetEffect: [],
    ...overrides,
  }
}

/** A cost recorded against a project, and never an invoice line (019 D-j). */
export function anExpense(overrides: Partial<Expense> = {}): Expense {
  return {
    id: 'ex1',
    projectId: 'p1',
    projectName: 'Acme Storefront',
    incurredOn: '2026-09-02',
    description: 'Device lab hire',
    amount: money(),
    ...overrides,
  }
}

/** One row of `client.html`'s hours-and-invoices table. Unbilled by default. */
export function aClientBillingRow(overrides: Partial<ClientBillingRow> = {}): ClientBillingRow {
  return {
    periodLabel: 'Sep 2026',
    periodStart: '2026-09-01',
    projectId: 'p1',
    projectName: 'Acme Storefront',
    approvedHours: 0,
    invoiceId: null,
    invoiceNumber: null,
    invoiceStatus: null,
    amount: null,
    ...overrides,
  }
}

/**
 * `client.html`'s two tiles and the table under them.
 *
 * **`amountsVisible` defaults to `false`** — the Account Manager's view, which is the one the value
 * column must be *absent* from rather than empty (019 D-i). A test about Finance's view says so by
 * overriding, which is the direction this file's defaults always run.
 */
export function aClientBillingSummary(
  overrides: Partial<ClientBillingSummary> = {},
): ClientBillingSummary {
  return {
    amountsVisible: false,
    approvedHoursToDate: 0,
    approvedHoursThisQuarter: 0,
    invoiceCount: 0,
    lastIssuedAt: null,
    rows: [],
    ...overrides,
  }
}

/** `billing.html`'s four tiles. Empty arrays mean nothing issued and nothing draftable. */
export function aBillingSummary(overrides: Partial<BillingSummary> = {}): BillingSummary {
  return {
    invoicedYearToDate: [],
    draftableNow: [],
    unapprovedHours: 0,
    clientsBilled: 0,
    ...overrides,
  }
}

/**
 * Delivery analytics (020, M9) — three reports, and every one of them defaults to **sufficient**.
 *
 * The insufficient case is what these fixtures exist to let a test *ask for*: `aBurnUpReport({
 * sufficiency: aReportSufficiency({ sufficient: false, reason: '…' }) })` is the shape the screen
 * must render as a sentence rather than as a flat line at zero, and it is not reachable by clicking
 * through a seeded instance — which is also why `tcmsFaults.analytics('sparse')` exists.
 */
export function aReportSufficiency(
  overrides: Partial<ReportSufficiency> = {},
): ReportSufficiency {
  return {
    sufficient: true,
    reason: null,
    issuesConsidered: 27,
    ...overrides,
  }
}

/**
 * The mockup's numbers: 27 counted, 21 done, and **4 assigned after 2.4 was created** — the one
 * figure in this chart that cannot be reconstructed after the fact (009 review R12).
 */
export function aBurnUpReport(overrides: Partial<BurnUpReport> = {}): BurnUpReport {
  return {
    releaseId: '00000000-0000-4000-8000-0000000009a1',
    releaseVersion: '2.4',
    releaseCreatedAt: '2026-07-01T09:00:00Z',
    countedTotal: 27,
    doneTotal: 21,
    scopeAddedAfterCreation: 4,
    points: [
      { date: '2026-07-01', done: 0, totalScope: 23 },
      { date: '2026-08-12', done: 12, totalScope: 27 },
      { date: '2026-09-02', done: 21, totalScope: 27 },
    ],
    sufficiency: aReportSufficiency(),
    ...overrides,
  }
}

/**
 * Four bands, ordered `count` descending then alphabetically — the order the server serves and the
 * order a test asserting determinism expects.
 *
 * `measuredFrom` is `CREATED` and there is no other value to give it (020 D-c).
 */
export function aCycleTimeReport(overrides: Partial<CycleTimeReport> = {}): CycleTimeReport {
  return {
    measuredFrom: 'CREATED',
    windowDays: 90,
    bands: [
      { typeName: 'Task', count: 41, medianDays: 1.8, p90Days: 4 },
      { typeName: 'Story', count: 18, medianDays: 6.2, p90Days: 14 },
      { typeName: 'Bug', count: 9, medianDays: 3.1, p90Days: 9 },
      { typeName: 'Spike', count: 3, medianDays: 4, p90Days: 7 },
    ],
    sufficiency: aReportSufficiency({ issuesConsidered: 71 }),
    ...overrides,
  }
}

/**
 * `beforeCurrentStatus` shrinks to **zero at the newest point**, which is the property that makes
 * the fourth band honest rather than a fourth status (020 D-d). A fixture whose last point carried
 * a non-zero one would be describing something the server cannot produce.
 */
export function aCumulativeFlowReport(
  overrides: Partial<CumulativeFlowReport> = {},
): CumulativeFlowReport {
  return {
    windowWeeks: 12,
    points: [
      { date: '2026-06-15', notStarted: 14, inFlight: 4, done: 2, beforeCurrentStatus: 7 },
      { date: '2026-08-03', notStarted: 9, inFlight: 5, done: 11, beforeCurrentStatus: 2 },
      { date: '2026-09-01', notStarted: 3, inFlight: 5, done: 19, beforeCurrentStatus: 0 },
    ],
    sufficiency: aReportSufficiency(),
    ...overrides,
  }
}

/** A pack (plan 044): "No area", one part, nobody's, no note and no issues. */
export function aReleasePack(overrides: Partial<ReleasePack> = {}): ReleasePack {
  return {
    releaseId: 'rel1',
    stackName: 'Backend',
    version: '2.4',
    areaId: null,
    areaName: null,
    part: 1,
    parts: 1,
    owner: null,
    testState: 'TO_DO',
    note: null,
    evidenceOnly: false,
    issues: [],
    ...overrides,
  }
}

/** An issue of a pack, with no entry written. */
export function aPackIssue(overrides: Partial<PackIssue> = {}): PackIssue {
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    testState: 'TO_TEST',
    mustTest: false,
    needs: [],
    failed: null,
    entry: null,
    checks: [],
    run: null,
    ...overrides,
  }
}

/** A drafted entry: written with a token, held by nobody, with no open question. */
export function aPackEntry(overrides: Partial<PackEntry> = {}): PackEntry {
  return {
    body: '**Was**\nSigned out after a restart.\n\n**Now**\nStays signed in.\n\n**Example**\nana@acme.test reopens the browser.\n\n**Check**\n- Stays signed in (criterion 1).\n\n**Where to see it**\n1. Sign in, close the browser, open it again.',
    questions: [],
    evidenceOnly: false,
    held: false,
    writtenBy: aUserRef(),
    writtenAt: AT,
    editedBy: null,
    changedSince: false,
    beforeFix: false,
    redraftRequested: false,
    lockVersion: 0,
    noScreen: false,
    ...overrides,
  }
}

/** An open question of an entry. */
export function aPackQuestion(overrides: Partial<PackQuestion> = {}): PackQuestion {
  return {
    question: 'How long is a session kept?',
    assume: 'Thirty days.',
    ...overrides,
  }
}

/** A first write of an entry: no `lockVersion`, the material as it is now. */
export function aPackEntryInput(overrides: Partial<PackEntryInput> = {}): PackEntryInput {
  return {
    body: '**Was**\nSigned out after a restart.\n\n**Now**\nStays signed in.\n\n**Example**\nana@acme.test reopens the browser.\n\n**Check**\n- Stays signed in (criterion 1).\n\n**Where to see it**\n1. Sign in, close the browser, open it again.',
    questions: [],
    evidenceOnly: false,
    ...overrides,
  }
}

/** The material of a part with no issues. */
export function aPackMaterial(overrides: Partial<PackMaterial> = {}): PackMaterial {
  return {
    issues: [],
    runbook: null,
    ...overrides,
  }
}

/** What one issue's entry is written from: nothing but its title, and still to write. */
export function aPackIssueMaterial(overrides: Partial<PackIssueMaterial> = {}): PackIssueMaterial {
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    type: anIssueType(),
    summary: null,
    description: null,
    acceptanceCriteria: [],
    comments: [],
    parent: null,
    tasks: [],
    specs: [],
    files: [],
    needs: [],
    verdicts: [],
    stackName: 'Backend',
    materialVersion: 'mv1',
    write: true,
    noScreen: false,
    ...overrides,
  }
}

/** A part's prompt, cut to its first line. */
export function aPackPrompt(overrides: Partial<PackPrompt> = {}): PackPrompt {
  return {
    text: '# Backend 2.4 — No area',
    ...overrides,
  }
}

/** The note of "No area", cleared. */
export function aPackNoteInput(overrides: Partial<PackNoteInput> = {}): PackNoteInput {
  return {
    part: 1,
    ...overrides,
  }
}

/** Every part's missing or marked entries. */
export function aPackWriteInput(overrides: Partial<PackWriteInput> = {}): PackWriteInput {
  return {
    ...overrides,
  }
}

/** What a write request answers when nothing is missing or marked. */
export function aPackWriteResult(overrides: Partial<PackWriteResult> = {}): PackWriteResult {
  return {
    parts: [],
    ...overrides,
  }
}

/* ------------------------------------------------- runbooks and runbook runs (045) ---- */

/** The check line of {@link aPackEntry}. */
export function aCarriedCheck(overrides: Partial<CarriedCheck> = {}): CarriedCheck {
  return {
    issueKey: 'ACME-1',
    checkId: 'df393ac7efff68c1',
    checkText: 'Stays signed in (criterion 1).',
    ...overrides,
  }
}

/** An issue carried as a whole. */
export function aCarriedCheckInput(overrides: Partial<CarriedCheckInput> = {}): CarriedCheckInput {
  return {
    issueKey: 'ACME-1',
    ...overrides,
  }
}

/** "No area", with a runbook and nothing in it. */
export function aRunbookSummary(overrides: Partial<RunbookSummary> = {}): RunbookSummary {
  return {
    areaId: null,
    areaName: null,
    testCount: 0,
    lastRunAt: null,
    ...overrides,
  }
}

/** An area with no runbook yet: no notes and no tests. */
export function aRunbook(overrides: Partial<Runbook> = {}): Runbook {
  return {
    areaId: null,
    areaName: null,
    notes: null,
    tests: [],
    ...overrides,
  }
}

/** Notes a person wrote. */
export function aRunbookNotes(overrides: Partial<RunbookNotes> = {}): RunbookNotes {
  return {
    revisionId: 'rv2',
    body: 'Sign in with the seeded account.',
    writtenBy: aUserRef(),
    writtenAt: AT,
    byAssistant: false,
    ...overrides,
  }
}

/** A test an assistant wrote, carrying one check and never run. */
export function aRunbookTest(overrides: Partial<RunbookTest> = {}): RunbookTest {
  return {
    id: 'rt1',
    key: 'T1',
    revisionId: 'rv1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [aCarriedCheck()],
    caseKeys: [],
    stackId: null,
    everyRun: false,
    retired: false,
    writtenBy: aUserRef(),
    writtenAt: AT,
    byAssistant: true,
    changedSinceYourRun: false,
    lastResult: null,
    ...overrides,
  }
}

/** A first save of the notes: no `replaces`. */
export function aRunbookNotesInput(overrides: Partial<RunbookNotesInput> = {}): RunbookNotesInput {
  return {
    body: 'Sign in with the seeded account.',
    ...overrides,
  }
}

/** A new test carrying nothing. */
export function aRunbookTestInput(overrides: Partial<RunbookTestInput> = {}): RunbookTestInput {
  return {
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    ...overrides,
  }
}

/** One earlier text of a test. */
export function aRunbookRevision(overrides: Partial<RunbookRevision> = {}): RunbookRevision {
  return {
    id: 'rv1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [aCarriedCheck()],
    writtenBy: aUserRef(),
    writtenAt: AT,
    byAssistant: true,
    ...overrides,
  }
}

/** A start of "No area", part 1. */
export function aRunStart(overrides: Partial<RunStart> = {}): RunStart {
  return {
    part: 1,
    build: '2.4.0+118',
    environment: 'staging',
    ...overrides,
  }
}

/** Run 1 of "No area", still running. */
export function aRunSummary(overrides: Partial<RunSummary> = {}): RunSummary {
  return {
    id: 'rr1',
    number: 1,
    areaId: null,
    part: 1,
    status: 'RUNNING',
    startedBy: aUserRef(),
    assistant: null,
    build: '2.4.0+118',
    environment: 'staging',
    startedAt: AT,
    finishedAt: null,
    ...overrides,
  }
}

/** {@link aRunSummary} with nothing reported. */
export function aRunbookRun(overrides: Partial<RunbookRun> = {}): RunbookRun {
  return {
    ...aRunSummary(),
    releaseId: 'rel1',
    results: [],
    issues: [],
    assumptions: [],
    deviations: [],
    leftBehind: null,
    findings: [],
    ...overrides,
  }
}

/** A pass seen on screen. */
export function aRunResultInput(overrides: Partial<RunResultInput> = {}): RunResultInput {
  return {
    outcome: 'PASSED',
    checked: 'SCREEN',
    observed: 'Still signed in after reopening the browser.',
    ...overrides,
  }
}

/** A pass seen on screen, with no file. */
export function aRunResult(overrides: Partial<RunResult> = {}): RunResult {
  return {
    testId: 'rt1',
    key: 'T1',
    title: 'Stays signed in after a restart',
    revisionId: 'rv1',
    outcome: 'PASSED',
    checked: 'SCREEN',
    observed: 'Still signed in after reopening the browser.',
    attachments: [],
    recordedAt: AT,
    carries: [aCarriedCheck()],
    ...overrides,
  }
}

/** A finish on the results alone. */
export function aRunFinish(overrides: Partial<RunFinish> = {}): RunFinish {
  return { ...overrides }
}

/** An issue named and nothing said about it. */
export function aRunFinishIssue(overrides: Partial<RunFinishIssue> = {}): RunFinishIssue {
  return {
    key: 'ACME-1',
    ...overrides,
  }
}

/** An assumption the tester did not answer. */
export function aRunFinishAssumption(overrides: Partial<RunFinishAssumption> = {}): RunFinishAssumption {
  return {
    question: 'How long is a session kept?',
    assumed: 'Thirty days.',
    ...overrides,
  }
}

/** One step done differently. */
export function aRunDeviation(overrides: Partial<RunDeviation> = {}): RunDeviation {
  return {
    what: 'Signed in as an administrator.',
    why: 'The tester account was locked.',
    ...overrides,
  }
}

/** A pass the run recorded. */
export function aRunIssue(overrides: Partial<RunIssue> = {}): RunIssue {
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    result: 'PASS',
    checked: 'SCREEN',
    note: null,
    notRun: [],
    waiting: null,
    recorded: true,
    resolved: false,
    ...overrides,
  }
}

/** Run 1 passed the issue and nothing waits. */
export function aRunMark(overrides: Partial<RunMark> = {}): RunMark {
  return {
    runId: 'rr1',
    number: 1,
    result: 'PASS',
    checked: 'SCREEN',
    waiting: null,
    failedRun: null,
    ...overrides,
  }
}

/** Run 1. */
export function aRunRef(overrides: Partial<RunRef> = {}): RunRef {
  return {
    runId: 'rr1',
    number: 1,
    ...overrides,
  }
}

/** An unconfirmed assumption of no one issue. */
export function aRunAssumption(overrides: Partial<RunAssumption> = {}): RunAssumption {
  return {
    id: 'as1',
    issueKey: null,
    question: 'How long is a session kept?',
    assumed: 'Thirty days.',
    answer: null,
    confirmedBy: null,
    confirmedAt: null,
    correction: null,
    ...overrides,
  }
}

/** A confirmation as the assumption stands. */
export function aRunAssumptionInput(overrides: Partial<RunAssumptionInput> = {}): RunAssumptionInput {
  return { ...overrides }
}

/** The check line of the entry, carried by no test. */
export function aPackCheck(overrides: Partial<PackCheck> = {}): PackCheck {
  return {
    checkId: 'df393ac7efff68c1',
    text: 'Stays signed in (criterion 1).',
    tests: [],
    ...overrides,
  }
}

/** A test that carries a check and has not run in this release. */
export function aPackCheckTest(overrides: Partial<PackCheckTest> = {}): PackCheckTest {
  return {
    testId: 'rt1',
    key: 'T1',
    title: 'Stays signed in after a restart',
    outcome: null,
    runId: null,
    runNumber: null,
    ...overrides,
  }
}

/** A runbook with no notes and no tests. */
export function aRunbookExcerpt(overrides: Partial<RunbookExcerpt> = {}): RunbookExcerpt {
  return {
    notes: null,
    tests: [],
    ...overrides,
  }
}

/** A test as the writing of entries reads it. */
export function aRunbookExcerptTest(overrides: Partial<RunbookExcerptTest> = {}): RunbookExcerptTest {
  return {
    key: 'T1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [aCarriedCheck()],
    ...overrides,
  }
}

/** What run 1 saw of the issue: one pass. */
export function aRunEvidence(overrides: Partial<RunEvidence> = {}): RunEvidence {
  return {
    runId: 'rr1',
    number: 1,
    results: [aRunResult()],
    ...overrides,
  }
}

// --- story refinement (plan 048) ---

/** An issue nobody has refined yet: refinable, no round, nothing waiting. */
export function aRefinement(overrides: Partial<Refinement> = {}): Refinement {
  return {
    refinable: true,
    blockedBy: null,
    latest: null,
    waiting: [],
    acceptedCount: 0,
    rejectedCount: 0,
    rejected: [],
    ...overrides,
  }
}

/** A first round with no summary and no question, filed by a signed-in person. */
export function aRefinementRound(overrides: Partial<RefinementRound> = {}): RefinementRound {
  return {
    proposalId: 'rp1',
    round: 1,
    summary: null,
    questions: [],
    createdAt: AT,
    createdBy: aUserRef(),
    byAssistant: false,
    ...overrides,
  }
}

/** A waiting proposed criterion. */
export function aRefinementItem(overrides: Partial<RefinementItem> = {}): RefinementItem {
  return {
    id: 'ri1',
    kind: 'CRITERION',
    title: 'A signed-out session cannot be reused',
    description: null,
    type: null,
    stack: null,
    criteria: [],
    needs: [],
    ...overrides,
  }
}

/** A need of another proposed issue. */
export function aRefinementNeed(overrides: Partial<RefinementNeed> = {}): RefinementNeed {
  return {
    itemId: 'ri2',
    issueKey: null,
    title: 'Add the sign-out endpoint',
    ...overrides,
  }
}

/** A filing that proposes nothing. */
export function aRefinementInput(overrides: Partial<RefinementInput> = {}): RefinementInput {
  return {
    ...overrides,
  }
}

/** A proposed issue with its two required members. */
export function aRefinementIssueInput(overrides: Partial<RefinementIssueInput> = {}): RefinementIssueInput {
  return {
    typeName: 'Sub-task',
    title: 'Add the sign-out endpoint',
    ...overrides,
  }
}

/** What a filing that stored nothing answers. */
export function aRefinementOutcome(overrides: Partial<RefinementOutcome> = {}): RefinementOutcome {
  return {
    proposalId: null,
    round: null,
    items: [],
    ...overrides,
  }
}

/** A criterion that was stored. */
export function aRefinementOutcomeItem(overrides: Partial<RefinementOutcomeItem> = {}): RefinementOutcomeItem {
  return {
    kind: 'CRITERION',
    title: 'A signed-out session cannot be reused',
    added: true,
    skipped: null,
    ...overrides,
  }
}

/** One item accepted as proposed. */
export function aRefinementAcceptInput(overrides: Partial<RefinementAcceptInput> = {}): RefinementAcceptInput {
  return {
    items: [aRefinementAcceptItem()],
    ...overrides,
  }
}

/** Accepted as proposed: every other member is left out. */
export function aRefinementAcceptItem(overrides: Partial<RefinementAcceptItem> = {}): RefinementAcceptItem {
  return {
    itemId: 'ri1',
    ...overrides,
  }
}

/** A need of another proposed issue, as an accept keeps it. */
export function aRefinementNeedInput(overrides: Partial<RefinementNeedInput> = {}): RefinementNeedInput {
  return {
    itemId: 'ri2',
    ...overrides,
  }
}

/** An accept that added and created nothing: the items were accepted before. */
export function aRefinementAcceptResult(overrides: Partial<RefinementAcceptResult> = {}): RefinementAcceptResult {
  return {
    refinement: aRefinement(),
    created: [],
    criteriaAdded: 0,
    ...overrides,
  }
}

/** The issue one accepted item became. */
export function aRefinementCreated(overrides: Partial<RefinementCreated> = {}): RefinementCreated {
  return {
    itemId: 'ri2',
    key: 'ACME-3',
    ...overrides,
  }
}

/** One item rejected. */
export function aRefinementRejectInput(overrides: Partial<RefinementRejectInput> = {}): RefinementRejectInput {
  return {
    itemIds: ['ri1'],
    ...overrides,
  }
}

/** A story with nothing but its title, in a project with no active stack. */
export function aRefinementMaterial(overrides: Partial<RefinementMaterial> = {}): RefinementMaterial {
  return {
    key: 'ACME-1',
    title: 'Keep me signed in',
    typeName: 'Story',
    level: 'STORY',
    description: null,
    criteria: [],
    comments: [],
    parent: null,
    children: [],
    allowedTypes: [],
    stacks: [],
    pages: [],
    accepted: [],
    rejected: [],
    waiting: [],
    ...overrides,
  }
}

/** One comment of the refined issue. */
export function aRefinementMaterialComment(
  overrides: Partial<RefinementMaterialComment> = {},
): RefinementMaterialComment {
  return {
    author: aUserRef(),
    at: AT,
    body: 'Sign-out must end every session.',
    ...overrides,
  }
}

/** The epic of a refined story. */
export function aRefinementMaterialParent(
  overrides: Partial<RefinementMaterialParent> = {},
): RefinementMaterialParent {
  return {
    key: 'ACME-9',
    title: 'Accounts',
    description: null,
    ...overrides,
  }
}

/** An existing child with no stack. */
export function aRefinementMaterialChild(overrides: Partial<RefinementMaterialChild> = {}): RefinementMaterialChild {
  return {
    key: 'ACME-2',
    title: 'Add the sign-out button',
    typeName: 'Sub-task',
    stackName: null,
    status: 'To do',
    ...overrides,
  }
}

/** What a story breaks into. */
export function aRefinementAllowedType(overrides: Partial<RefinementAllowedType> = {}): RefinementAllowedType {
  return {
    name: 'Sub-task',
    needsStack: true,
    ...overrides,
  }
}

/** A linked documentation page. */
export function aRefinementMaterialPage(overrides: Partial<RefinementMaterialPage> = {}): RefinementMaterialPage {
  return {
    id: 'dp1',
    title: 'Sessions',
    ...overrides,
  }
}

/** Asking with no note. */
export function aRefinementRequestInput(overrides: Partial<RefinementRequestInput> = {}): RefinementRequestInput {
  return {
    ...overrides,
  }
}

/** The stored job. */
export function aRefinementRequest(overrides: Partial<RefinementRequest> = {}): RefinementRequest {
  return {
    jobId: 'aj1',
    ...overrides,
  }
}

/* ----------------------------------------------------------- findings (046) ---- */

/** A finding as a row names it: a bug still to verify. */
export function aFindingMark(overrides: Partial<FindingMark> = {}): FindingMark {
  return {
    id: 'fn1',
    number: 1,
    releaseId: 'rel1',
    title: 'Session survives sign-out',
    kind: 'BUG',
    status: 'OPEN',
    issueKey: null,
    ...overrides,
  }
}

/** {@link aFindingMark} as a list shows it: only a title, so not complete. Environment and build come
 * from the run. */
export function aFindingSummary(overrides: Partial<FindingSummary> = {}): FindingSummary {
  return {
    ...aFindingMark(),
    severity: 'MEDIUM',
    missing: ['STEPS', 'ACTUAL', 'ACCOUNT', 'EVIDENCE', 'EXPECTED', 'DECIDED_BY'],
    outcome: null,
    closeReason: null,
    foundInKey: null,
    stackId: null,
    areaId: null,
    areaName: null,
    owner: aUserRef(),
    runId: 'rr1',
    runNumber: 1,
    stackName: 'Backend',
    version: '2.4',
    createdAt: AT,
    byAssistant: false,
    ...overrides,
  }
}

/** {@link aFindingSummary} opened: no other part of the report, no file and no note. */
export function aFinding(overrides: Partial<Finding> = {}): Finding {
  return {
    ...aFindingSummary(),
    steps: null,
    expected: null,
    decidedBy: null,
    actual: null,
    environment: 'staging',
    build: '2.4.0+118',
    account: null,
    noFileReason: null,
    testId: null,
    testKey: null,
    stillFails: false,
    sameAsKey: null,
    attachments: [],
    notes: [],
    createdBy: aUserRef(),
    verifiedBy: null,
    verifiedAt: null,
    ruledBy: null,
    ruledAt: null,
    closedBy: null,
    closedAt: null,
    closeNote: null,
    duplicateOf: null,
    returnable: false,
    rowVersion: 1,
    ...overrides,
  }
}

/** The least a report holds: its title and kind. */
export function aFindingReport(overrides: Partial<FindingReport> = {}): FindingReport {
  return {
    title: 'Session survives sign-out',
    kind: 'BUG',
    ...overrides,
  }
}

/** {@link aFindingReport} to record against a run. */
export function aFindingInput(overrides: Partial<FindingInput> = {}): FindingInput {
  return {
    ...aFindingReport(),
    runId: 'rr1',
    ...overrides,
  }
}

/** {@link aFindingReport} replacing the report as first read. */
export function aFindingUpdate(overrides: Partial<FindingUpdate> = {}): FindingUpdate {
  return {
    ...aFindingReport(),
    rowVersion: 1,
    ...overrides,
  }
}

/** A note a person added, naming no later run. */
export function aFindingNote(overrides: Partial<FindingNote> = {}): FindingNote {
  return {
    id: 'fnn1',
    body: 'Seen again.',
    runId: null,
    runNumber: null,
    createdBy: aUserRef(),
    createdAt: AT,
    byAssistant: false,
    ...overrides,
  }
}

/** A note to add. */
export function aFindingNoteInput(overrides: Partial<FindingNoteInput> = {}): FindingNoteInput {
  return {
    body: 'Seen again.',
    ...overrides,
  }
}

/** Leaves the finding with no owner. */
export function aFindingAssign(overrides: Partial<FindingAssign> = {}): FindingAssign {
  return {
    rowVersion: 1,
    ...overrides,
  }
}

/** Logged as a new bug, taking the finding's title and severity. */
export function aFindingLog(overrides: Partial<FindingLog> = {}): FindingLog {
  return {
    rowVersion: 1,
    outcome: 'NEW_BUG',
    ...overrides,
  }
}

/** Closed as not a bug, with the reason. */
export function aFindingClosure(overrides: Partial<FindingClosure> = {}): FindingClosure {
  return {
    rowVersion: 1,
    reason: 'NOT_A_BUG',
    note: 'Works as written.',
    ...overrides,
  }
}

/** An open issue with a word of the finding's title. */
export function aSimilarIssue(overrides: Partial<SimilarIssue> = {}): SimilarIssue {
  return {
    key: 'ACME-124',
    title: 'Sign-out clears the session',
    statusName: 'To do',
    reason: 'TITLE',
    ...overrides,
  }
}

/** Nothing looks like the finding. */
export function aSimilarToFinding(overrides: Partial<SimilarToFinding> = {}): SimilarToFinding {
  return {
    issues: [],
    findings: [],
    ...overrides,
  }
}

/** An empty page of findings. */
export function aFindingSummaryPage(overrides: Partial<FindingSummaryPage> = {}): FindingSummaryPage {
  return {
    items: [],
    page: 0,
    size: 50,
    total: 0,
    ...overrides,
  }
}

/* ------------------------------------------------------------- home (049) ---- */

/** A person did it. */
export function aHomeActor(overrides: Partial<HomeActor> = {}): HomeActor {
  return {
    kind: 'PERSON',
    user: aUserRef(),
    ...overrides,
  }
}

/** A failed issue that waits on the reader. */
export function aNeedsYouItem(overrides: Partial<NeedsYouItem> = {}): NeedsYouItem {
  return {
    kind: 'VERDICT_FAILED',
    owner: 'YOU',
    projectId: 'p1',
    projectKey: 'PRJ',
    count: 1,
    since: AT,
    title: 'Sign-out clears the session',
    issueKey: 'PRJ-1',
    releaseId: 'rel1',
    runId: null,
    findingId: null,
    reviewId: null,
    waitingReason: null,
    ...overrides,
  }
}

/** Nothing waits. */
export function aNeedsYou(overrides: Partial<NeedsYou> = {}): NeedsYou {
  return {
    items: [],
    total: 0,
    ...overrides,
  }
}

/** An issue being worked, with no plain summary. */
export function aHomeIssue(overrides: Partial<HomeIssue> = {}): HomeIssue {
  return {
    issueKey: 'PRJ-1',
    title: 'Sign-out clears the session',
    summary: null,
    projectId: 'p1',
    projectKey: 'PRJ',
    role: 'WORKING',
    assignee: aUserRef(),
    blocked: false,
    ...overrides,
  }
}

/** A cut release with one issue still to test. */
export function aHomeRelease(overrides: Partial<HomeRelease> = {}): HomeRelease {
  return {
    releaseId: 'rel1',
    projectId: 'p1',
    projectKey: 'PRJ',
    stackName: 'Web',
    version: '2.4',
    passed: 0,
    failed: 0,
    toTest: 1,
    inProduction: false,
    ...overrides,
  }
}

/** A runbook run that is running. */
export function aHomeRun(overrides: Partial<HomeRun> = {}): HomeRun {
  return {
    runId: 'rr1',
    releaseId: 'rel1',
    projectKey: 'PRJ',
    areaName: 'Sign-in',
    part: 1,
    startedBy: aUserRef(),
    startedAt: AT,
    ...overrides,
  }
}

/** An issue a person finished, with no change by AI. */
export function aDoneItem(overrides: Partial<DoneItem> = {}): DoneItem {
  return {
    kind: 'ISSUE_DONE',
    projectId: 'p1',
    projectKey: 'PRJ',
    at: AT,
    by: aHomeActor(),
    title: 'Sign-out clears the session',
    issueKey: 'PRJ-1',
    releaseId: null,
    runId: null,
    testRunId: null,
    findingId: null,
    withAi: false,
    ...overrides,
  }
}

/** One finished AI job. */
export function anAiWorkDone(overrides: Partial<AiWorkDone> = {}): AiWorkDone {
  return {
    projectId: 'p1',
    projectKey: 'PRJ',
    jobKind: 'story.refine',
    count: 1,
    ...overrides,
  }
}

/** A digest of one day, written by the server agent. */
export function aDigest(overrides: Partial<Digest> = {}): Digest {
  return {
    projectId: 'p1',
    projectKey: 'PRJ',
    body: 'PRJ-1 was finished by A. Person.',
    periodFrom: '2025-12-31T00:00:00Z',
    periodTo: AT,
    writtenAt: AT,
    payer: 'SERVER_AGENT',
    writtenBy: aUserRef(),
    ...overrides,
  }
}

/** What the digest job writes. */
export function aDigestInput(overrides: Partial<DigestInput> = {}): DigestInput {
  return {
    body: 'PRJ-1 was finished by A. Person.',
    periodFrom: '2025-12-31T00:00:00Z',
    periodTo: AT,
    ...overrides,
  }
}

/** An empty request: the last 7 days. */
export function aDigestRequestInput(overrides: Partial<DigestRequestInput> = {}): DigestRequestInput {
  return {
    ...overrides,
  }
}

/** Nothing in progress, nothing done in the last 7 days, no digest. */
export function aHomeActivity(overrides: Partial<HomeActivity> = {}): HomeActivity {
  return {
    from: '2025-12-26T00:00:00Z',
    to: AT,
    issues: [],
    issuesTotal: 0,
    releases: [],
    runs: [],
    aiQueued: 0,
    aiRunning: 0,
    done: [],
    doneTotal: 0,
    aiWork: [],
    digests: [],
    ...overrides,
  }
}

/** No change, so no percent: null, which is not 0. */
export function aChangeCounts(overrides: Partial<ChangeCounts> = {}): ChangeCounts {
  return {
    ai: 0,
    people: 0,
    automatic: 0,
    percent: null,
    ...overrides,
  }
}

/** One week with no change. */
export function aShareWeek(overrides: Partial<ShareWeek> = {}): ShareWeek {
  return {
    weekStart: '2025-12-29',
    counts: aChangeCounts(),
    ...overrides,
  }
}

/** The 12 weeks the contract serves, oldest first. */
function twelveShareWeeks(): ShareWeek[] {
  return Array.from({ length: 12 }, (_, index) =>
    aShareWeek({
      weekStart: new Date(Date.UTC(2025, 11, 29 - (11 - index) * 7)).toISOString().slice(0, 10),
    }),
  )
}

/** Day 1 of measuring. */
export function aBaseline(overrides: Partial<Baseline> = {}): Baseline {
  return {
    day: 1,
    counts: null,
    ...overrides,
  }
}

/** A project with no change yet. */
export function aProjectAiShare(overrides: Partial<ProjectAiShare> = {}): ProjectAiShare {
  return {
    projectId: 'p1',
    projectKey: 'PRJ',
    last30Days: aChangeCounts(),
    weeks: twelveShareWeeks(),
    baseline: aBaseline(),
    ...overrides,
  }
}

/** No change in any project, and no project row. */
export function anAiShare(overrides: Partial<AiShare> = {}): AiShare {
  return {
    last30Days: aChangeCounts(),
    weeks: twelveShareWeeks(),
    projects: [],
    ...overrides,
  }
}

/* ------------------------------------- sprint and testing workspace (051) ---- */

/** A failed issue that waits on the reader, as Today reads it: no cases to run. */
export function aTodayItem(overrides: Partial<TodayItem> = {}): TodayItem {
  return {
    ...aNeedsYouItem(),
    kind: 'VERDICT_FAILED',
    tier: 2,
    stackName: 'Web',
    releaseVersion: '1.0',
    targetDate: null,
    casesToRun: null,
    estimatedSec: null,
    testRunId: null,
    ...overrides,
  }
}

/** Nothing is next. */
export function aToday(overrides: Partial<Today> = {}): Today {
  return {
    nextUp: null,
    yours: [],
    open: [],
    yoursTotal: 0,
    openTotal: 0,
    ...overrides,
  }
}

/** A linked case with no result for the release: the result members are null together. */
export function aProofCase(overrides: Partial<ProofCase> = {}): ProofCase {
  return {
    caseId: 'c1',
    caseKey: 'TC-1',
    title: 'A case',
    lifecycleStatus: 'APPROVED',
    outcome: 'NOT_RUN',
    runId: null,
    runKey: null,
    executionId: null,
    build: null,
    executedBy: null,
    executedAt: null,
    estimatedDurationSec: null,
    ...overrides,
  }
}

/** A counted issue with no linked case. */
export function aProofIssue(overrides: Partial<ProofIssue> = {}): ProofIssue {
  return {
    key: 'PRJ-1',
    title: 'Sign-out clears the session',
    typeName: 'Story',
    statusName: 'To do',
    statusRole: null,
    assignee: null,
    blocked: false,
    releaseState: 'TARGETING',
    proof: 'NO_CASES',
    cases: [],
    openRun: null,
    ...overrides,
  }
}

export function aProofTotals(overrides: Partial<ProofTotals> = {}): ProofTotals {
  return {
    issues: 0,
    built: 0,
    proven: 0,
    failing: 0,
    toTest: 0,
    noCases: 0,
    blocked: 0,
    cases: { total: 0, passed: 0, failed: 0, blockedOrSkipped: 0, notRun: 0, stale: 0 },
    ...overrides,
  }
}

/** An open release with no counted issue, so not tested. */
export function aReleaseProof(overrides: Partial<ReleaseProof> = {}): ReleaseProof {
  return {
    releaseId: 'rel1',
    projectId: 'p1',
    stackId: 'st1',
    stackName: 'Web',
    version: '1.0',
    status: 'OPEN',
    targetDate: null,
    openedAt: AT,
    verdict: 'NOT_TESTED',
    totals: aProofTotals(),
    issues: [],
    ...overrides,
  }
}

/** An issue targeted at the release. */
export function aReleaseChange(overrides: Partial<ReleaseChange> = {}): ReleaseChange {
  return {
    kind: 'ISSUE_ADDED',
    at: AT,
    by: aHomeActor(),
    issueKey: 'PRJ-1',
    caseKey: null,
    title: 'Sign-out clears the session',
    ...overrides,
  }
}

/** Nothing changed since the previous working day. */
export function aReleaseChanges(overrides: Partial<ReleaseChanges> = {}): ReleaseChanges {
  return {
    from: '2025-12-31T00:00:00Z',
    to: AT,
    items: [],
    total: 0,
    ...overrides,
  }
}
