/**
 * Complete bodies, shaped like the ones the server sends, for every resource `packages/` doubles.
 *
 * ## Why this exists at all
 *
 * §203 installed `contractExchange.ts` and **118 of this tree's 241 tests went red** — every one of
 * them serving a hand-written object literal that stood in for a response and was missing something
 * the contract requires, or carrying something it does not declare. Repairing them one literal at a
 * time would have produced the same population again the next slice, because the reason they were
 * incomplete is that writing a whole resource by hand is tedious and a test only ever reads three
 * fields of it.
 *
 * So a factory per resource, complete by construction, `Partial<T>` in and `T` out. A test names the
 * two or three fields its assertion turns on and inherits a body the server could actually send. Same
 * answer `frontend/src/test/fixtures.ts` reached after §197, and the same reasoning; the two are not
 * shared for the reason `contractBodies.ts`'s shared region records.
 *
 * ## Declared, never cast — §196's rule, one stack over
 *
 * Each factory's return type is the generated contract type, so a field the contract removes is a
 * **compile** error here rather than a runtime report from the seam. That is deliberate redundancy:
 * the compiler catches the shape, the seam catches the values (an enum member that is not one, a null
 * in a field the server always fills), and neither sees what the other does.
 *
 * ## The defaults are the server's answer for an *empty* resource, not a rich one
 *
 * Arrays are empty, nullable scalars are null, counts are zero. A fixture that shipped a populated
 * `healthSignals` by default would make every test that never mentions health assert against a case
 * that has some — which is how a fixture stops standing for the common case and starts standing for
 * one somebody once needed.
 */
import type { components } from '../schema.js';

type Schemas = components['schemas'];

/**
 * The ids these fixtures use, in one place, because three test files asserting on `'p-1'` and a
 * fourth on `'proj-1'` is how a shared factory stops being usable from the fourth.
 *
 * Deliberately not UUIDs even though the contract says `format: uuid` — `contractBodies.ts` records
 * why it does not check that format, and the short form is what makes a test readable.
 */
export const IDS = {
  project: 'p-1',
  user: 'u-1',
  suite: 's-1',
  case: 'c-1',
  run: 'r-1',
  plan: 'tp-1',
  page: 'dp-1',
  artifact: 'af-1',
  release: 'rl-1',
  stack: 'st-1',
  importRun: 'ir-1',
  period: 'tsp-1',
  timeEntry: 'te-1',
  allocation: 'al-1',
  absence: 'ab-1',
  skill: 'sk-1',
  client: 'cl-1',
  clientContact: 'cc-1',
  rateCard: 'rc-1',
  rateCardEntry: 'rce-1',
  invoice: 'inv-1',
  expense: 'ex-1',
} as const;

/** A fixed instant, so nothing here depends on when the suite runs. */
export const NOW = '2026-08-08T09:00:00Z';

export function userRef(overrides: Partial<Schemas['UserRef']> = {}): Schemas['UserRef'] {
  return { id: IDS.user, displayName: 'Ana Engineer', email: 'ana@acme.test', ...overrides };
}

export function currentUser(overrides: Partial<Schemas['CurrentUser']> = {}): Schemas['CurrentUser'] {
  return {
    id: IDS.user,
    displayName: 'Ana Engineer',
    email: 'ana@acme.test',
    isSystemAdmin: false,
    hasPassword: true,
    teams: [],
    ...overrides,
  };
}

export function role(overrides: Partial<Schemas['Role']> = {}): Schemas['Role'] {
  return {
    id: 'role-1',
    name: 'Member',
    scope: 'PROJECT',
    builtIn: true,
    assignable: true,
    description: 'Does the everyday work on a project.',
    permissions: ['project:read', 'case:create', 'project:contribute'],
    ...overrides,
  };
}

export function roleAssignmentChange(
  overrides: Partial<Schemas['RoleAssignmentChange']> = {},
): Schemas['RoleAssignmentChange'] {
  return { roleId: 'role-1', ...overrides };
}

export function projectInvitationInput(
  overrides: Partial<Schemas['ProjectInvitationInput']> = {},
): Schemas['ProjectInvitationInput'] {
  return { email: 'dana@acme.test', displayName: 'Dana', ...overrides };
}

/** A person just invited onto a project: a Member grant and an `INVITED` membership. */
export function projectInvitation(
  overrides: Partial<Schemas['ProjectInvitation']> = {},
): Schemas['ProjectInvitation'] {
  return {
    id: 'ra-1',
    role: role(),
    user: userRef(),
    team: null,
    projectId: IDS.project,
    projectName: 'Online Banking',
    grantedAt: '2026-01-01T00:00:00Z',
    grantedBy: null,
    status: 'INVITED',
    ...overrides,
  };
}

export function ciCredentialInput(
  overrides: Partial<Schemas['CiCredentialInput']> = {},
): Schemas['CiCredentialInput'] {
  return { name: 'pipeline', ...overrides };
}

/** A live credential that never expires. Its role is always `Automation Service`. */
export function ciCredential(
  overrides: Partial<Schemas['CiCredential']> = {},
): Schemas['CiCredential'] {
  return {
    id: 'tok-1',
    name: 'pipeline',
    tokenPrefix: 'tcms_0000000',
    ownerId: IDS.user,
    roleId: 'role-automation',
    roleName: 'Automation Service',
    projectId: IDS.project,
    expiresAt: null,
    lastUsedAt: null,
    revokedAt: null,
    createdAt: '2026-01-01T00:00:00Z',
    ...overrides,
  };
}

export function issuedCiCredential(
  overrides: Partial<Schemas['IssuedCiCredential']> = {},
): Schemas['IssuedCiCredential'] {
  return { ...ciCredential(), secret: 'tcms_0000000-not-a-real-secret', ...overrides };
}

export function project(overrides: Partial<Schemas['Project']> = {}): Schemas['Project'] {
  return {
    id: IDS.project,
    key: 'OLB',
    name: 'Online Banking',
    archived: false,
    caseCount: 3,
    myRole: 'Member',
    color: 'project-1',
    ...overrides,
  };
}

export function allModules(overrides: Partial<Schemas['CompanyModules']> = {}): Schemas['CompanyModules'] {
  return { time: true, staffing: true, clients: true, billing: true, ...overrides };
}

export function permissions(
  keys: readonly string[],
  qualifiers: Readonly<Record<string, 'ALL' | 'OWN' | 'PLAN_SCOPE'>> = {},
  projectId: string | null = IDS.project,
): Schemas['EffectivePermissions'] {
  return {
    projectId,
    permissions: keys.map((key) => ({
      key: key as Schemas['EffectivePermissions']['permissions'][number]['key'],
      qualifier: qualifiers[key] ?? 'ALL',
    })),
    modules: allModules(),
  };
}

export function caseSummary(overrides: Partial<Schemas['TestCaseSummary']> = {}): Schemas['TestCaseSummary'] {
  return {
    id: IDS.case,
    key: 'TC-42',
    keySeq: 42,
    title: 'Login works',
    suiteId: IDS.suite,
    suiteName: 'Smoke',
    priority: 'HIGH',
    lifecycleStatus: 'DRAFT',
    automationStatus: 'MANUAL',
    stepFormat: 'STRUCTURED',
    owner: null,
    createdBy: null,
    features: [],
    tags: [],
    healthSignals: [],
    lastResult: null,
    updatedAt: NOW,
    ...overrides,
  };
}

export function caseDetail(overrides: Partial<Schemas['TestCase']> = {}): Schemas['TestCase'] {
  return {
    ...caseSummary(),
    severity: 'MEDIUM',
    description: null,
    objective: null,
    expectedOutcome: null,
    estimatedDurationSec: null,
    automationKey: null,
    automationTags: [],
    notAutomatableReason: null,
    gherkinSource: null,
    importedFrom: null,
    classificationValueIds: [],
    steps: [],
    preconditions: [],
    postconditions: [],
    declinedPreconditions: [],
    declinedPostconditions: [],
    relatedDocuments: [],
    attachments: [],
    flake: null,
    currentVersionNo: 1,
    lockVersion: 1,
    ...overrides,
  };
}

export function step(overrides: Partial<Schemas['TestStep']> = {}): Schemas['TestStep'] {
  return {
    id: 'st-1',
    position: 1,
    keyword: null,
    action: 'Sign in',
    testData: null,
    expectedResult: 'The dashboard renders.',
    docString: null,
    dataTable: null,
    ...overrides,
  };
}

export function condition(overrides: Partial<Schemas['CaseConditionRef']> = {}): Schemas['CaseConditionRef'] {
  return {
    id: 'sc-1',
    position: 1,
    conditionId: null,
    title: 'The ledger is seeded',
    body: [],
    inline: true,
    inherited: false,
    inheritedFrom: null,
    // B10 — how many cases decline this attachment. Zero is a case's own condition and an
    // inherited row; the number that matters before a detach is on the SUITE's copy.
    declineCount: 0,
    ...overrides,
  };
}

export function suite(overrides: Partial<Schemas['Suite']> = {}): Schemas['Suite'] {
  return {
    id: IDS.suite,
    key: 'TS-1',
    name: 'Smoke',
    caseCount: 4,
    filedCount: 4,
    addedCount: 0,
    taggedCount: 0,
    tagRules: [],
    caseIds: [],
    lifecycleStatus: 'DRAFT',
    preconditions: [],
    postconditions: [],
    lockVersion: 1,
    ...overrides,
  };
}

export function configuration(
  overrides: Partial<Schemas['Configuration']> = {},
): Schemas['Configuration'] {
  return { id: 'cfg-1', name: 'Default', isDefault: true, attributes: {}, ...overrides };
}

export function counts(overrides: Partial<Schemas['ResultCounts']> = {}): Schemas['ResultCounts'] {
  return { passed: 0, failed: 0, blocked: 0, skipped: 0, notRun: 0, total: 0, ...overrides };
}

export function run(overrides: Partial<Schemas['TestRun']> = {}): Schemas['TestRun'] {
  return {
    id: IDS.run,
    key: 'RUN-1',
    name: 'Nightly',
    planId: null,
    planKey: null,
    configuration: configuration(),
    status: 'NOT_STARTED',
    releaseVersion: null,
    buildNumber: null,
    commitSha: null,
    branch: null,
    source: 'MANUAL',
    createdBy: null,
    startedAt: null,
    completedAt: null,
    counts: counts(),
    // B7 — no request recorded, which is what a run created before `V61` carries.
    scopeRequest: null,
    ...overrides,
  };
}

export function runDetail(overrides: Partial<Schemas['TestRunDetail']> = {}): Schemas['TestRunDetail'] {
  return { ...run(), executions: [], ...overrides };
}

/**
 * A row of the run detail's `executions`, which is **not** the shape `GET …/executions/{id}` answers.
 *
 * `TestExecutionSummary` stops at the verdict; the full `TestExecution` adds the steps, the
 * conditions, the evidence and a lock version. Serving the detail in the list is how a fixture makes
 * a list look like something a caller could edit from.
 */
export function executionSummary(
  overrides: Partial<Schemas['TestExecutionSummary']> = {},
): Schemas['TestExecutionSummary'] {
  return {
    id: 'ex-1',
    caseId: IDS.case,
    caseKey: 'TC-42',
    caseTitle: 'Login works',
    caseVersionNo: 1,
    status: null,
    assignee: null,
    executedBy: null,
    executedAt: null,
    durationMs: null,
    defects: [],
    quarantined: false,
    ...overrides,
  };
}

export function execution(overrides: Partial<Schemas['TestExecution']> = {}): Schemas['TestExecution'] {
  return {
    id: 'ex-1',
    caseId: IDS.case,
    caseKey: 'TC-42',
    caseTitle: 'Login works',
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
    lockVersion: 1,
    ...overrides,
  };
}

export function plan(overrides: Partial<Schemas['TestPlan']> = {}): Schemas['TestPlan'] {
  return {
    id: IDS.plan,
    key: 'TP-1',
    keySeq: 1,
    name: 'Release 4.2',
    status: 'DRAFT',
    milestoneName: null,
    milestoneDate: null,
    caseCount: 0,
    passRate: null,
    coverage: null,
    exitCriteriaMet: 0,
    exitCriteriaTotal: 0,
    description: null,
    entryCriteria: [],
    exitCriteria: [],
    configurations: [],
    suiteIds: [],
    caseIds: [],
    tags: [],
    sections: [],
    scopeText: null,
    outOfScopeText: null,
    currentVersionNo: 1,
    lockVersion: 1,
    // In the working list — V65 (audit D2). `archived` is orthogonal to `status`.
    archived: false,
    ...overrides,
  };
}

export function docPageSummary(
  overrides: Partial<Schemas['DocPageSummary']> = {},
): Schemas['DocPageSummary'] {
  return {
    id: IDS.page,
    key: 'DOC-1',
    title: 'Release notes',
    slug: 'release-notes',
    status: 'DRAFT',
    updatedAt: NOW,
    ...overrides,
  };
}

export function docPage(overrides: Partial<Schemas['DocPage']> = {}): Schemas['DocPage'] {
  return {
    ...docPageSummary(),
    blocks: [],
    attachments: [],
    currentVersionNo: 1,
    lockVersion: 1,
    ...overrides,
  };
}

/**
 * One row of the artifact register.
 *
 * `EXTERNAL_URL` because it is the kind whose payload is a plain string — the two id-bearing
 * kinds would make every default reference another fixture's row, and a `FILE`'s `filename` and
 * `sizeBytes` are only non-null on that one kind. `writeOnce` is `false`: a frozen row refuses
 * both content acts, so defaulting to it would make every register double drive the exception.
 */
export function artifact(overrides: Partial<Schemas['Artifact']> = {}): Schemas['Artifact'] {
  return {
    id: IDS.artifact,
    scope: 'PROJECT',
    category: 'Strategy',
    kind: 'EXTERNAL_URL',
    title: 'Test strategy',
    description: null,
    status: 'ACTIVE',
    supersededById: null,
    inherited: false,
    url: 'https://docs.example.test/strategy',
    docPageId: null,
    filename: null,
    sizeBytes: null,
    writeOnce: false,
    updatedBy: userRef(),
    updatedAt: NOW,
    ...overrides,
  };
}

export function docBlock(overrides: Partial<Schemas['DocBlock']> = {}): Schemas['DocBlock'] {
  return {
    id: 'db-1',
    position: 1,
    blockType: 'paragraph',
    text: 'The happy path.',
    links: [],
    coverage: null,
    ...overrides,
  };
}

export function review(overrides: Partial<Schemas['Review']> = {}): Schemas['Review'] {
  return {
    id: 'rv-1',
    subjectType: 'CASE',
    subjectId: IDS.case,
    subjectVersionNo: 1,
    state: 'IN_REVIEW',
    createdAt: NOW,
    assignees: [],
    participations: [],
    comments: [],
    ...overrides,
  };
}

export function proposal(overrides: Partial<Schemas['AiProposal']> = {}): Schemas['AiProposal'] {
  return {
    id: 'ap-1',
    projectId: IDS.project,
    title: 'Login works',
    verdict: 'UNVERIFIED',
    verdictSource: 'NONE',
    verifies: [],
    status: 'PENDING',
    createdAt: NOW,
    filedByAgent: true,
    issueKey: null,
    reason: null,
    ...overrides,
  };
}

/** A proposal's row in the review queue (`GET …/ai-proposals`), for no issue. */
export function proposalSummary(
  overrides: Partial<Schemas['AiProposalSummary']> = {},
): Schemas['AiProposalSummary'] {
  return {
    id: 'ap-1',
    title: 'Login works',
    verdict: 'UNVERIFIED',
    verdictSource: 'NONE',
    status: 'PENDING',
    createdAt: NOW,
    filedByAgent: true,
    stepCount: 0,
    issueKey: null,
    reason: null,
    ...overrides,
  };
}

/**
 * A board card — ~~`WorkItem`~~ since 011 M1, when `work_item` was retired.
 *
 * `kind: 'ISSUE'` is the row-backed one and replaces `TASK`; `status` is an object rather than a
 * fixed enum, because an issue's status is a per-project row and a five-member enum cannot spell
 * one without a mapping table.
 */
export function boardCard(overrides: Partial<Schemas['BoardCard']> = {}): Schemas['BoardCard'] {
  return {
    id: 'ACME-124',
    derived: false,
    kind: 'ISSUE',
    title: 'Update the smoke suite',
    status: { name: 'To Do', kind: 'NOT_STARTED' },
    priority: 'HIGH',
    overdue: false,
    projectId: IDS.project,
    projectKey: 'OLB',
    allowedTransitions: [],
    ...overrides,
  };
}

export function issueType(overrides: Partial<Schemas['IssueTypeRef']> = {}): Schemas['IssueTypeRef'] {
  return { id: 'it-1', name: 'Story', level: 'STORY', countsTowardCompletion: true, ...overrides };
}

export function issueStatus(
  overrides: Partial<Schemas['IssueStatusRef']> = {},
): Schemas['IssueStatusRef'] {
  // `role` null by default: a status a manager added has none, and exactly four statuses per project
  // hold one (plan 037) — a test about the release effect passes `role: 'DONE'`.
  return { id: 'is-1', name: 'To Do', kind: 'NOT_STARTED', position: 0, role: null, ...overrides };
}

export function issueSummary(
  overrides: Partial<Schemas['IssueSummary']> = {},
): Schemas['IssueSummary'] {
  return {
    key: 'ACME-124',
    title: 'Sign-out clears the session',
    type: issueType(),
    status: issueStatus(),
    projectId: IDS.project,
    projectKey: 'ACME',
    agentEligible: false,
    ...overrides,
  };
}

export function issue(overrides: Partial<Schemas['Issue']> = {}): Schemas['Issue'] {
  return {
    key: 'ACME-124',
    seq: 124,
    title: 'Sign-out clears the session',
    type: issueType(),
    status: issueStatus(),
    projectId: IDS.project,
    projectKey: 'ACME',
    watchers: [],
    children: [],
    allowedTransitions: [],
    createdAt: NOW,
    agentEligible: false,
    // Null unless the issue carries the Blocked mark (plan 037): a reason, when, and who.
    blocked: null,
    attachments: [],
    // No stack and so no release: the state of an issue nobody has tagged, and the only one an epic
    // can be in (plan 036). `releaseState` is null exactly when `release` is absent.
    stackId: null,
    stack: null,
    releaseState: null,
    // Plan 038: no pull request names the issue, so no merge is waiting on anything. `branchName` is
    // what the server derives from the key and title above (key, `-`, the title cut to the rules).
    pullRequests: [],
    branchName: 'acme-124-sign-out-clears-the-session',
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
    // Plan 046: no finding was found in it and none was logged to it.
    findings: [],
    loggedFrom: [],
    neededBy: [],
    // Plan 043: not must-test, and no tester has recorded anything on it.
    mustTest: false,
    verdicts: [],
    ...overrides,
  };
}

/** One pull request that names an issue (plan 038): an open one that delivers, into the default branch. */
export function issuePullRequest(
  overrides: Partial<Schemas['IssuePullRequest']> = {},
): Schemas['IssuePullRequest'] {
  return {
    repository: 'northwind/acme-storefront',
    number: 412,
    title: 'ACME-124 Sign-out clears the session',
    url: 'https://github.com/northwind/acme-storefront/pull/412',
    state: 'OPEN',
    baseBranch: 'main',
    intoDefaultBranch: true,
    delivers: true,
    fromFork: false,
    authorLogin: 'octocat',
    updatedAt: NOW,
    ...overrides,
  };
}

/** A repository's GitHub connection (plan 038), as listed: connected, nothing delivered yet, nothing refused. */
export function githubConnection(
  overrides: Partial<Schemas['GithubConnection']> = {},
): Schemas['GithubConnection'] {
  return {
    repositoryId: 'pr-1',
    hookUrl: 'https://tcms.example.com/api/v1/hooks/github/Zk3q0b1v8Xw2n5Yd',
    fullName: null,
    createdAt: NOW,
    lastDeliveryAt: null,
    lastRefusedAt: null,
    ...overrides,
  };
}

/** What `connectGithub` answers — the connection and the one-time secret (plan 038). */
export function githubConnectionSecret(
  overrides: Partial<Schemas['GithubConnectionSecret']> = {},
): Schemas['GithubConnectionSecret'] {
  return { connection: githubConnection(), secret: 'k3J8mQ0fT9xYb2LwA7dNcE5uPzR1sHvG', ...overrides };
}

/* ------------------------------------------------------------- assist (039) ---- */

export function assistModel(overrides: Partial<Schemas['AssistModel']> = {}): Schemas['AssistModel'] {
  return { provider: 'anthropic', id: 'claude-sonnet-5-5', label: 'Claude Sonnet 5.5', ...overrides };
}

/** AI on, one model. Pass `{ enabled: false, models: [] }` for an instance with it off. */
export function assistStatus(overrides: Partial<Schemas['AssistStatus']> = {}): Schemas['AssistStatus'] {
  return { enabled: true, models: [assistModel()], ...overrides };
}

/** A project with no server agent: `configured: false`, every nullable field null. */
export function serverAgent(overrides: Partial<Schemas['ServerAgent']> = {}): Schemas['ServerAgent'] {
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
  };
}

export function serverAgentInput(
  overrides: Partial<Schemas['ServerAgentInput']> = {},
): Schemas['ServerAgentInput'] {
  return {
    provider: 'anthropic',
    model: 'claude-sonnet-5-5',
    apiKey: 'sk-ant-test-0000',
    enabled: true,
    monthlyTokenBudget: 2000000,
    ...overrides,
  };
}

/** A job waiting for a person: never run, nothing spent, no payer. */
export function aiJob(overrides: Partial<Schemas['AiJob']> = {}): Schemas['AiJob'] {
  return {
    id: 'aj-1',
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
    createdAt: NOW,
    startedAt: null,
    finishedAt: null,
    subjectId: null,
    subjectKey: null,
    ...overrides,
  };
}

export function aiJobPage(overrides: Partial<Schemas['AiJobPage']> = {}): Schemas['AiJobPage'] {
  return { items: [aiJob()], page: 0, size: 50, total: 1, ...overrides };
}

export function assistantCredential(
  overrides: Partial<Schemas['AssistantCredential']> = {},
): Schemas['AssistantCredential'] {
  return { token: 'eyJhbGciOiJIUzI1NiJ9.eyJ0eXAiOiJhdCthc3Npc3QifQ.c2ln', expiresAt: NOW, ...overrides };
}

export function aiJobRun(overrides: Partial<Schemas['AiJobRun']> = {}): Schemas['AiJobRun'] {
  return {
    leaseId: 'ls-1',
    jobId: 'aj-1',
    kind: 'agent.check',
    instructions: 'Call tcms_whoami and name the project.',
    input: {},
    tools: ['tcms_whoami'],
    credential: assistantCredential(),
    maxSteps: 30,
    maxTokens: 200000,
    deadline: NOW,
    ...overrides,
  };
}

export function aiJobClaimed(overrides: Partial<Schemas['AiJobClaimed']> = {}): Schemas['AiJobClaimed'] {
  return {
    ...aiJobRun(),
    provider: 'anthropic',
    model: 'claude-sonnet-5-5',
    apiKey: 'sk-ant-test-0000',
    ...overrides,
  };
}

export function aiJobResult(overrides: Partial<Schemas['AiJobResult']> = {}): Schemas['AiJobResult'] {
  return { outcome: 'DONE', model: 'claude-sonnet-5-5', inputTokens: 1200, outputTokens: 300, ...overrides };
}

export function currentAssistant(
  overrides: Partial<Schemas['CurrentAssistant']> = {},
): Schemas['CurrentAssistant'] {
  return { tokenId: 'tk-1', name: 'claude-code', projectId: null, ...overrides };
}

/* --------------------------------------------------------------- agent (015) ---- */

export function projectRepository(
  overrides: Partial<Schemas['ProjectRepository']> = {},
): Schemas['ProjectRepository'] {
  return {
    id: 'pr-1',
    name: 'acme-storefront',
    url: 'git@github.com:northwind/acme-storefront.git',
    defaultBranch: 'main',
    subdirectory: '/',
    buildCommand: 'npm ci && npm run build && npm test',
    position: 0,
    // Computed from `position`, never stored (D16/plan 015 §6) — so the fixture's default agrees
    // with its own position rather than being a second, independent claim.
    primary: true,
    // A hint only (plan 036): null until a Manager picks the stack the code ships in.
    stackId: null,
    ...overrides,
  };
}

export function agentTaskContext(
  overrides: Partial<Schemas['AgentTaskContext']> = {},
): Schemas['AgentTaskContext'] {
  return {
    issue: issue({ agentEligible: true }),
    story: {
      key: 'ACME-118',
      title: 'Sign-out clears the session',
      acceptanceCriteria: [{ text: 'The session cookie is gone.', done: false }],
    },
    epic: { key: 'ACME-90', title: 'Account security', goal: 'Nobody stays signed in by accident.' },
    specExcerpts: [],
    repositories: [projectRepository()],
    needs: [],
    failedVerdict: null,
    ...overrides,
  };
}

export function issueComment(
  overrides: Partial<Schemas['IssueComment']> = {},
): Schemas['IssueComment'] {
  return {
    id: 'ic-1',
    body: 'Reproduced on staging.',
    author: userRef(),
    createdAt: NOW,
    attachments: [],
    ...overrides,
  };
}

/* --------------------------------------------------------------- files (035) ---- */

/** A file an issue holds. A draft is this with `url: ''`, a comment's file with its `commentId`. */
export function attachment(overrides: Partial<Schemas['Attachment']> = {}): Schemas['Attachment'] {
  return {
    id: 'at-1',
    filename: 'screenshot.png',
    contentType: 'image/png',
    sizeBytes: 1024,
    url: '/api/v1/issues/ACME-124/attachments/at-1/content',
    uploadedAt: NOW,
    uploadedBy: null,
    commentId: null,
    ...overrides,
  };
}

export function uploadLink(overrides: Partial<Schemas['UploadLink']> = {}): Schemas['UploadLink'] {
  return { url: 'https://tcms.acme.test/api/v1/upload-links/secret', expiresAt: NOW, ...overrides };
}

export function companyStorage(
  overrides: Partial<Schemas['CompanyStorage']> = {},
): Schemas['CompanyStorage'] {
  return { totalBytes: 0, projects: [], ...overrides };
}

/** An empty disk with no files on it: enough room, so no warning. */
export function systemStorage(
  overrides: Partial<Schemas['SystemStorage']> = {},
): Schemas['SystemStorage'] {
  return {
    diskTotalBytes: 1_000_000,
    diskFreeBytes: 1_000_000,
    lowSpace: false,
    companies: [],
    ...overrides,
  };
}

export function issueDocLink(
  overrides: Partial<Schemas['IssueDocLink']> = {},
): Schemas['IssueDocLink'] {
  return { id: 'idl-1', targetKind: 'DOC_BLOCK', relationship: 'VERIFIES', stale: false, ...overrides };
}

/* --------------------------------------------------------------- board (012) ---- */

export function label(overrides: Partial<Schemas['Label']> = {}): Schemas['Label'] {
  return { id: 'lb-1', name: 'Flaky', color: 'label-3', ...overrides };
}

export function boardSummary(
  overrides: Partial<Schemas['BoardSummary']> = {},
): Schemas['BoardSummary'] {
  // `statusCount` agrees with `board()`'s four claimed statuses over three columns — a board
  // claims a SUBSET since 021 R7, so the two numbers are allowed to differ and here they do.
  return {
    id: 'bd-1', name: 'Team board', kind: 'BUILDING', columnCount: 3, swimlaneBy: 'NONE', statusCount: 4, ...overrides,
  };
}

export function boardColumn(
  overrides: Partial<Schemas['BoardColumn']> = {},
): Schemas['BoardColumn'] {
  return {
    id: 'bc-1',
    name: 'To Do',
    position: 0,
    wipLimit: null,
    statuses: [issueStatus()],
    defaultStatusId: 'is-1',
    ...overrides,
  };
}

/**
 * A board whose three columns claim the four seeded statuses, so the middle one claims two.
 *
 * The doubled claim is the default rather than an override: D2's rule — a card dropped into a
 * column claiming more than one status takes the column's default — has no exercise on a board
 * where every column claims exactly one, and that is the board a hand-written fixture produces.
 */
export function board(overrides: Partial<Schemas['Board']> = {}): Schemas['Board'] {
  return {
    id: 'bd-1',
    projectId: IDS.project,
    name: 'Team board',
    kind: 'BUILDING',
    swimlaneBy: 'NONE',
    columns: [
      boardColumn({ id: 'bc-1', name: 'To Do', position: 0, statuses: [issueStatus()], defaultStatusId: 'is-1' }),
      boardColumn({
        id: 'bc-2',
        name: 'In flight',
        position: 1,
        wipLimit: 2,
        statuses: [
          issueStatus({ id: 'is-2', name: 'In Progress', kind: 'IN_PROGRESS', position: 1 }),
          issueStatus({ id: 'is-3', name: 'In Review', kind: 'IN_PROGRESS', position: 2 }),
        ],
        defaultStatusId: 'is-2',
      }),
      boardColumn({
        id: 'bc-3',
        name: 'Done',
        position: 2,
        statuses: [issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3 })],
        defaultStatusId: 'is-4',
      }),
    ],
    ...overrides,
  };
}

export function boardIssueCard(
  overrides: Partial<Schemas['BoardIssueCard']> = {},
): Schemas['BoardIssueCard'] {
  return {
    key: 'ACME-124',
    title: 'Sign-out clears the session',
    typeName: 'Story',
    typeLevel: 'STORY',
    iconCode: 'story',
    countsTowardCompletion: true,
    columnId: 'bc-1',
    status: issueStatus(),
    rank: '1000',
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
    // Null, not a zeroed summary: the key is always present so a consumer can tell "not served"
    // (021 T4 has not landed) from "none linked", and a zeroed summary would claim the second.
    linkedCases: null,
    allStoriesDone: false,
    hasAcceptanceCriteria: false,
    needs: [],
    neededBy: [],
    failedIn: null,
    refinementWaiting: 0,
    ...overrides,
  };
}

export function completion(
  overrides: Partial<Schemas['IssueCompletion']> = {},
): Schemas['IssueCompletion'] {
  return { percent: 0, basis: 'COUNT', done: 0, total: 0, excludedSpikes: 0, ...overrides };
}

export function boardLane(overrides: Partial<Schemas['BoardLane']> = {}): Schemas['BoardLane'] {
  return { key: null, label: 'All work', cards: [boardIssueCard()], completion: completion(), ...overrides };
}

export function boardContents(
  overrides: Partial<Schemas['BoardContents']> = {},
): Schemas['BoardContents'] {
  // `openReleases` is empty by default: it is empty unless a column claims the `DONE`-role status,
  // and the default board's columns claim statuses with no role.
  return {
    boardId: 'bd-1', swimlaneBy: 'NONE', lanes: [boardLane()], breaches: [], openReleases: [], ...overrides,
  };
}

/**
 * The status × board matrix (021 R7) — one row per status, naming the boards that claim it.
 *
 * One covered row and nothing uncovered, which is a freshly seeded project: `uncovered` is the
 * warning the read exists to raise, so a default that carried one would make every test that never
 * mentions coverage assert against a broken project.
 */
export function boardCoverage(
  overrides: Partial<Schemas['BoardCoverage']> = {},
): Schemas['BoardCoverage'] {
  const status = issueStatus();
  return {
    projectId: IDS.project,
    rows: [
      {
        status,
        claims: [{ boardId: 'bd-1', boardName: 'Team board', columnId: 'bc-1', columnName: status.name }],
      },
    ],
    uncovered: [],
    ...overrides,
  };
}

/** A palette row (021 D-j) — enough to draw it and to navigate, and nothing more. */
export function issueSearchHit(
  overrides: Partial<Schemas['IssueSearchHit']> = {},
): Schemas['IssueSearchHit'] {
  return {
    key: 'ACME-118',
    title: 'Guest checkout',
    typeLevel: 'STORY',
    projectId: IDS.project,
    projectName: 'Acme Payments',
    status: issueStatus(),
    ...overrides,
  };
}

export function wipBreach(overrides: Partial<Schemas['WipBreach']> = {}): Schemas['WipBreach'] {
  return { columnId: 'bc-2', limit: 2, count: 3, ...overrides };
}

export function cardMoveResult(
  overrides: Partial<Schemas['CardMoveResult']> = {},
): Schemas['CardMoveResult'] {
  return { card: boardIssueCard({ columnId: 'bc-2' }), ...overrides };
}

export function backlogRow(
  overrides: Partial<Schemas['BacklogRow']> = {},
): Schemas['BacklogRow'] {
  return {
    key: 'ACME-124',
    title: 'Sign-out clears the session',
    typeName: 'Story',
    typeLevel: 'STORY',
    iconCode: 'story',
    position: 1,
    rank: '1000',
    status: issueStatus(),
    labels: [],
    ...overrides,
  };
}

export function rankResult(
  overrides: Partial<Schemas['RankResult']> = {},
): Schemas['RankResult'] {
  return { key: 'ACME-124', rank: '1500', rebalanced: false, ...overrides };
}

/** A project workflow with the six seeded statuses and the five seeded types (011 D-b). */
export function projectWorkflow(
  overrides: Partial<Schemas['ProjectWorkflow']> = {},
): Schemas['ProjectWorkflow'] {
  return {
    projectId: IDS.project,
    statuses: [
      issueStatus({ id: 'is-1', name: 'To Do', kind: 'NOT_STARTED', position: 0 }),
      issueStatus({ id: 'is-2', name: 'In Progress', kind: 'IN_PROGRESS', position: 1 }),
      issueStatus({ id: 'is-3', name: 'In Review', kind: 'IN_PROGRESS', position: 2 }),
      issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3 }),
    ],
    types: [
      issueType({ id: 'it-0', name: 'Epic', level: 'EPIC', countsTowardCompletion: false }),
      issueType({ id: 'it-1', name: 'Story', level: 'STORY' }),
      issueType({ id: 'it-2', name: 'Bug', level: 'STORY' }),
      issueType({ id: 'it-3', name: 'Task', level: 'TASK' }),
    ],
    transitions: [{ fromStatusId: 'is-1', toStatusId: 'is-2' }],
    ...overrides,
  };
}

export function caseStatus(overrides: Partial<Schemas['CaseStatus']> = {}): Schemas['CaseStatus'] {
  return {
    id: 'cs-1',
    name: 'Passed',
    kind: 'PASSED',
    color: '#2e7d32',
    countsAsPass: true,
    isFinal: true,
    ...overrides,
  };
}

export function dimension(
  overrides: Partial<Schemas['ClassificationDimension']> = {},
): Schemas['ClassificationDimension'] {
  return {
    id: 'cd-1',
    key: 'component',
    name: 'Component',
    cardinality: 'SINGLE',
    hierarchical: false,
    locked: false,
    appliesTo: 'CASE',
    values: [],
    ...overrides,
  };
}

/**
 * The repository dashboard, empty.
 *
 * `healthComputedAt: null` is the default and it is the honest one: the contract's own comment says
 * `case_health` has no writer in any deployment yet, so *"nobody has looked"* is what every real
 * instance answers — and it is a different claim from an empty `health` with a timestamp.
 */
export function dashboard(
  overrides: Partial<Schemas['RepositoryDashboard']> = {},
): Schemas['RepositoryDashboard'] {
  return {
    generatedAt: NOW,
    lifecycle: [],
    health: [],
    healthComputedAt: null,
    byFeature: [],
    byOwner: [],
    byLastRun: [],
    automationCoverage: {
      automated: 0,
      toBeAutomated: 0,
      manual: 0,
      notAutomatable: 0,
      coveragePercent: 0,
    },
    recentActivity: [],
    ...overrides,
  };
}

export function bulkResult(overrides: Partial<Schemas['BulkResult']> = {}): Schemas['BulkResult'] {
  return {
    dryRun: false,
    total: 0,
    changed: [],
    unchanged: [],
    skipped: [],
    declinesEnded: [],
    ...overrides,
  };
}

/** A case's execution history, which is three arrays and a summary rather than one list. */
export function caseHistory(overrides: {
  summary?: Partial<Schemas['CaseHistorySummary']>;
  entries?: Schemas['ExecutionHistoryEntry'][];
  versionMarkers?: Schemas['VersionMarker'][];
} = {}): {
  summary: Schemas['CaseHistorySummary'];
  entries: Schemas['ExecutionHistoryEntry'][];
  versionMarkers: Schemas['VersionMarker'][];
} {
  return {
    summary: {
      scope: 'ALL_VERSIONS',
      currentVersionNo: 1,
      executions: 0,
      passed: 0,
      failed: 0,
      ...overrides.summary,
    },
    entries: overrides.entries ?? [],
    versionMarkers: overrides.versionMarkers ?? [],
  };
}

/* ------------------------------------------------------- releases (013) ---- */

export function releaseRef(overrides: Partial<Schemas['ReleaseRef']> = {}): Schemas['ReleaseRef'] {
  return { id: IDS.release, version: '2.4', targetDate: null, status: 'OPEN', ...overrides };
}

export function stackRef(overrides: Partial<Schemas['StackRef']> = {}): Schemas['StackRef'] {
  return { id: IDS.stack, name: 'Backend', ...overrides };
}

/** An active stack with its open release, as `POST …/stacks` answers (plan 036). */
export function stack(overrides: Partial<Schemas['Stack']> = {}): Schemas['Stack'] {
  return {
    id: IDS.stack,
    projectId: IDS.project,
    name: 'Backend',
    position: 0,
    archivedAt: null,
    openRelease: releaseRef(),
    issueCount: 0,
    testProcedure: null,
    ...overrides,
  };
}

export function stackInput(overrides: Partial<Schemas['StackInput']> = {}): Schemas['StackInput'] {
  return { name: 'Backend', ...overrides };
}

export function stackUpdate(overrides: Partial<Schemas['StackUpdate']> = {}): Schemas['StackUpdate'] {
  return { name: 'Backend', ...overrides };
}

export function stackOrder(overrides: Partial<Schemas['StackOrder']> = {}): Schemas['StackOrder'] {
  return { stackIds: [IDS.stack], ...overrides };
}

export function release(overrides: Partial<Schemas['Release']> = {}): Schemas['Release'] {
  return {
    id: IDS.release,
    projectId: IDS.project,
    stackId: IDS.stack,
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
    createdAt: NOW,
    updatedAt: null,
    ...overrides,
  };
}

/**
 * A version nothing has run against — `hasRun: false` and both counts **null**.
 *
 * The default is the untested state rather than a clean one, and it is the one default in this file
 * chosen for a reason beyond "empty": `ReleaseVerdict` says an untested version and a passing one
 * are not the same claim, so a fixture defaulting `casesPassed` to 0 would let a `?? 0` anywhere
 * between the wire and a terminal pass every test in the tree.
 */
export function readinessSummary(
  overrides: Partial<Schemas['ReadinessSummary']> = {},
): Schemas['ReadinessSummary'] {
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
  };
}

export function releaseSummary(
  overrides: Partial<Schemas['ReleaseSummary']> = {},
): Schemas['ReleaseSummary'] {
  return {
    id: IDS.release,
    stackId: IDS.stack,
    stackName: 'Backend',
    version: '2.4',
    description: null,
    targetDate: null,
    status: 'OPEN',
    cutAt: null,
    closedAt: null,
    includedCount: 0,
    targetingCount: 0,
    createdAt: NOW,
    cutBy: null,
    closedBy: null,
    productionAt: null,
    productionBy: null,
    testing: null,
    readiness: readinessSummary(),
    ...overrides,
  };
}

/** A release area of a cut release (plan 041): "No area", one part, nobody's. */
export function releaseArea(
  overrides: Partial<Schemas['ReleaseArea']> = {},
): Schemas['ReleaseArea'] {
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
  };
}

type ReleaseTask = Schemas['ReleaseIssue']['tasks'][number];

/**
 * One issue of a release's contents — no area, no audience, nothing waiting to be sorted, no verdict.
 * A task given without `needs` is served with none, and without `mustTest` as not marked.
 */
export function releaseIssue(
  overrides: Partial<Omit<Schemas['ReleaseIssue'], 'tasks'>> & {
    tasks?: (Omit<ReleaseTask, 'needs' | 'mustTest'> &
      Partial<Pick<ReleaseTask, 'needs' | 'mustTest'>>)[];
  } = {},
): Schemas['ReleaseIssue'] {
  const { tasks = [], ...rest } = overrides;
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    type: issueType(),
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
    status: issueStatus(),
    mustTest: false,
    testState: 'TO_TEST',
    verdict: null,
    mergeWaiting: null,
    cases: caseCounts(),
    run: null,
    findings: [],
    ...rest,
    tasks: tasks.map((task) => ({ needs: [], mustTest: false, ...task })),
  };
}

/** An open release's contents with nothing in them — pass `status: 'CUT'`, `cutAt` and `cutBy` for a cut one. */
export function releaseContents(
  overrides: Partial<Schemas['ReleaseContents']> = {},
): Schemas['ReleaseContents'] {
  return {
    releaseId: IDS.release,
    stackId: IDS.stack,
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
    testing: releaseTesting(),
    carried: [],
    waitingCount: 0,
    openFindingCount: 0,
    ...overrides,
  };
}

export function cutPreview(
  overrides: Partial<Schemas['CutPreview']> = {},
): Schemas['CutPreview'] {
  return {
    contents: releaseContents(),
    nextVersion: '2.5',
    targetingCount: 0,
    waiting: [],
    inTesting: [],
    needs: [],
    ...overrides,
  };
}

export function cutInput(overrides: Partial<Schemas['CutInput']> = {}): Schemas['CutInput'] {
  return {
    seenKeys: ['ACME-124'],
    holdBack: [],
    nextVersion: null,
    nextTargetDate: null,
    ...overrides,
  };
}

/** The answer to a cut: the release now `CUT`, and the stack's new open one. */
export function cutResult(overrides: Partial<Schemas['CutResult']> = {}): Schemas['CutResult'] {
  return {
    contents: releaseContents({ status: 'CUT', cutAt: NOW, cutBy: userRef() }),
    next: release({ id: 'rl-2', version: '2.5' }),
    also: [],
    ...overrides,
  };
}

/** The other end of a need (plan 042): a Backend issue in its open release, not behind. */
export function needLink(
  overrides: Partial<Schemas['NeedLink']> = {},
): Schemas['NeedLink'] {
  return {
    key: 'ACME-125',
    title: 'Remember the session on the server',
    stack: { id: IDS.stack, name: 'Backend' },
    status: issueStatus(),
    stage: 'OPEN',
    releaseId: IDS.release,
    version: '2.4',
    mergeWaiting: null,
    behind: false,
    failed: false,
    ...overrides,
  };
}

/** A need as a board card names it. */
export function cardNeed(overrides: Partial<Schemas['CardNeed']> = {}): Schemas['CardNeed'] {
  return { key: 'ACME-125', behind: false, ...overrides };
}

/** One link with both ends: a Frontend issue needs {@link needLink}'s Backend one. */
export function issueNeed(overrides: Partial<Schemas['IssueNeed']> = {}): Schemas['IssueNeed'] {
  return {
    issue: needLink({
      key: 'ACME-124',
      title: 'Keep me signed in',
      stack: { id: 'st-2', name: 'Frontend' },
      releaseId: 'rl-3',
      version: '3.1',
    }),
    needs: needLink(),
    ...overrides,
  };
}

/** The keys of {@link issueNeed}'s link, as a cut acknowledges it. */
export function needPair(overrides: Partial<Schemas['NeedPair']> = {}): Schemas['NeedPair'] {
  return { key: 'ACME-124', needsKey: 'ACME-125', ...overrides };
}

/** A further release of a joint cut, as `CutInput.also` names it. */
export function cutRef(overrides: Partial<Schemas['CutRef']> = {}): Schemas['CutRef'] {
  return {
    releaseId: 'rl-3',
    seenKeys: ['ACME-125'],
    holdBack: [],
    nextVersion: null,
    nextTargetDate: null,
    ...overrides,
  };
}

export function releaseAreaInput(
  overrides: Partial<Schemas['ReleaseAreaInput']> = {},
): Schemas['ReleaseAreaInput'] {
  return { areaId: null, part: 1, ownerId: null, name: null, ...overrides };
}

export function releasePartInput(
  overrides: Partial<Schemas['ReleasePartInput']> = {},
): Schemas['ReleasePartInput'] {
  return { part: 1, ...overrides };
}

/* -------------------------------------------------------- testing a release (043) ---- */

/** A verdict on an issue of a cut release: passed, a screen checked, no note and no file. */
export function testVerdict(
  overrides: Partial<Schemas['TestVerdict']> = {},
): Schemas['TestVerdict'] {
  return {
    id: 'ck-1',
    releaseId: IDS.release,
    stackName: 'Backend',
    version: '2.4',
    result: 'PASS',
    checked: 'SCREEN',
    note: null,
    recordedBy: userRef(),
    recordedAt: NOW,
    attachments: [],
    runId: null,
    runNumber: null,
    byRun: false,
    runEvidence: null,
    findingId: null,
    findingNumber: null,
    finding: null,
    ...overrides,
  };
}

/**
 * {@link testVerdict} as a release's contents carry it: a count in place of the files.
 * A summary made by spreading a whole verdict drops `runEvidence` and `finding`, which only a whole
 * verdict carries.
 */
export function testVerdictSummary(
  overrides: Partial<Schemas['TestVerdictSummary']> & { runEvidence?: unknown; finding?: unknown } = {},
): Schemas['TestVerdictSummary'] {
  const { attachments, runEvidence: _, finding: __, ...verdict } = testVerdict();
  const { runEvidence: ___, finding: ____, ...rest } = overrides;
  return { ...verdict, fileCount: attachments.length, ...rest };
}

export function testVerdictInput(
  overrides: Partial<Schemas['TestVerdictInput']> = {},
): Schemas['TestVerdictInput'] {
  return { result: 'PASS', checked: 'SCREEN', ...overrides };
}

export function smokeTest(overrides: Partial<Schemas['SmokeTest']> = {}): Schemas['SmokeTest'] {
  return {
    id: 'ck-9',
    result: 'PASS',
    note: null,
    recordedBy: userRef(),
    recordedAt: NOW,
    attachments: [],
    ...overrides,
  };
}

export function smokeTestInput(
  overrides: Partial<Schemas['SmokeTestInput']> = {},
): Schemas['SmokeTestInput'] {
  return { result: 'PASS', ...overrides };
}

/** The counts of a release with nothing in it. */
export function releaseTesting(
  overrides: Partial<Schemas['ReleaseTesting']> = {},
): Schemas['ReleaseTesting'] {
  return {
    toTest: 0,
    passed: 0,
    failed: 0,
    retest: 0,
    notTested: 0,
    mustTestBlocking: [],
    ...overrides,
  };
}

/** A failed issue that closing 2.4 moved to 2.5. */
export function carriedIssue(
  overrides: Partial<Schemas['CarriedIssue']> = {},
): Schemas['CarriedIssue'] {
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    releaseId: 'rl-2',
    version: '2.5',
    verdict: testVerdictSummary({ result: 'FAIL', note: 'Signed out after a reload.' }),
    ...overrides,
  };
}

export function failedIn(overrides: Partial<Schemas['FailedIn']> = {}): Schemas['FailedIn'] {
  return { releaseId: IDS.release, stackName: 'Backend', version: '2.4', ...overrides };
}

export function releaseStepInput(
  overrides: Partial<Schemas['ReleaseStepInput']> = {},
): Schemas['ReleaseStepInput'] {
  return { unpassedKeys: [], ...overrides };
}

/** The answer to marking one cut release in production. */
export function releaseStepResult(
  overrides: Partial<Schemas['ReleaseStepResult']> = {},
): Schemas['ReleaseStepResult'] {
  return {
    releases: [
      releaseContents({
        status: 'CUT',
        cutAt: NOW,
        cutBy: userRef(),
        productionAt: NOW,
        productionBy: userRef(),
      }),
    ],
    ...overrides,
  };
}

export function releaseStories(
  overrides: Partial<Schemas['ReleaseStories']> = {},
): Schemas['ReleaseStories'] {
  return { done: 0, total: 0, inProgress: 0, notStarted: 0, excludedSpikes: 0, ...overrides };
}

export function releaseTests(
  overrides: Partial<Schemas['ReleaseTests']> = {},
): Schemas['ReleaseTests'] {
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
  };
}

export function releaseBlocker(
  overrides: Partial<Schemas['ReleaseBlocker']> = {},
): Schemas['ReleaseBlocker'] {
  return {
    key: 'ACME-118',
    title: 'Sign-out clears the session',
    type: issueType(),
    status: issueStatus(),
    casesPassed: 0,
    casesFailed: 0,
    casesBlocked: 0,
    casesUntested: 0,
    failedCaseKeys: [],
    ...overrides,
  };
}

export function roadmapEpic(
  overrides: Partial<Schemas['RoadmapEpic']> = {},
): Schemas['RoadmapEpic'] {
  return {
    key: 'ACME-3',
    title: 'Sign-out everywhere',
    startDate: null,
    targetDate: null,
    statusKind: 'NOT_STARTED',
    completionPercent: null,
    ...overrides,
  };
}

export function releaseReadiness(
  overrides: Partial<Schemas['ReleaseReadiness']> = {},
): Schemas['ReleaseReadiness'] {
  return {
    releaseId: IDS.release,
    version: '2.4',
    status: 'OPEN',
    verdict: 'NOT_TESTED',
    stories: releaseStories(),
    tests: releaseTests(),
    blockers: [],
    epics: [],
    scopeAddedAfterCreation: 0,
    ...overrides,
  };
}

export function roadmapRelease(
  overrides: Partial<Schemas['RoadmapRelease']> = {},
): Schemas['RoadmapRelease'] {
  return {
    id: IDS.release,
    version: '2.4',
    targetDate: null,
    date: null,
    status: 'OPEN',
    verdict: 'NOT_TESTED',
    epics: [],
    ...overrides,
  };
}

export function roadmapLane(
  overrides: Partial<Schemas['RoadmapLane']> = {},
): Schemas['RoadmapLane'] {
  return { stack: stackRef(), releases: [], ...overrides };
}

/**
 * No lanes by default — the state of a project whose Manager removed every stack. A new project
 * starts with "Main" (plan 036), so a test of the ordinary roadmap passes a lane.
 */
export function roadmap(overrides: Partial<Schemas['Roadmap']> = {}): Schemas['Roadmap'] {
  return { lanes: [], unscheduled: [], ...overrides };
}

export function issueRef(overrides: Partial<Schemas['IssueRef']> = {}): Schemas['IssueRef'] {
  return { key: 'ACME-118', title: 'Sign-out clears the session', typeLevel: 'STORY', ...overrides };
}

/** The three `last*` members are required and nullable together — a case never executed is three nulls. */
export function issueTestCase(
  overrides: Partial<Schemas['IssueTestCase']> = {},
): Schemas['IssueTestCase'] {
  return {
    caseId: IDS.case,
    caseKey: 'TC-42',
    title: 'Login works',
    lastResultKind: null,
    lastExecutedAt: null,
    lastReleaseVersion: null,
    ...overrides,
  };
}

/* --------------------------------------------- case suggestions (plan 047) ---- */

/** A waiting suggestion of an existing case. */
export function caseSuggestion(
  overrides: Partial<Schemas['CaseSuggestion']> = {},
): Schemas['CaseSuggestion'] {
  return {
    id: 'sg-1',
    caseId: IDS.case,
    caseKey: 'TC-42',
    caseTitle: 'Login works',
    reason: 'It checks the behaviour the issue changes.',
    createdAt: NOW,
    createdBy: userRef(),
    ...overrides,
  };
}

export function caseSuggestionsOutcome(
  overrides: Partial<Schemas['CaseSuggestionsOutcome']> = {},
): Schemas['CaseSuggestionsOutcome'] {
  return { items: [{ caseKey: 'TC-42', added: true, skipped: null }], ...overrides };
}

/** An issue with no area, no sheet and nothing linked, decided or proposed. */
export function caseSuggestionMaterial(
  overrides: Partial<Schemas['CaseSuggestionMaterial']> = {},
): Schemas['CaseSuggestionMaterial'] {
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    type: issueType(),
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
  };
}

export function caseSuggestionRequest(
  overrides: Partial<Schemas['CaseSuggestionRequest']> = {},
): Schemas['CaseSuggestionRequest'] {
  return { jobId: 'job-1', ...overrides };
}

/** A linked case with no result for the release: the five result members are null together. */
export function releaseCase(
  overrides: Partial<Schemas['ReleaseCase']> = {},
): Schemas['ReleaseCase'] {
  return {
    caseId: IDS.case,
    caseKey: 'TC-42',
    title: 'Login works',
    lifecycleStatus: 'APPROVED',
    outcome: 'NOT_RUN',
    statusKind: null,
    runId: null,
    runKey: null,
    executedBy: null,
    executedAt: null,
    ...overrides,
  };
}

export function releaseIssueCases(
  overrides: Partial<Schemas['ReleaseIssueCases']> = {},
): Schemas['ReleaseIssueCases'] {
  return { cases: [], suggestedResult: null, openRun: null, ...overrides };
}

/** Nothing linked and nothing to review. */
export function caseCounts(
  overrides: Partial<Schemas['CaseCounts']> = {},
): Schemas['CaseCounts'] {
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
  };
}

/* ---------------------------------------------------------- tracker imports ---- */

/**
 * One row of `tcms import list` — a completed run with nothing dropped.
 *
 * `droppedFieldCount` is zero by default for the file's own rule (an *empty* resource, not a rich
 * one), and a test that is about the dropped list says so rather than inheriting one.
 */
export function importRunSummary(
  overrides: Partial<Schemas['ImportRunSummary']> = {},
): Schemas['ImportRunSummary'] {
  return {
    id: IDS.importRun,
    provider: 'JIRA_CLOUD',
    siteUrl: 'https://northwind.atlassian.net',
    sourceProjectKey: 'PROJ',
    status: 'COMPLETED',
    startedAt: NOW,
    issuesImported: 0,
    statusesMapped: 0,
    labelsCreated: 0,
    droppedFieldCount: 0,
    ...overrides,
  };
}

export function droppedField(
  overrides: Partial<Schemas['DroppedField']> = {},
): Schemas['DroppedField'] {
  return {
    name: 'Story Points',
    fieldType: 'number',
    valueCount: 0,
    reason: 'This product has no estimate field.',
    ...overrides,
  };
}

export function appliedStatusMapping(
  overrides: Partial<Schemas['AppliedStatusMapping']> = {},
): Schemas['AppliedStatusMapping'] {
  return {
    sourceStatusName: 'In Progress',
    targetStatusId: 'is-2',
    targetStatusName: 'In Progress',
    targetStatusKind: 'IN_PROGRESS',
    issueCount: 0,
    ...overrides,
  };
}

/** Unmatched by default: `userId` and `userName` are null together, which is the pair D-j creates. */
export function importedPerson(
  overrides: Partial<Schemas['ImportedPerson']> = {},
): Schemas['ImportedPerson'] {
  return { sourceName: 'jsmith', matched: false, userId: null, userName: null, ...overrides };
}

/** The whole report. `startedBy` is a `UserRef` here; null is the run nobody still resolves for. */
export function importRun(overrides: Partial<Schemas['ImportRun']> = {}): Schemas['ImportRun'] {
  return {
    id: IDS.importRun,
    projectId: IDS.project,
    provider: 'JIRA_CLOUD',
    siteUrl: 'https://northwind.atlassian.net',
    accountEmail: null,
    sourceProjectKey: 'PROJ',
    status: 'COMPLETED',
    startedAt: NOW,
    finishedAt: null,
    startedBy: userRef(),
    issuesImported: 0,
    releasesCreated: 0,
    commentsImported: 0,
    labelsCreated: 0,
    droppedValueCount: 0,
    labelPerSprint: false,
    backlogOrderPreserved: false,
    failureReason: null,
    droppedFields: [],
    statusMapping: [],
    people: [],
    ...overrides,
  };
}

export function caseVerification(
  overrides: Partial<Schemas['CaseVerification']> = {},
): Schemas['CaseVerification'] {
  return { caseId: IDS.case, issues: [], ...overrides };
}

/* --------------------------------------------------------------------- time ---- */

/**
 * A period nobody has submitted, which is the state every screen opens in.
 *
 * `entries` is empty and `approvedHours` is 0 for the reason the header gives: the defaults are
 * the server's answer for an EMPTY resource. A test that turns on an entry names one, and a test
 * that turns on approval names the state — the contract carries approved and pending apart (016
 * D-d) precisely so neither can be inferred from the other.
 */
export function timesheetPeriod(
  overrides: Partial<Schemas['TimesheetPeriod']> = {},
): Schemas['TimesheetPeriod'] {
  return {
    id: IDS.period,
    personId: IDS.user,
    personName: 'Ana Engineer',
    startsOn: '2026-09-01',
    endsOn: '2026-09-15',
    state: 'OPEN',
    loggedHours: 0,
    approvedHours: 0,
    submittedAt: null,
    decidedAt: null,
    decidedByName: null,
    decisionNote: null,
    editable: true,
    entries: [],
    ...overrides,
  };
}

/** An entry against an issue. `subject` is absent for MEETING, LEAVE, TRAINING and INTERNAL. */
export function timeEntry(overrides: Partial<Schemas['TimeEntry']> = {}): Schemas['TimeEntry'] {
  return {
    id: IDS.timeEntry,
    periodId: IDS.period,
    subjectType: 'ISSUE',
    subject: {
      issueId: 'i-1',
      issueKey: 'ACME-124',
      title: 'Address validation',
      typeLevel: 'TASK',
      projectId: IDS.project,
      projectName: 'Acme Storefront',
    },
    spentOn: '2026-09-01',
    hours: 2,
    note: null,
    editable: true,
    ...overrides,
  };
}

/** One person in the approval queue — the period, plus the per-project totals the screen shows. */
export function timesheetQueueEntry(
  overrides: Partial<Schemas['TimesheetQueueEntry']> = {},
): Schemas['TimesheetQueueEntry'] {
  return { period: timesheetPeriod(), projectTotals: [], ...overrides };
}

/**
 * The issue grain. `estimateHours` defaults to null — nobody estimated — which is a real state and
 * not zero, the same distinction `readinessSummary` keeps for an untested release.
 */
export function timeRollup(overrides: Partial<Schemas['TimeRollup']> = {}): Schemas['TimeRollup'] {
  return { issueKey: 'ACME-118', estimateHours: null, approvedHours: 0, pendingHours: 0, ...overrides };
}

export function epicTimeRollup(
  overrides: Partial<Schemas['EpicTimeRollup']> = {},
): Schemas['EpicTimeRollup'] {
  return {
    epicKey: 'ACME-100',
    estimateHours: 0,
    approvedHours: 0,
    pendingHours: 0,
    children: [],
    ...overrides,
  };
}

/* ----------------------------------------------------------------- staffing ---- */

/**
 * Contracted hours, and the one value here that is not the emptiest the contract admits.
 *
 * `weeklyHours: 40` rather than zero: a profile exists to record contracted hours, and nobody is
 * contracted for none. The absence that matters is the **missing profile**, which is
 * `personCapacity({ profile: null, … })` below — a different state, and the one that must never
 * render as `0h` or as an invented 40 (017 correction 4).
 */
export function personProfile(
  overrides: Partial<Schemas['PersonProfile']> = {},
): Schemas['PersonProfile'] {
  return {
    personId: IDS.user,
    weeklyHours: 40,
    jobTitle: null,
    location: null,
    experienceSince: null,
    experienceYears: null,
    ...overrides,
  };
}

export function skill(overrides: Partial<Schemas['Skill']> = {}): Schemas['Skill'] {
  return { id: IDS.skill, name: 'Playwright', ...overrides };
}

/** A whole day off. `member.html`'s *half day* is `dayFraction: 0.5`, named by the test about it. */
export function absence(overrides: Partial<Schemas['Absence']> = {}): Schemas['Absence'] {
  return {
    id: IDS.absence,
    personId: IDS.user,
    startsOn: '2026-08-29',
    endsOn: '2026-08-29',
    kind: 'LEAVE',
    dayFraction: 1,
    note: null,
    ...overrides,
  };
}

export function allocation(overrides: Partial<Schemas['Allocation']> = {}): Schemas['Allocation'] {
  return {
    id: IDS.allocation,
    projectId: IDS.project,
    personId: IDS.user,
    person: userRef(),
    percent: 50,
    startsOn: '2026-09-01',
    endsOn: '2026-11-30',
    note: null,
    ...overrides,
  };
}

/**
 * One person with a profile and nothing allocated.
 *
 * `utilisationPercent: null` is the default rather than a scenario: allocated capacity is zero, and
 * 017 D-i is explicit that `0%` would claim this person is idle where the true statement is that
 * nobody has planned their time. The no-profile state nulls five figures together, because the
 * server sends them together.
 */
export function personCapacity(
  overrides: Partial<Schemas['PersonCapacity']> = {},
): Schemas['PersonCapacity'] {
  return {
    person: userRef(),
    profile: personProfile(),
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
  };
}

/** The company view. `overAllocated` is a served subset, never a client-side filter of `people`. */
export function staffingCapacityView(
  overrides: Partial<Schemas['StaffingCapacityView']> = {},
): Schemas['StaffingCapacityView'] {
  return { from: '2026-09-01', to: '2026-11-30', people: [], overAllocated: [], ...overrides };
}

/** The caller's own capacity (017 D-m) — the one staffing read with no staffing key on it. */
export function selfCapacity(
  overrides: Partial<Schemas['SelfCapacity']> = {},
): Schemas['SelfCapacity'] {
  return {
    from: '2026-09-01',
    to: '2026-09-15',
    capacityHours: 80,
    absenceHours: 0,
    allocatedPercent: 0,
    hasProfile: true,
    ...overrides,
  };
}

/** This project's staffing. No row names another project (017 D-f). */
export function projectStaffingView(
  overrides: Partial<Schemas['ProjectStaffingView']> = {},
): Schemas['ProjectStaffingView'] {
  return { from: '2026-09-01', to: '2026-11-30', allocations: [], people: [], ...overrides };
}

/**
 * A page of anything, with the `PageMeta` the contract puts in front of every list.
 *
 * `total` defaults to the number of items rather than to zero: a page claiming a total of 0 while
 * carrying rows is a body the server cannot send, and it is the kind of thing a hand-written literal
 * gets wrong in exactly the direction that makes a paging assertion pass.
 */
export function page<T>(
  items: T[],
  overrides: { page?: number; size?: number; total?: number } = {},
): { page: number; size: number; total: number; items: T[] } {
  return {
    page: overrides.page ?? 0,
    size: overrides.size ?? 20,
    total: overrides.total ?? items.length,
    items,
  };
}

/** The cases list, which is a page plus the facet block the grid's filters read. */
export function casePage(
  items: Schemas['TestCaseSummary'][],
  overrides: { page?: number; size?: number; total?: number } = {},
): ReturnType<typeof page<Schemas['TestCaseSummary']>> & { facets: Schemas['Facet'][] } {
  return { ...page(items, overrides), facets: [] };
}

/**
 * A client organisation.
 *
 * No rate, no cost and no hours figure — none is on this schema and none is on any other in the
 * `clients` tag. What a client's work is worth is M8's, gated on `billing:*` and `ratecard:read`
 * (scope §7).
 */
export function client(overrides: Partial<Schemas['Client']> = {}): Schemas['Client'] {
  return {
    id: IDS.client,
    name: 'Acme Retail',
    location: 'Stockholm',
    industry: 'retail',
    notes: null,
    status: 'ACTIVE',
    accountManager: null,
    projectCount: 0,
    contactCount: 0,
    createdAt: NOW,
    ...overrides,
  };
}

/** The two fields a project card, an overview chip or a picker option renders. */
export function clientRef(overrides: Partial<Schemas['ClientRef']> = {}): Schemas['ClientRef'] {
  return { id: IDS.client, name: 'Acme Retail', ...overrides };
}

/** A person to talk to, and **not an account** — there is no `userId` on this shape (scope D1). */
export function clientContact(
  overrides: Partial<Schemas['ClientContact']> = {},
): Schemas['ClientContact'] {
  return {
    id: IDS.clientContact,
    name: 'Hanna Lund',
    role: 'Product owner',
    email: 'hanna.lund@acme.test',
    phone: '+46 8 555 0142',
    ...overrides,
  };
}

/** A project on the client page — the four fields `Project` already carries, and no more. */
export function clientProject(
  overrides: Partial<Schemas['ClientProject']> = {},
): Schemas['ClientProject'] {
  return { id: IDS.project, key: 'ACME', name: 'Acme Storefront', archived: false, ...overrides };
}

/**
 * `client.html` in one document. `projects` and `contacts` default to empty, per this module's
 * rule that a factory's defaults are the server's answer for an **empty** resource: a client
 * recorded a minute ago has neither.
 */
export function clientDetail(
  overrides: Partial<Schemas['ClientDetail']> = {},
): Schemas['ClientDetail'] {
  return { client: client(), contacts: [], projects: [], ...overrides };
}

/**
 * A monetary figure and its currency, **always together** (019 D-l).
 *
 * There is deliberately no helper that sums two of these. A company with a EUR client and a CHF
 * client has no single total, and every company-level figure on this surface is an array of these
 * rather than one of them.
 */
export function money(overrides: Partial<Schemas['Money']> = {}): Schemas['Money'] {
  return { amount: 0, currency: 'EUR', ...overrides };
}

/** One rate-card entry. `ALL_ROLES` by default — the least specific rung of the ladder (019 D-d). */
export function rateCardEntry(
  overrides: Partial<Schemas['RateCardEntry']> = {},
): Schemas['RateCardEntry'] {
  return {
    id: IDS.rateCardEntry,
    scope: 'ALL_ROLES',
    personId: null,
    roleId: null,
    hourlyRate: 90,
    effectiveFrom: '2026-01-01',
    appliesTo: 'All roles',
    ...overrides,
  };
}

/** One card per client. `entries` defaults to empty — a card set a minute ago has none. */
export function rateCard(overrides: Partial<Schemas['RateCard']> = {}): Schemas['RateCard'] {
  return { id: IDS.rateCard, client: clientRef(), currency: 'EUR', entries: [], ...overrides };
}

/**
 * A client and its card, **or a client and `null`** — `billing.html`'s *no rate card yet* row.
 * The default is `null`, because that is the state every new client is in.
 */
export function rateCardSlot(
  overrides: Partial<Schemas['RateCardSlot']> = {},
): Schemas['RateCardSlot'] {
  return { client: clientRef(), card: null, ...overrides };
}

/**
 * The money view of a budget, gated on `billing:read`. `HOURS` by default, no client, nothing
 * priced — `billing.html`'s internal-project row, which nothing may mark as deficient (019 D-p).
 */
export function budget(overrides: Partial<Schemas['Budget']> = {}): Schemas['Budget'] {
  return {
    projectId: IDS.project,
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
  };
}

/**
 * The **project-scope** burn — no amount member and no currency member at all (019 D-h).
 * `basis: null` by default: a project with no budget, which is a state and not an error.
 */
export function budgetBurn(overrides: Partial<Schemas['BudgetBurn']> = {}): Schemas['BudgetBurn'] {
  return { basis: null, budgetHours: null, approvedHours: 0, burnPercent: null, ...overrides };
}

/** A draft by default: no number, no issue stamp, nothing on it that only issuing writes. */
export function invoice(overrides: Partial<Schemas['Invoice']> = {}): Schemas['Invoice'] {
  return {
    id: IDS.invoice,
    number: null,
    client: clientRef(),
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
  };
}

/** One project, one rate, the hours at it. */
export function invoiceLine(
  overrides: Partial<Schemas['InvoiceLine']> = {},
): Schemas['InvoiceLine'] {
  return {
    projectId: IDS.project,
    projectName: 'Acme Storefront',
    appliesTo: 'All roles',
    scope: 'ALL_ROLES',
    hours: 0,
    rate: 0,
    amount: money(),
    ...overrides,
  };
}

/**
 * One approved hour behind a line. `periodApprovedBy` is who decided that person's **period** —
 * not who approved this project's hours, and the difference is 019 D-f.
 */
export function invoiceEntry(
  overrides: Partial<Schemas['InvoiceEntry']> = {},
): Schemas['InvoiceEntry'] {
  return {
    timeEntryId: IDS.timeEntry,
    spentOn: '2026-09-02',
    personName: 'Mira Sund',
    hours: 0,
    subjectKey: 'ACME-122',
    subjectTitle: 'Card capture',
    periodApprovedAt: '2026-09-03T08:00:00Z',
    periodApprovedBy: 'Rae Lindqvist',
    ...overrides,
  };
}

/** Hours that are not on a line, counted and named. Never silently dropped (019 D-g). */
export function excludedHours(
  overrides: Partial<Schemas['ExcludedHours']> = {},
): Schemas['ExcludedHours'] {
  return { reason: 'NOT_APPROVED', hours: 0, detail: '', ...overrides };
}

/**
 * `invoice.html` in one document. Every array defaults to empty, `excluded` included — an empty
 * `excluded` means every approved hour in the period is on a line, which is a real answer.
 */
export function invoiceDetail(
  overrides: Partial<Schemas['InvoiceDetail']> = {},
): Schemas['InvoiceDetail'] {
  return {
    invoice: invoice(),
    billTo: null,
    termsDays: 30,
    lines: [],
    entries: [],
    excluded: [],
    budgetEffect: [],
    ...overrides,
  };
}

/** A cost recorded against a project, and never an invoice line (019 D-j). */
export function expense(overrides: Partial<Schemas['Expense']> = {}): Schemas['Expense'] {
  return {
    id: IDS.expense,
    projectId: IDS.project,
    projectName: 'Acme Storefront',
    incurredOn: '2026-09-02',
    description: 'Device lab hire',
    amount: money(),
    ...overrides,
  };
}

/** One row of `client.html`'s hours-and-invoices table. Unbilled by default. */
export function clientBillingRow(
  overrides: Partial<Schemas['ClientBillingRow']> = {},
): Schemas['ClientBillingRow'] {
  return {
    periodLabel: 'Sep 2026',
    periodStart: '2026-09-01',
    projectId: IDS.project,
    projectName: 'Acme Storefront',
    approvedHours: 0,
    invoiceId: null,
    invoiceNumber: null,
    invoiceStatus: null,
    amount: null,
    ...overrides,
  };
}

/**
 * `client.html`'s two tiles and the table under them.
 *
 * **`amountsVisible` defaults to `false`** — the Account Manager's view, which is the one the value
 * column must be *absent* from rather than empty (019 D-i).
 */
export function clientBillingSummary(
  overrides: Partial<Schemas['ClientBillingSummary']> = {},
): Schemas['ClientBillingSummary'] {
  return {
    amountsVisible: false,
    approvedHoursToDate: 0,
    approvedHoursThisQuarter: 0,
    invoiceCount: 0,
    lastIssuedAt: null,
    rows: [],
    ...overrides,
  };
}

/** `billing.html`'s four tiles. Empty arrays mean nothing issued and nothing draftable. */
export function billingSummary(
  overrides: Partial<Schemas['BillingSummary']> = {},
): Schemas['BillingSummary'] {
  return {
    invoicedYearToDate: [],
    draftableNow: [],
    unapprovedHours: 0,
    clientsBilled: 0,
    ...overrides,
  };
}

/**
 * Delivery analytics (020, M9) — three reports, and every one of them defaults to **sufficient**.
 *
 * The insufficient case is what these exist to let a test *ask for*: `burnUpReport({ sufficiency:
 * reportSufficiency({ sufficient: false, reason: '…' }) })` is the shape a client must read as "this
 * cannot be drawn and here is why" rather than as an empty series. It is a 200, not an error — a
 * well-formed question about a project with three issues deserves a true statement about what can be
 * said (020 D-e).
 */
export function reportSufficiency(
  overrides: Partial<Schemas['ReportSufficiency']> = {},
): Schemas['ReportSufficiency'] {
  return {
    sufficient: true,
    reason: null,
    issuesConsidered: 27,
    ...overrides,
  };
}

/**
 * The mockup's numbers: 27 counted, 21 done, and **4 assigned after 2.4 was created** — the one
 * figure in this chart that cannot be reconstructed after the fact (009 review R12).
 */
export function burnUpReport(
  overrides: Partial<Schemas['BurnUpReport']> = {},
): Schemas['BurnUpReport'] {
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
    sufficiency: reportSufficiency(),
    ...overrides,
  };
}

/**
 * Four bands, ordered `count` descending then alphabetically — the order the server serves, and the
 * order a test asserting determinism expects. `measuredFrom` is `CREATED` and there is no other
 * value to give it (020 D-c): this product records no moment at which work started.
 */
export function cycleTimeReport(
  overrides: Partial<Schemas['CycleTimeReport']> = {},
): Schemas['CycleTimeReport'] {
  return {
    measuredFrom: 'CREATED',
    windowDays: 90,
    bands: [
      { typeName: 'Task', count: 41, medianDays: 1.8, p90Days: 4 },
      { typeName: 'Story', count: 18, medianDays: 6.2, p90Days: 14 },
      { typeName: 'Bug', count: 9, medianDays: 3.1, p90Days: 9 },
      { typeName: 'Spike', count: 3, medianDays: 4, p90Days: 7 },
    ],
    sufficiency: reportSufficiency({ issuesConsidered: 71 }),
    ...overrides,
  };
}

/**
 * `beforeCurrentStatus` shrinks to **zero at the newest point**, which is the property that makes
 * the fourth band honest rather than a fourth status (020 D-d). A fixture whose last point carried a
 * non-zero one would describe something the server cannot produce.
 */
export function cumulativeFlowReport(
  overrides: Partial<Schemas['CumulativeFlowReport']> = {},
): Schemas['CumulativeFlowReport'] {
  return {
    windowWeeks: 12,
    points: [
      { date: '2026-06-15', notStarted: 14, inFlight: 4, done: 2, beforeCurrentStatus: 7 },
      { date: '2026-08-03', notStarted: 9, inFlight: 5, done: 11, beforeCurrentStatus: 2 },
      { date: '2026-09-01', notStarted: 3, inFlight: 5, done: 19, beforeCurrentStatus: 0 },
    ],
    sufficiency: reportSufficiency(),
    ...overrides,
  };
}

/** A pack (plan 044): "No area", one part, nobody's, no note and no issues. */
export function releasePack(overrides: Partial<Schemas['ReleasePack']> = {}): Schemas['ReleasePack'] {
  return {
    releaseId: IDS.release,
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
  };
}

/** An issue of a pack, with no entry written. */
export function packIssue(overrides: Partial<Schemas['PackIssue']> = {}): Schemas['PackIssue'] {
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    testState: 'TO_TEST',
    mustTest: false,
    needs: [],
    failed: null,
    entry: null,
    checks: [],
    run: null,
    ...overrides,
  };
}

/** A drafted entry: written with a token, held by nobody, with no open question. */
export function packEntry(overrides: Partial<Schemas['PackEntry']> = {}): Schemas['PackEntry'] {
  return {
    body: '**Was**\nSigned out after a restart.\n\n**Now**\nStays signed in.\n\n**Example**\nana@acme.test reopens the browser.\n\n**Check**\n- Stays signed in (criterion 1).\n\n**Where to see it**\n1. Sign in, close the browser, open it again.',
    questions: [],
    evidenceOnly: false,
    held: false,
    writtenBy: userRef(),
    writtenAt: NOW,
    editedBy: null,
    changedSince: false,
    beforeFix: false,
    redraftRequested: false,
    lockVersion: 0,
    noScreen: false,
    ...overrides,
  };
}

/** An open question of an entry. */
export function packQuestion(overrides: Partial<Schemas['PackQuestion']> = {}): Schemas['PackQuestion'] {
  return {
    question: 'How long is a session kept?',
    assume: 'Thirty days.',
    ...overrides,
  };
}

/** A first write of an entry: no `lockVersion`, the material as it is now. */
export function packEntryInput(overrides: Partial<Schemas['PackEntryInput']> = {}): Schemas['PackEntryInput'] {
  return {
    body: '**Was**\nSigned out after a restart.\n\n**Now**\nStays signed in.\n\n**Example**\nana@acme.test reopens the browser.\n\n**Check**\n- Stays signed in (criterion 1).\n\n**Where to see it**\n1. Sign in, close the browser, open it again.',
    questions: [],
    evidenceOnly: false,
    ...overrides,
  };
}

/** The material of a part with no issues. */
export function packMaterial(overrides: Partial<Schemas['PackMaterial']> = {}): Schemas['PackMaterial'] {
  return {
    issues: [],
    runbook: null,
    ...overrides,
  };
}

/** What one issue's entry is written from: nothing but its title, and still to write. */
export function packIssueMaterial(overrides: Partial<Schemas['PackIssueMaterial']> = {}): Schemas['PackIssueMaterial'] {
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    type: issueType(),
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
  };
}

/** A part's prompt, cut to its first line. */
export function packPrompt(overrides: Partial<Schemas['PackPrompt']> = {}): Schemas['PackPrompt'] {
  return {
    text: '# Backend 2.4 — No area',
    ...overrides,
  };
}

/** The note of "No area", cleared. */
export function packNoteInput(overrides: Partial<Schemas['PackNoteInput']> = {}): Schemas['PackNoteInput'] {
  return {
    part: 1,
    ...overrides,
  };
}

/** Every part's missing or marked entries. */
export function packWriteInput(overrides: Partial<Schemas['PackWriteInput']> = {}): Schemas['PackWriteInput'] {
  return {
    ...overrides,
  };
}

/** What a write request answers when nothing is missing or marked. */
export function packWriteResult(overrides: Partial<Schemas['PackWriteResult']> = {}): Schemas['PackWriteResult'] {
  return {
    parts: [],
    ...overrides,
  };
}

/* -------------------------------------------------- runbooks and runbook runs (045) ---- */

/** The check line of {@link packEntry}. */
export function carriedCheck(overrides: Partial<Schemas['CarriedCheck']> = {}): Schemas['CarriedCheck'] {
  return {
    issueKey: 'ACME-124',
    checkId: 'df393ac7efff68c1',
    checkText: 'Stays signed in (criterion 1).',
    ...overrides,
  };
}

/** An issue carried as a whole. */
export function carriedCheckInput(overrides: Partial<Schemas['CarriedCheckInput']> = {}): Schemas['CarriedCheckInput'] {
  return {
    issueKey: 'ACME-124',
    ...overrides,
  };
}

/** "No area", with a runbook and nothing in it. */
export function runbookSummary(overrides: Partial<Schemas['RunbookSummary']> = {}): Schemas['RunbookSummary'] {
  return {
    areaId: null,
    areaName: null,
    testCount: 0,
    lastRunAt: null,
    ...overrides,
  };
}

/** An area with no runbook yet: no notes and no tests. */
export function runbook(overrides: Partial<Schemas['Runbook']> = {}): Schemas['Runbook'] {
  return {
    areaId: null,
    areaName: null,
    notes: null,
    tests: [],
    ...overrides,
  };
}

/** Notes a person wrote. */
export function runbookNotes(overrides: Partial<Schemas['RunbookNotes']> = {}): Schemas['RunbookNotes'] {
  return {
    revisionId: 'rv-2',
    body: 'Sign in with the seeded account.',
    writtenBy: userRef(),
    writtenAt: NOW,
    byAssistant: false,
    ...overrides,
  };
}

/** A test an assistant wrote, carrying one check and never run. */
export function runbookTest(overrides: Partial<Schemas['RunbookTest']> = {}): Schemas['RunbookTest'] {
  return {
    id: 'rt-1',
    key: 'T1',
    revisionId: 'rv-1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [carriedCheck()],
    caseKeys: [],
    stackId: null,
    everyRun: false,
    retired: false,
    writtenBy: userRef(),
    writtenAt: NOW,
    byAssistant: true,
    changedSinceYourRun: false,
    lastResult: null,
    ...overrides,
  };
}

/** A first save of the notes: no `replaces`. */
export function runbookNotesInput(overrides: Partial<Schemas['RunbookNotesInput']> = {}): Schemas['RunbookNotesInput'] {
  return {
    body: 'Sign in with the seeded account.',
    ...overrides,
  };
}

/** A new test carrying nothing. */
export function runbookTestInput(overrides: Partial<Schemas['RunbookTestInput']> = {}): Schemas['RunbookTestInput'] {
  return {
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    ...overrides,
  };
}

/** One earlier text of a test. */
export function runbookRevision(overrides: Partial<Schemas['RunbookRevision']> = {}): Schemas['RunbookRevision'] {
  return {
    id: 'rv-1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [carriedCheck()],
    writtenBy: userRef(),
    writtenAt: NOW,
    byAssistant: true,
    ...overrides,
  };
}

/** A start of "No area", part 1. */
export function runStart(overrides: Partial<Schemas['RunStart']> = {}): Schemas['RunStart'] {
  return {
    part: 1,
    build: '2.4.0+118',
    environment: 'staging',
    ...overrides,
  };
}

/** Run 1 of "No area", still running. */
export function runSummary(overrides: Partial<Schemas['RunSummary']> = {}): Schemas['RunSummary'] {
  return {
    id: 'rr-1',
    number: 1,
    areaId: null,
    part: 1,
    status: 'RUNNING',
    startedBy: userRef(),
    assistant: null,
    build: '2.4.0+118',
    environment: 'staging',
    startedAt: NOW,
    finishedAt: null,
    ...overrides,
  };
}

/** {@link runSummary} with nothing reported. */
export function runbookRun(overrides: Partial<Schemas['RunbookRun']> = {}): Schemas['RunbookRun'] {
  return {
    ...runSummary(),
    releaseId: IDS.release,
    results: [],
    issues: [],
    assumptions: [],
    deviations: [],
    leftBehind: null,
    findings: [],
    ...overrides,
  };
}

/** A pass seen on screen. */
export function runResultInput(overrides: Partial<Schemas['RunResultInput']> = {}): Schemas['RunResultInput'] {
  return {
    outcome: 'PASSED',
    checked: 'SCREEN',
    observed: 'Still signed in after reopening the browser.',
    ...overrides,
  };
}

/** A pass seen on screen, with no file. */
export function runResult(overrides: Partial<Schemas['RunResult']> = {}): Schemas['RunResult'] {
  return {
    testId: 'rt-1',
    key: 'T1',
    title: 'Stays signed in after a restart',
    revisionId: 'rv-1',
    outcome: 'PASSED',
    checked: 'SCREEN',
    observed: 'Still signed in after reopening the browser.',
    attachments: [],
    recordedAt: NOW,
    carries: [carriedCheck()],
    ...overrides,
  };
}

/** A finish on the results alone. */
export function runFinish(overrides: Partial<Schemas['RunFinish']> = {}): Schemas['RunFinish'] {
  return { ...overrides };
}

/** An issue named and nothing said about it. */
export function runFinishIssue(overrides: Partial<Schemas['RunFinishIssue']> = {}): Schemas['RunFinishIssue'] {
  return {
    key: 'ACME-124',
    ...overrides,
  };
}

/** An assumption the tester did not answer. */
export function runFinishAssumption(overrides: Partial<Schemas['RunFinishAssumption']> = {}): Schemas['RunFinishAssumption'] {
  return {
    question: 'How long is a session kept?',
    assumed: 'Thirty days.',
    ...overrides,
  };
}

/** One step done differently. */
export function runDeviation(overrides: Partial<Schemas['RunDeviation']> = {}): Schemas['RunDeviation'] {
  return {
    what: 'Signed in as an administrator.',
    why: 'The tester account was locked.',
    ...overrides,
  };
}

/** A pass the run recorded. */
export function runIssue(overrides: Partial<Schemas['RunIssue']> = {}): Schemas['RunIssue'] {
  return {
    key: 'ACME-124',
    title: 'Keep me signed in',
    result: 'PASS',
    checked: 'SCREEN',
    note: null,
    notRun: [],
    waiting: null,
    recorded: true,
    resolved: false,
    ...overrides,
  };
}

/** Run 1 passed the issue and nothing waits. */
export function runMark(overrides: Partial<Schemas['RunMark']> = {}): Schemas['RunMark'] {
  return {
    runId: 'rr-1',
    number: 1,
    result: 'PASS',
    checked: 'SCREEN',
    waiting: null,
    failedRun: null,
    ...overrides,
  };
}

/** Run 1. */
export function runRef(overrides: Partial<Schemas['RunRef']> = {}): Schemas['RunRef'] {
  return {
    runId: 'rr-1',
    number: 1,
    ...overrides,
  };
}

/** An unconfirmed assumption of no one issue. */
export function runAssumption(overrides: Partial<Schemas['RunAssumption']> = {}): Schemas['RunAssumption'] {
  return {
    id: 'as-1',
    issueKey: null,
    question: 'How long is a session kept?',
    assumed: 'Thirty days.',
    answer: null,
    confirmedBy: null,
    confirmedAt: null,
    correction: null,
    ...overrides,
  };
}

/** A confirmation as the assumption stands. */
export function runAssumptionInput(overrides: Partial<Schemas['RunAssumptionInput']> = {}): Schemas['RunAssumptionInput'] {
  return { ...overrides };
}

/** The check line of the entry, carried by no test. */
export function packCheck(overrides: Partial<Schemas['PackCheck']> = {}): Schemas['PackCheck'] {
  return {
    checkId: 'df393ac7efff68c1',
    text: 'Stays signed in (criterion 1).',
    tests: [],
    ...overrides,
  };
}

/** A test that carries a check and has not run in this release. */
export function packCheckTest(overrides: Partial<Schemas['PackCheckTest']> = {}): Schemas['PackCheckTest'] {
  return {
    testId: 'rt-1',
    key: 'T1',
    title: 'Stays signed in after a restart',
    outcome: null,
    runId: null,
    runNumber: null,
    ...overrides,
  };
}

/** A runbook with no notes and no tests. */
export function runbookExcerpt(overrides: Partial<Schemas['RunbookExcerpt']> = {}): Schemas['RunbookExcerpt'] {
  return {
    notes: null,
    tests: [],
    ...overrides,
  };
}

/** A test as the writing of entries reads it. */
export function runbookExcerptTest(overrides: Partial<Schemas['RunbookExcerptTest']> = {}): Schemas['RunbookExcerptTest'] {
  return {
    key: 'T1',
    title: 'Stays signed in after a restart',
    body: 'Sign in, close the browser, open it again. Expect to be signed in.',
    carries: [carriedCheck()],
    ...overrides,
  };
}

/** What run 1 saw of the issue: one pass. */
export function runEvidence(overrides: Partial<Schemas['RunEvidence']> = {}): Schemas['RunEvidence'] {
  return {
    runId: 'rr-1',
    number: 1,
    results: [runResult()],
    ...overrides,
  };
}

// --- story refinement (plan 048) ---

/** An issue nobody has refined yet: refinable, no round, nothing waiting. */
export function refinement(overrides: Partial<Schemas['Refinement']> = {}): Schemas['Refinement'] {
  return {
    refinable: true,
    blockedBy: null,
    latest: null,
    waiting: [],
    acceptedCount: 0,
    rejectedCount: 0,
    rejected: [],
    ...overrides,
  };
}

/** A first round with no summary and no question, filed by a signed-in person. */
export function refinementRound(overrides: Partial<Schemas['RefinementRound']> = {}): Schemas['RefinementRound'] {
  return {
    proposalId: 'rp-1',
    round: 1,
    summary: null,
    questions: [],
    createdAt: NOW,
    createdBy: userRef(),
    byAssistant: false,
    ...overrides,
  };
}

/** A waiting proposed criterion. */
export function refinementItem(overrides: Partial<Schemas['RefinementItem']> = {}): Schemas['RefinementItem'] {
  return {
    id: 'ri-1',
    kind: 'CRITERION',
    title: 'A signed-out session cannot be reused',
    description: null,
    type: null,
    stack: null,
    criteria: [],
    needs: [],
    ...overrides,
  };
}

/** A need of another proposed issue. */
export function refinementNeed(overrides: Partial<Schemas['RefinementNeed']> = {}): Schemas['RefinementNeed'] {
  return {
    itemId: 'ri-2',
    issueKey: null,
    title: 'Add the sign-out endpoint',
    ...overrides,
  };
}

/** A filing that proposes nothing. */
export function refinementInput(overrides: Partial<Schemas['RefinementInput']> = {}): Schemas['RefinementInput'] {
  return {
    ...overrides,
  };
}

/** A proposed issue with its two required members. */
export function refinementIssueInput(
  overrides: Partial<Schemas['RefinementIssueInput']> = {},
): Schemas['RefinementIssueInput'] {
  return {
    typeName: 'Sub-task',
    title: 'Add the sign-out endpoint',
    ...overrides,
  };
}

/** What a filing that stored nothing answers. */
export function refinementOutcome(
  overrides: Partial<Schemas['RefinementOutcome']> = {},
): Schemas['RefinementOutcome'] {
  return {
    proposalId: null,
    round: null,
    items: [],
    ...overrides,
  };
}

/** A criterion that was stored. */
export function refinementOutcomeItem(
  overrides: Partial<Schemas['RefinementOutcomeItem']> = {},
): Schemas['RefinementOutcomeItem'] {
  return {
    kind: 'CRITERION',
    title: 'A signed-out session cannot be reused',
    added: true,
    skipped: null,
    ...overrides,
  };
}

/** One item accepted as proposed. */
export function refinementAcceptInput(
  overrides: Partial<Schemas['RefinementAcceptInput']> = {},
): Schemas['RefinementAcceptInput'] {
  return {
    items: [refinementAcceptItem()],
    ...overrides,
  };
}

/** Accepted as proposed: every other member is left out. */
export function refinementAcceptItem(
  overrides: Partial<Schemas['RefinementAcceptItem']> = {},
): Schemas['RefinementAcceptItem'] {
  return {
    itemId: 'ri-1',
    ...overrides,
  };
}

/** A need of another proposed issue, as an accept keeps it. */
export function refinementNeedInput(
  overrides: Partial<Schemas['RefinementNeedInput']> = {},
): Schemas['RefinementNeedInput'] {
  return {
    itemId: 'ri-2',
    ...overrides,
  };
}

/** An accept that added and created nothing: the items were accepted before. */
export function refinementAcceptResult(
  overrides: Partial<Schemas['RefinementAcceptResult']> = {},
): Schemas['RefinementAcceptResult'] {
  return {
    refinement: refinement(),
    created: [],
    criteriaAdded: 0,
    ...overrides,
  };
}

/** The issue one accepted item became. */
export function refinementCreated(
  overrides: Partial<Schemas['RefinementCreated']> = {},
): Schemas['RefinementCreated'] {
  return {
    itemId: 'ri-2',
    key: 'ACME-126',
    ...overrides,
  };
}

/** One item rejected. */
export function refinementRejectInput(
  overrides: Partial<Schemas['RefinementRejectInput']> = {},
): Schemas['RefinementRejectInput'] {
  return {
    itemIds: ['ri-1'],
    ...overrides,
  };
}

/** A story with nothing but its title, in a project with no active stack. */
export function refinementMaterial(
  overrides: Partial<Schemas['RefinementMaterial']> = {},
): Schemas['RefinementMaterial'] {
  return {
    key: 'ACME-124',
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
  };
}

/** One comment of the refined issue. */
export function refinementMaterialComment(
  overrides: Partial<Schemas['RefinementMaterialComment']> = {},
): Schemas['RefinementMaterialComment'] {
  return {
    author: userRef(),
    at: NOW,
    body: 'Sign-out must end every session.',
    ...overrides,
  };
}

/** The epic of a refined story. */
export function refinementMaterialParent(
  overrides: Partial<Schemas['RefinementMaterialParent']> = {},
): Schemas['RefinementMaterialParent'] {
  return {
    key: 'ACME-100',
    title: 'Accounts',
    description: null,
    ...overrides,
  };
}

/** An existing child with no stack. */
export function refinementMaterialChild(
  overrides: Partial<Schemas['RefinementMaterialChild']> = {},
): Schemas['RefinementMaterialChild'] {
  return {
    key: 'ACME-125',
    title: 'Add the sign-out button',
    typeName: 'Sub-task',
    stackName: null,
    status: 'To do',
    ...overrides,
  };
}

/** What a story breaks into. */
export function refinementAllowedType(
  overrides: Partial<Schemas['RefinementAllowedType']> = {},
): Schemas['RefinementAllowedType'] {
  return {
    name: 'Sub-task',
    needsStack: true,
    ...overrides,
  };
}

/** A linked documentation page. */
export function refinementMaterialPage(
  overrides: Partial<Schemas['RefinementMaterialPage']> = {},
): Schemas['RefinementMaterialPage'] {
  return {
    id: IDS.page,
    title: 'Sessions',
    ...overrides,
  };
}

/** Asking with no note. */
export function refinementRequestInput(
  overrides: Partial<Schemas['RefinementRequestInput']> = {},
): Schemas['RefinementRequestInput'] {
  return {
    ...overrides,
  };
}

/** The stored job. */
export function refinementRequest(
  overrides: Partial<Schemas['RefinementRequest']> = {},
): Schemas['RefinementRequest'] {
  return {
    jobId: 'aj-1',
    ...overrides,
  };
}

/* ----------------------------------------------------------- findings (046) ---- */

/** A finding as a row names it: a bug still to verify. */
export function findingMark(overrides: Partial<Schemas['FindingMark']> = {}): Schemas['FindingMark'] {
  return {
    id: 'fn-1',
    number: 1,
    releaseId: IDS.release,
    title: 'Session survives sign-out',
    kind: 'BUG',
    status: 'OPEN',
    issueKey: null,
    ...overrides,
  };
}

/** {@link findingMark} as a list shows it: only a title, so not complete. Environment and build come
 * from the run. */
export function findingSummary(
  overrides: Partial<Schemas['FindingSummary']> = {},
): Schemas['FindingSummary'] {
  return {
    ...findingMark(),
    severity: 'MEDIUM',
    missing: ['STEPS', 'ACTUAL', 'ACCOUNT', 'EVIDENCE', 'EXPECTED', 'DECIDED_BY'],
    outcome: null,
    closeReason: null,
    foundInKey: null,
    stackId: null,
    areaId: null,
    areaName: null,
    owner: userRef(),
    runId: 'rr-1',
    runNumber: 1,
    stackName: 'Backend',
    version: '2.4',
    createdAt: NOW,
    byAssistant: false,
    ...overrides,
  };
}

/** {@link findingSummary} opened: no other part of the report, no file and no note. */
export function finding(overrides: Partial<Schemas['Finding']> = {}): Schemas['Finding'] {
  return {
    ...findingSummary(),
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
    createdBy: userRef(),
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
  };
}

/** The least a report holds: its title and kind. */
export function findingReport(overrides: Partial<Schemas['FindingReport']> = {}): Schemas['FindingReport'] {
  return {
    title: 'Session survives sign-out',
    kind: 'BUG',
    ...overrides,
  };
}

/** {@link findingReport} to record against a run. */
export function findingInput(overrides: Partial<Schemas['FindingInput']> = {}): Schemas['FindingInput'] {
  return {
    ...findingReport(),
    runId: 'rr-1',
    ...overrides,
  };
}

/** {@link findingReport} replacing the report as first read. */
export function findingUpdate(overrides: Partial<Schemas['FindingUpdate']> = {}): Schemas['FindingUpdate'] {
  return {
    ...findingReport(),
    rowVersion: 1,
    ...overrides,
  };
}

/** A note a person added, naming no later run. */
export function findingNote(overrides: Partial<Schemas['FindingNote']> = {}): Schemas['FindingNote'] {
  return {
    id: 'fnn-1',
    body: 'Seen again.',
    runId: null,
    runNumber: null,
    createdBy: userRef(),
    createdAt: NOW,
    byAssistant: false,
    ...overrides,
  };
}

/** A note to add. */
export function findingNoteInput(
  overrides: Partial<Schemas['FindingNoteInput']> = {},
): Schemas['FindingNoteInput'] {
  return {
    body: 'Seen again.',
    ...overrides,
  };
}

/** Leaves the finding with no owner. */
export function findingAssign(overrides: Partial<Schemas['FindingAssign']> = {}): Schemas['FindingAssign'] {
  return {
    rowVersion: 1,
    ...overrides,
  };
}

/** Logged as a new bug, taking the finding's title and severity. */
export function findingLog(overrides: Partial<Schemas['FindingLog']> = {}): Schemas['FindingLog'] {
  return {
    rowVersion: 1,
    outcome: 'NEW_BUG',
    ...overrides,
  };
}

/** Closed as not a bug, with the reason. */
export function findingClosure(
  overrides: Partial<Schemas['FindingClosure']> = {},
): Schemas['FindingClosure'] {
  return {
    rowVersion: 1,
    reason: 'NOT_A_BUG',
    note: 'Works as written.',
    ...overrides,
  };
}

/** An open issue with a word of the finding's title. */
export function similarIssue(overrides: Partial<Schemas['SimilarIssue']> = {}): Schemas['SimilarIssue'] {
  return {
    key: 'ACME-124',
    title: 'Sign-out clears the session',
    statusName: 'To do',
    reason: 'TITLE',
    ...overrides,
  };
}

/** Nothing looks like the finding. */
export function similarToFinding(
  overrides: Partial<Schemas['SimilarToFinding']> = {},
): Schemas['SimilarToFinding'] {
  return {
    issues: [],
    findings: [],
    ...overrides,
  };
}

/** An empty page of findings. */
export function findingSummaryPage(
  overrides: Partial<Schemas['FindingSummaryPage']> = {},
): Schemas['FindingSummaryPage'] {
  return {
    items: [],
    page: 0,
    size: 50,
    total: 0,
    ...overrides,
  };
}

/* ------------------------------------------------------------- home (049) ---- */

/** A person did it. */
export function homeActor(overrides: Partial<Schemas['HomeActor']> = {}): Schemas['HomeActor'] {
  return {
    kind: 'PERSON',
    user: userRef(),
    ...overrides,
  };
}

/** A failed issue that waits on the reader. */
export function needsYouItem(overrides: Partial<Schemas['NeedsYouItem']> = {}): Schemas['NeedsYouItem'] {
  return {
    kind: 'VERDICT_FAILED',
    owner: 'YOU',
    projectId: IDS.project,
    projectKey: 'OLB',
    count: 1,
    since: NOW,
    title: 'Sign-out clears the session',
    issueKey: 'OLB-12',
    releaseId: IDS.release,
    runId: null,
    findingId: null,
    reviewId: null,
    waitingReason: null,
    ...overrides,
  };
}

/** Nothing waits. */
export function needsYou(overrides: Partial<Schemas['NeedsYou']> = {}): Schemas['NeedsYou'] {
  return {
    items: [],
    total: 0,
    ...overrides,
  };
}

/** An issue being worked, with no plain summary. */
export function homeIssue(overrides: Partial<Schemas['HomeIssue']> = {}): Schemas['HomeIssue'] {
  return {
    issueKey: 'OLB-12',
    title: 'Sign-out clears the session',
    summary: null,
    projectId: IDS.project,
    projectKey: 'OLB',
    role: 'WORKING',
    assignee: userRef(),
    blocked: false,
    ...overrides,
  };
}

/** A cut release with one issue still to test. */
export function homeRelease(overrides: Partial<Schemas['HomeRelease']> = {}): Schemas['HomeRelease'] {
  return {
    releaseId: IDS.release,
    projectId: IDS.project,
    projectKey: 'OLB',
    stackName: 'Web',
    version: '2.4',
    passed: 0,
    failed: 0,
    toTest: 1,
    inProduction: false,
    ...overrides,
  };
}

/** A runbook run that is running. */
export function homeRun(overrides: Partial<Schemas['HomeRun']> = {}): Schemas['HomeRun'] {
  return {
    runId: 'rr-1',
    releaseId: IDS.release,
    projectKey: 'OLB',
    areaName: 'Sign-in',
    part: 1,
    startedBy: userRef(),
    startedAt: NOW,
    ...overrides,
  };
}

/** An issue a person finished, with no change by AI. */
export function doneItem(overrides: Partial<Schemas['DoneItem']> = {}): Schemas['DoneItem'] {
  return {
    kind: 'ISSUE_DONE',
    projectId: IDS.project,
    projectKey: 'OLB',
    at: NOW,
    by: homeActor(),
    title: 'Sign-out clears the session',
    issueKey: 'OLB-12',
    releaseId: null,
    runId: null,
    testRunId: null,
    findingId: null,
    withAi: false,
    ...overrides,
  };
}

/** One finished AI job. */
export function aiWorkDone(overrides: Partial<Schemas['AiWorkDone']> = {}): Schemas['AiWorkDone'] {
  return {
    projectId: IDS.project,
    projectKey: 'OLB',
    jobKind: 'story.refine',
    count: 1,
    ...overrides,
  };
}

/** A digest of one day, written by the server agent. */
export function digest(overrides: Partial<Schemas['Digest']> = {}): Schemas['Digest'] {
  return {
    projectId: IDS.project,
    projectKey: 'OLB',
    body: 'OLB-12 was finished by Ana Engineer.',
    periodFrom: '2026-08-07T09:00:00Z',
    periodTo: NOW,
    writtenAt: NOW,
    payer: 'SERVER_AGENT',
    writtenBy: userRef(),
    ...overrides,
  };
}

/** What the digest job writes. */
export function digestInput(overrides: Partial<Schemas['DigestInput']> = {}): Schemas['DigestInput'] {
  return {
    body: 'OLB-12 was finished by Ana Engineer.',
    periodFrom: '2026-08-07T09:00:00Z',
    periodTo: NOW,
    ...overrides,
  };
}

/** An empty request: the last 7 days. */
export function digestRequestInput(
  overrides: Partial<Schemas['DigestRequestInput']> = {},
): Schemas['DigestRequestInput'] {
  return {
    ...overrides,
  };
}

/** Nothing in progress, nothing done in the last 7 days, no digest. */
export function homeActivity(overrides: Partial<Schemas['HomeActivity']> = {}): Schemas['HomeActivity'] {
  return {
    from: '2026-08-02T00:00:00Z',
    to: NOW,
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
  };
}

/** No change, so no percent: null, which is not 0. */
export function changeCounts(overrides: Partial<Schemas['ChangeCounts']> = {}): Schemas['ChangeCounts'] {
  return {
    ai: 0,
    people: 0,
    automatic: 0,
    percent: null,
    ...overrides,
  };
}

/** One week with no change. */
export function shareWeek(overrides: Partial<Schemas['ShareWeek']> = {}): Schemas['ShareWeek'] {
  return {
    weekStart: '2026-08-03',
    counts: changeCounts(),
    ...overrides,
  };
}

/** The 12 weeks the contract serves, oldest first. */
function twelveShareWeeks(): Schemas['ShareWeek'][] {
  return Array.from({ length: 12 }, (_, index) =>
    shareWeek({
      weekStart: new Date(Date.UTC(2026, 7, 3 - (11 - index) * 7)).toISOString().slice(0, 10),
    }),
  );
}

/** Day 1 of measuring. */
export function baseline(overrides: Partial<Schemas['Baseline']> = {}): Schemas['Baseline'] {
  return {
    day: 1,
    counts: null,
    ...overrides,
  };
}

/** A project with no change yet. */
export function projectAiShare(
  overrides: Partial<Schemas['ProjectAiShare']> = {},
): Schemas['ProjectAiShare'] {
  return {
    projectId: IDS.project,
    projectKey: 'OLB',
    last30Days: changeCounts(),
    weeks: twelveShareWeeks(),
    baseline: baseline(),
    ...overrides,
  };
}

/** No change in any project, and no project row. */
export function aiShare(overrides: Partial<Schemas['AiShare']> = {}): Schemas['AiShare'] {
  return {
    last30Days: changeCounts(),
    weeks: twelveShareWeeks(),
    projects: [],
    ...overrides,
  };
}

// --- sprint and testing workspace (plan 051) ---

/** A failed issue that waits on the reader, as Today reads it: no cases to run. */
export function todayItem(overrides: Partial<Schemas['TodayItem']> = {}): Schemas['TodayItem'] {
  return {
    ...needsYouItem(),
    kind: 'VERDICT_FAILED',
    tier: 2,
    stackName: 'Web',
    releaseVersion: '2.4',
    targetDate: null,
    casesToRun: null,
    estimatedSec: null,
    testRunId: null,
    ...overrides,
  };
}

/** Nothing is next. */
export function today(overrides: Partial<Schemas['Today']> = {}): Schemas['Today'] {
  return {
    nextUp: null,
    yours: [],
    open: [],
    yoursTotal: 0,
    openTotal: 0,
    ...overrides,
  };
}

/** A linked case with no result for the release: the result members are null together. */
export function proofCase(overrides: Partial<Schemas['ProofCase']> = {}): Schemas['ProofCase'] {
  return {
    caseId: IDS.case,
    caseKey: 'TC-42',
    title: 'Login works',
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
  };
}

/** A counted issue with no linked case. */
export function proofIssue(overrides: Partial<Schemas['ProofIssue']> = {}): Schemas['ProofIssue'] {
  return {
    key: 'OLB-12',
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
  };
}

export function proofTotals(
  overrides: Partial<Schemas['ProofTotals']> = {},
): Schemas['ProofTotals'] {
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
  };
}

/** An open release with no counted issue, so not tested. */
export function releaseProof(
  overrides: Partial<Schemas['ReleaseProof']> = {},
): Schemas['ReleaseProof'] {
  return {
    releaseId: IDS.release,
    projectId: IDS.project,
    stackId: IDS.stack,
    stackName: 'Web',
    version: '2.4',
    status: 'OPEN',
    targetDate: null,
    openedAt: NOW,
    verdict: 'NOT_TESTED',
    totals: proofTotals(),
    issues: [],
    ...overrides,
  };
}

/** An issue targeted at the release. */
export function releaseChange(
  overrides: Partial<Schemas['ReleaseChange']> = {},
): Schemas['ReleaseChange'] {
  return {
    kind: 'ISSUE_ADDED',
    at: NOW,
    by: homeActor(),
    issueKey: 'OLB-12',
    caseKey: null,
    title: 'Sign-out clears the session',
    ...overrides,
  };
}

/** Nothing changed since the previous working day. */
export function releaseChanges(
  overrides: Partial<Schemas['ReleaseChanges']> = {},
): Schemas['ReleaseChanges'] {
  return {
    from: '2026-08-07T00:00:00Z',
    to: NOW,
    items: [],
    total: 0,
    ...overrides,
  };
}
