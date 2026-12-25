/**
 * Plan 046, task Q4: the web journeys J1–J4 and the run page half of AC17
 * (`docs/specs/2026-12-20-findings-design.md` `## Experience`; test plan
 * `docs/test-plans/046-findings.md`, TP-001–006). The reports, keys and rulings are the worked values
 * of `docs/test-cases/046-findings.md` (FI-12, FI-14, T4, F1, F2, F4, TC-FND-001–007).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * The doubles stand in for the server, so every state they serve is staged, never decided here.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * - a finding under a release row or in the run's findings is a link whose name holds its title;
 * - the report's fields are textboxes named for their parts ("Account", "Expected", "Decided by"), and
 *   a new finding's are open for typing without **Edit** being pressed;
 * - a new finding takes its title from the test, what happened from what was seen, and found in from
 *   the issue the test carries; once saved it has its own address;
 * - **It is a bug** and **Not a bug** open a form in place or in a dialog; the first is saved by a
 *   button whose name starts with "Save", the second takes one reason textbox and a button whose name
 *   starts with "Save", "Confirm", "Close finding", "Close as" or "Not a bug";
 * - the outcomes are radios named "New bug", "<KEY> still fails" and "Already known", the surfaces
 *   radios named "Screen checked" and "API only";
 * - in the dialog the new bug's title, priority and area are controls named "Title", "Priority" and
 *   "Area", and priority, stack and area are native selects, as everywhere else in the app.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { act, useEffect } from 'react'
import { useLocation, useNavigate, type NavigateFunction } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  ClassificationDimension,
  Finding,
  FindingClosure,
  FindingInput,
  FindingLog,
  FindingMark,
  FindingUpdate,
  Issue,
  ReleaseContents,
  ReleaseIssue,
  RunbookRun,
  RunResult,
  SimilarToFinding,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aCarriedCheck,
  aFinding,
  aFindingMark,
  aFindingSummaryPage,
  aPackPrompt,
  aProject,
  aProjectWorkflow,
  aRelease,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleasePack,
  aReleaseReadiness,
  aReleaseTesting,
  aRunbook,
  aRunbookRun,
  aRunbookTest,
  aRunResult,
  aRunSummary,
  aServerAgent,
  aSimilarIssue,
  aSimilarToFinding,
  aStack,
  aStackRef,
  aStatusRef,
  aTestVerdictSummary,
  aUserRef,
  anAiJobPage,
  anAssistStatus,
  anAttachment,
  anIssue,
  anIssueType,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.setConfig({ testTimeout: 60_000 })

const RELEASE_ROUTE = '/projects/p1/releases/rel1'
const FINDINGS_ROUTE = `${RELEASE_ROUTE}/findings`
const RUN_ROUTE = `${RELEASE_ROUTE}/runs/rr1`

const AT = '2026-12-22T09:00:00Z'
const LATER = '2026-12-22T10:15:00Z'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })

const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })
const WORKING = aStatusRef({ id: 's-working', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' })

const STORY_TITLE = 'Refund a card payment'
const TEST_TITLE = 'Refund above the limit'
const OBSERVED = 'The refund is sent at once; no second approver is asked.'
const BUG_TITLE = 'Refund above the limit asks no second approver'
const QUESTION_TITLE = 'A refund of 0.00 EUR is accepted'
const STILL_TITLE = 'Split payment refund total is wrong'
const ACCOUNT = 'tester.anna, payment PAY-881'
const STEPS = '1. Sign in as tester.anna and open payment PAY-881.\n2. Refund 512.00 EUR.\n3. Press Confirm.'

// The area that is wanted is never the first one listed, so a default cannot pass by position.
const AREAS: ClassificationDimension = {
  id: 'd-area',
  key: 'area',
  name: 'Area',
  cardinality: 'MULTI',
  hierarchical: false,
  locked: false,
  appliesTo: 'BOTH',
  values: [
    { id: 'a-acc', parentId: null, name: 'Accounts', path: 'a-acc', color: null },
    { id: PAYMENTS.id, parentId: null, name: PAYMENTS.name, path: PAYMENTS.id, color: null },
  ],
}

// ── run 1 of Payments ───────────────────────────────────────────────────────

const shot = (url: string) =>
  anAttachment({ id: 'att-shot', filename: 'refund-total.png', contentType: 'application/octet-stream', url })

const ran = (number: number, title: string, overrides: Partial<RunResult>): RunResult =>
  aRunResult({ testId: `rt${number}`, key: `T${number}`, title, recordedAt: AT, carries: [], ...overrides })

const carried = () =>
  aCarriedCheck({ issueKey: 'FI-12', checkText: 'A refund above 500.00 EUR asks for a second approver.' })

const RESULTS: RunResult[] = [
  ran(1, 'Fee report', { observed: 'Fee total 4.20' }),
  ran(2, 'Receipt edge cases', { outcome: 'NOT_RUN', checked: null, observed: 'No declined test card' }),
  ran(4, TEST_TITLE, {
    outcome: 'FAILED',
    observed: OBSERVED,
    attachments: [shot('/api/v1/releases/rel1/runbook-runs/rr1/attachments/att-shot/content')],
    carries: [carried()],
  }),
]

const run1 = (findings: FindingMark[] = []): RunbookRun =>
  aRunbookRun({
    ...aRunSummary({
      id: 'rr1',
      number: 1,
      areaId: PAYMENTS.id,
      part: 1,
      status: 'FINISHED',
      startedBy: NORA,
      build: '2.4.0+318',
      environment: 'stage',
      startedAt: AT,
      finishedAt: AT,
    }),
    releaseId: 'rel1',
    results: RESULTS,
    findings,
  })

// ── findings ────────────────────────────────────────────────────────────────

/** F1: a complete bug found in FI-12, recorded by somebody else, with no fix side. */
function bugFinding(overrides: Partial<Finding> = {}): Finding {
  return aFinding({
    id: 'fn1',
    number: 1,
    title: BUG_TITLE,
    severity: 'HIGH',
    missing: [],
    foundInKey: 'FI-12',
    stackId: null,
    areaId: PAYMENTS.id,
    areaName: PAYMENTS.name,
    owner: MILO,
    createdBy: MILO,
    version: '2.4.0',
    steps: STEPS,
    expected: 'A refund above 500.00 EUR asks for a second approver before it is sent.',
    decidedBy: 'FI-12 acceptance criterion 1',
    actual: OBSERVED,
    environment: 'stage',
    build: '2.4.0+318',
    account: ACCOUNT,
    testId: 'rt4',
    testKey: 'T4',
    attachments: [shot('/api/v1/releases/rel1/findings/fn1/attachments/att-shot/content')],
    ...overrides,
  })
}

/** F2: a complete question found in FI-12, with why there is no file. */
const questionFinding = (overrides: Partial<Finding> = {}): Finding =>
  bugFinding({
    id: 'fn2',
    number: 2,
    kind: 'QUESTION',
    severity: 'MEDIUM',
    title: QUESTION_TITLE,
    steps: '1. Refund 0.00 EUR on PAY-881.',
    expected: null,
    decidedBy: null,
    actual: 'The refund is accepted.',
    noFileReason: 'The API answers 200 with an empty body.',
    testId: null,
    testKey: null,
    attachments: [],
    ...overrides,
  })

/** F4: the found-in issue is itself a bug, and the report says it still fails. */
const stillFailingFinding = (overrides: Partial<Finding> = {}): Finding =>
  bugFinding({
    id: 'fn4',
    number: 4,
    severity: 'MEDIUM',
    title: STILL_TITLE,
    foundInKey: 'FI-14',
    steps: '1. Refund a split payment of 90.00 EUR.',
    expected: 'The total reads 90.00 EUR.',
    decidedBy: 'FI-14',
    actual: 'The total reads 45.00 EUR.',
    account: 'tester.anna, payment PAY-902',
    noFileReason: 'Seen on screen.',
    testId: null,
    testKey: null,
    attachments: [],
    stillFails: true,
    returnable: true,
    ...overrides,
  })

function markOf({ id, number, releaseId, title, kind, status, issueKey }: Finding): FindingMark {
  return aFindingMark({ id, number, releaseId, title, kind, status, issueKey })
}

// ── the release ─────────────────────────────────────────────────────────────

const issueRow = (overrides: Partial<ReleaseIssue> = {}) =>
  aReleaseIssue({
    key: 'FI-12',
    title: STORY_TITLE,
    areaId: PAYMENTS.id,
    status: DONE,
    testState: 'TO_TEST',
    ...overrides,
  })

function contentsOf(issue: ReleaseIssue): ReleaseContents {
  return aReleaseContents({
    releaseId: 'rel1',
    stackName: 'Backend',
    version: '2.4.0',
    status: 'CUT',
    cutAt: AT,
    cutBy: NORA,
    areas: [PAYMENTS],
    releaseAreas: [aReleaseArea({ areaId: PAYMENTS.id, owner: NORA, testState: 'IN_TEST', runCount: 1 })],
    issues: [issue],
    testing: aReleaseTesting({
      toTest: issue.testState === 'TO_TEST' ? 1 : 0,
      passed: issue.testState === 'PASSED' ? 1 : 0,
    }),
    openFindingCount: (issue.findings ?? []).filter((finding) => finding.status === 'OPEN').length,
  })
}

const foundInIssue = (overrides: Partial<Issue> = {}) =>
  anIssue({
    key: 'FI-12',
    title: STORY_TITLE,
    status: DONE,
    stackId: 'st1',
    stack: aStackRef({ id: 'st1', name: 'Backend' }),
    ...overrides,
  })

// ── the server double ───────────────────────────────────────────────────────

interface World {
  contents: ReleaseContents
  run: RunbookRun
  findings: Record<string, Finding>
  similar: SimilarToFinding
  issue: Issue
}

let world: World

function releaseRead(rest: string | undefined): unknown {
  const { status, version, cutAt, cutBy, testing } = world.contents
  if (rest === undefined) return aRelease({ id: 'rel1', status, version, cutAt, cutBy, testing })
  if (rest === '/contents') return world.contents
  if (rest === '/readiness') return aReleaseReadiness({ releaseId: 'rel1', status })
  if (rest === '/smoke-tests') return []
  if (rest === '/pack') return aReleasePack({ version, areaId: PAYMENTS.id, areaName: PAYMENTS.name, issues: [] })
  if (rest === '/pack/prompt') return aPackPrompt()
  if (rest === '/runbook-runs') {
    return [aRunSummary({ id: 'rr1', number: 1, areaId: PAYMENTS.id, status: 'FINISHED', finishedAt: AT })]
  }
  if (rest === '/runbook-runs/rr1') return world.run
  if (/^\/issues\/[^/]+\/verdicts$/.test(rest)) return []
  const findingId = /^\/findings\/([^/]+)$/.exec(rest)?.[1]
  if (findingId) return world.findings[findingId]
  if (/^\/findings\/[^/]+\/similar$/.test(rest)) return world.similar
  return undefined
}

function projectRead(rest: string): unknown {
  switch (rest) {
    case '/workflow':
      return aProjectWorkflow({ statuses: [WORKING, DONE] })
    case '/settings':
      return projectSettings({ projectId: 'p1', trackTime: false })
    case '/stacks':
      return [
        aStack({ id: 'st2', name: 'Web', position: 0, openRelease: null }),
        aStack({ id: 'st1', name: 'Backend', position: 1, openRelease: null }),
      ]
    case '/members':
      return [MILO, NORA]
    case '/classification':
      return [AREAS]
    case '/runbook':
      return aRunbook({
        areaId: PAYMENTS.id,
        areaName: PAYMENTS.name,
        tests: [aRunbookTest({ id: 'rt4', key: 'T4', title: TEST_TITLE, carries: [carried()] })],
      })
    case '/runbooks':
      return [{ areaId: PAYMENTS.id, areaName: PAYMENTS.name, testCount: 1, lastRunAt: AT }]
    case '/findings':
      return aFindingSummaryPage()
    case '/ai-jobs':
      return anAiJobPage({ items: [], total: 0 })
    case '/server-agent':
      return aServerAgent()
    case '/releases':
    case '/boards':
    case '/labels':
    case '/case-verifications':
      return []
    default:
      return undefined
  }
}

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const bare = url.pathname
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(MEMBER_KEYS, {}, url.searchParams.has('projectId') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/issues' || bare === '/issues/search') return []
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases)$/.test(bare)) return []
  if (bare === `/issues/${world.issue.key}`) return world.issue

  const release = /^\/releases\/rel1(\/.*)?$/.exec(bare)
  const project = /^\/projects\/p1(\/.+)$/.exec(bare)
  const body = release ? releaseRead(release[1]) : project ? projectRead(project[1]) : undefined
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

function serve(overrides: Partial<World> = {}) {
  world = {
    contents: contentsOf(issueRow()),
    run: run1(),
    findings: {},
    similar: aSimilarToFinding(),
    issue: foundInIssue(),
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
  }
}

/** The release page's marks follow the finding, as the server's contents would. */
function stored(finding: Finding, issue: Partial<ReleaseIssue> = {}): Finding {
  world.findings[finding.id] = finding
  world.contents = contentsOf({ ...world.contents.issues[0], ...issue, findings: [markOf(finding)] })
  return finding
}

/** A release page whose one row lists one finding. */
function releaseWith(finding: Finding, overrides: Partial<World> = {}, issue: Partial<ReleaseIssue> = {}) {
  return {
    contents: contentsOf(issueRow({ ...issue, findings: [markOf(finding)] })),
    findings: { [finding.id]: finding },
    ...overrides,
  }
}

const refusal = (status: number, detail: string, problemType: string) =>
  new ApiError(status, detail, null, null, null, null, null, null, null, problemType)

// ── the app ─────────────────────────────────────────────────────────────────

let address = ''
let navigate: NavigateFunction

function AddressProbe() {
  const { pathname, search } = useLocation()
  const go = useNavigate()
  useEffect(() => {
    address = `${pathname}${search}`
    navigate = go
  }, [pathname, search, go])
  return null
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(route: string) {
  const view = render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={NORA.id}>
                <AddressProbe />
                <AppRouter />
              </TestProviders>
            </TooltipProvider>
          </SessionRecoveryContext.Provider>
        </NotificationsProvider>
      </AnnouncerProvider>
    </ColorSchemeProvider>,
  )
  return { ...view, user: userEvent.setup() }
}

type User = ReturnType<typeof userEvent.setup>

// ── finding things ──────────────────────────────────────────────────────────

/** The text under a node, spaced element from element, without what a picker merely offers. */
function words(node: Node): string {
  if (node instanceof HTMLOptionElement) return ''
  const text =
    node.nodeType === Node.TEXT_NODE ? (node.textContent ?? '') : [...node.childNodes].map(words).join(' ')
  return text.replace(/\s+/g, ' ')
}

const said = () => words(screen.getByRole('main'))

/** The release page's one issue row. */
const row = () => screen.getByTestId('ReleaseContents.IssueRow')

async function openFromRow(user: User, title: string) {
  const marks = await waitFor(() => within(row()).getByTestId('ReleaseContents.IssueFindings'))
  await user.click(within(marks).getByRole('link', { name: new RegExp(title, 'i') }))
}

const textbox = (name: RegExp) => screen.findByRole<HTMLTextAreaElement>('textbox', { name })

/** The first of `names`, in order, that a button under `container` answers to. */
function buttonOf(container: HTMLElement, ...names: RegExp[]): HTMLElement {
  for (const name of names) {
    const [found] = within(container).queryAllByRole('button', { name })
    if (found) return found
  }
  throw new Error(`no button named ${names.join(' or ')}`)
}

/** A form opened in a dialog, or in place on the page. */
const openForm = () => screen.queryByRole('dialog') ?? document.body

// ── the verify dialog ───────────────────────────────────────────────────────

async function verify(user: User) {
  await user.click(await screen.findByTestId('Finding.VerifyButton'))
  return screen.findByRole('dialog')
}

const inDialog = () => within(screen.getByRole('dialog'))

const radio = (name: RegExp) => inDialog().getByRole('radio', { name })

const confirmButton = () => screen.getByTestId('VerifyFinding.ConfirmButton')

async function confirm(user: User) {
  await waitFor(() => expect(confirmButton()).toBeEnabled())
  await user.click(confirmButton())
}

beforeEach(() => {
  vi.restoreAllMocks()
  address = ''
})

describe('Findings (plan 046)', () => {
  it('J1 TP-001 AC2 AC6 AC8 AC12: a tester verifies a finding and logs it as a new bug', async () => {
    drivingAFailedWrite()
    const { post, put } = serve(
      releaseWith(bugFinding(), {
        similar: aSimilarToFinding({
          issues: [aSimilarIssue({ key: 'FI-21', title: 'Second approver is skipped for transfers', statusName: 'Backlog' })],
        }),
      }),
    )
    put.mockImplementation((async (path: string, body: FindingUpdate) => {
      if (path !== '/releases/rel1/findings/fn1') throw new Error(`unmocked write: ${path}`)
      return stored(
        bugFinding({ account: body.account ?? null, missing: [], rowVersion: body.rowVersion + 1 }),
      )
    }) as never)
    const { user } = open(RELEASE_ROUTE)

    await waitFor(() =>
      expect(screen.getByTestId('ReleaseContents.OpenFindingCount')).toHaveTextContent(/1 finding/i),
    )
    await openFromRow(user, BUG_TITLE)
    await waitFor(() => expect(address).toBe(`${FINDINGS_ROUTE}/fn1`))

    // The account was cleared since this page was read.
    post.mockImplementationOnce((async () => {
      stored(bugFinding({ account: null, missing: ['ACCOUNT'], rowVersion: 2 }))
      throw refusal(422, 'The report is missing: ACCOUNT.', 'finding-incomplete')
    }) as never)
    await verify(user)

    const similar = await screen.findByTestId('VerifyFinding.SimilarList')
    await waitFor(() => expect(similar).toHaveTextContent('Second approver is skipped for transfers'))
    expect(similar).toHaveTextContent('FI-21')
    expect(within(similar).queryAllByRole('radio', { checked: true })).toHaveLength(0)
    expect(within(similar).queryAllByRole('checkbox', { checked: true })).toHaveLength(0)
    expect(inDialog().queryByRole('radio', { name: /still fails/i })).not.toBeInTheDocument()

    await user.click(radio(/^new bug/i))
    const stack = () => screen.getByTestId('VerifyFinding.StackSelect')
    // No fix side, so the stack offered is the found-in issue's.
    await waitFor(() => expect(stack()).toHaveDisplayValue('Backend'))
    expect(within(stack()).getByRole('option', { name: /not sure/i })).toBeInTheDocument()
    await waitFor(() =>
      expect(inDialog().getByRole('combobox', { name: /^area/i })).toHaveDisplayValue(PAYMENTS.name),
    )
    expect(inDialog().getByRole('combobox', { name: /^priority/i })).toHaveDisplayValue('High')
    expect(inDialog().getByRole('textbox', { name: /^title/i })).toHaveValue(BUG_TITLE)
    await confirm(user)

    await waitFor(() => expect(screen.getByTestId('Finding.MissingList')).toHaveTextContent(/account/i))
    if (screen.queryByRole('dialog')) await user.keyboard('{Escape}')
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await user.click(screen.getByTestId('Finding.EditButton'))
    await user.type(await textbox(/account/i), ACCOUNT)
    await user.click(screen.getByTestId('Finding.SaveButton'))
    await waitFor(() => expect(screen.queryByTestId('Finding.MissingList')).not.toBeInTheDocument())
    expect(put.mock.calls[0][1]).toEqual(expect.objectContaining({ account: ACCOUNT, rowVersion: 2 }))

    // Milo saves his change first.
    const theirs = 'Sent with no approver.'
    const title = 'Second approver missing'
    post.mockImplementationOnce((async () => {
      stored(bugFinding({ actual: theirs, rowVersion: 4 }))
      throw refusal(409, 'Somebody else changed this finding.', 'finding-changed')
    }) as never)
    await verify(user)
    await user.click(radio(/^new bug/i))
    const titleField = () => inDialog().getByRole('textbox', { name: /^title/i })
    await user.clear(titleField())
    await user.type(titleField(), title)
    await waitFor(() => expect(stack()).toHaveDisplayValue('Backend'))
    await confirm(user)

    await waitFor(() => expect(document.body).toHaveTextContent(theirs))
    if (!screen.queryByRole('dialog')) await verify(user)
    expect(titleField()).toHaveValue(title)

    post.mockImplementationOnce((async (path: string) => {
      if (path !== '/releases/rel1/findings/fn1/log') throw new Error(`unmocked write: ${path}`)
      return stored(
        bugFinding({
          actual: theirs,
          status: 'LOGGED',
          outcome: 'NEW_BUG',
          issueKey: 'FI-31',
          verifiedBy: NORA,
          verifiedAt: LATER,
          rowVersion: 5,
        }),
      )
    }) as never)
    await confirm(user)

    await waitFor(() => expect(screen.getByRole('dialog')).toHaveTextContent('FI-31'))
    expect(screen.getByTestId('VerifyFinding.VerdictButton')).toHaveTextContent(/record a verdict on FI-12/i)
    expect(post.mock.calls.map((call) => call[0])).toEqual(Array(3).fill('/releases/rel1/findings/fn1/log'))
    const sent = post.mock.calls[2][1] as FindingLog
    expect(sent).toEqual(
      expect.objectContaining({
        outcome: 'NEW_BUG',
        rowVersion: 4,
        title,
        stackId: 'st1',
        areaId: PAYMENTS.id,
      }),
    )
    expect(sent.priority ?? 'HIGH').toBe('HIGH')
  })

  it('J2 TP-002 AC7: a bug that still fails is verified as a failed verdict, and its row reads Failed', async () => {
    const type = anIssueType({ id: 'ty-bug', name: 'Bug' })
    const bugRow = { key: 'FI-14', title: STILL_TITLE, type }
    const { post } = serve(releaseWith(stillFailingFinding(), { issue: foundInIssue(bugRow) }, bugRow))
    post.mockImplementation((async (path: string, body: FindingLog) => {
      if (path !== '/releases/rel1/findings/fn4/log') throw new Error(`unmocked write: ${path}`)
      const logged = stillFailingFinding({
        status: 'LOGGED',
        outcome: 'RETURNED',
        issueKey: 'FI-14',
        verifiedBy: NORA,
        verifiedAt: LATER,
        rowVersion: 2,
      })
      return stored(logged, {
        testState: 'FAILED',
        status: WORKING,
        verdict: aTestVerdictSummary({
          releaseId: 'rel1',
          result: 'FAIL',
          checked: body.checked ?? null,
          recordedBy: NORA,
          recordedAt: LATER,
          findingId: 'fn4',
          findingNumber: 4,
        }),
      })
    }) as never)
    const { user } = open(RELEASE_ROUTE)

    await openFromRow(user, STILL_TITLE)
    await verify(user)
    await waitFor(() => expect(radio(/^FI-14 still fails/i)).toBeChecked())
    expect(radio(/^screen checked/i)).not.toBeChecked()
    expect(radio(/^api only/i)).not.toBeChecked()

    // Screen or API has no default: nothing is sent until one is chosen.
    await user.click(confirmButton())
    expect(post).not.toHaveBeenCalled()

    await user.click(radio(/^screen checked/i))
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    const sent = post.mock.calls[0][1] as FindingLog
    expect(sent).toEqual(
      expect.objectContaining({ outcome: 'RETURNED', checked: 'SCREEN', rowVersion: 1 }),
    )
    expect(sent.issueKey ?? null).toBeNull()
    expect(sent.replaces ?? null).toBeNull()

    await waitFor(() => expect(world.findings.fn4.status).toBe('LOGGED'))
    await act(async () => {
      await navigate(RELEASE_ROUTE)
    })
    await waitFor(() =>
      expect(within(row()).getByTestId('ReleaseContents.ResultChip')).toHaveTextContent(/failed/i),
    )
  })

  it('J3 TP-003 AC9: a Member rules one question a bug and another not a bug, and each says who', async () => {
    const expected = 'A refund of 0.00 EUR is refused.'
    const decidedBy = 'Ruling by Milo, 2026-12-23'
    const reason = 'A zero refund voids the authorisation; that is intended.'
    const other = () => questionFinding({ id: 'fn3', number: 3 })
    const { put } = serve({
      findings: { fn2: questionFinding(), fn3: other() },
    })
    put.mockImplementation((async (path: string, body: FindingUpdate & FindingClosure) => {
      if (path === '/releases/rel1/findings/fn2') {
        return stored({
          ...questionFinding(),
          kind: 'BUG',
          expected: body.expected ?? null,
          decidedBy: body.decidedBy ?? null,
          ruledBy: NORA,
          ruledAt: LATER,
          rowVersion: 2,
        })
      }
      if (path === '/releases/rel1/findings/fn3/closure') {
        return stored({
          ...other(),
          status: 'CLOSED',
          closeReason: body.reason,
          closeNote: body.note ?? null,
          closedBy: NORA,
          closedAt: LATER,
          rowVersion: 2,
        })
      }
      throw new Error(`unmocked write: ${path}`)
    }) as never)
    const first = open(`${FINDINGS_ROUTE}/fn2`)

    const ruleButton = await screen.findByTestId('Finding.RuleBugButton')
    expect(screen.queryByTestId('Finding.VerifyButton')).not.toBeInTheDocument()
    expect(said()).not.toContain('Nora')
    await first.user.click(ruleButton)
    await first.user.type(await textbox(/expected/i), expected)
    await first.user.type(await textbox(/decided by/i), decidedBy)
    await first.user.click(buttonOf(openForm(), /^save/i))

    await waitFor(() => expect(said()).toContain('Nora'))
    expect(said()).toMatch(/ruled/i)
    expect(await screen.findByTestId('Finding.VerifyButton')).toBeInTheDocument()
    expect(put.mock.calls[0][0]).toBe('/releases/rel1/findings/fn2')
    // An update replaces the whole report, so what was not touched is sent again.
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        rowVersion: 1,
        kind: 'BUG',
        expected,
        decidedBy,
        title: QUESTION_TITLE,
        steps: '1. Refund 0.00 EUR on PAY-881.',
        actual: 'The refund is accepted.',
        account: ACCOUNT,
        noFileReason: 'The API answers 200 with an empty body.',
        foundInKey: 'FI-12',
      }),
    )
    first.unmount()

    const second = open(`${FINDINGS_ROUTE}/fn3`)
    await screen.findByTestId('Finding.RuleBugButton')
    expect(said()).not.toContain('Nora')
    await second.user.click(screen.getByRole('button', { name: /^not a bug/i }))
    const reasonField = await waitFor(() => {
      const dialog = screen.queryByRole('dialog')
      return dialog
        ? within(dialog).getByRole('textbox')
        : screen.getByRole('textbox', { name: /reason|why/i })
    })
    await second.user.type(reasonField, reason)
    await second.user.click(
      buttonOf(openForm(), /^save/i, /^(confirm|close finding|close as)/i, /^not a bug/i),
    )

    await waitFor(() => expect(said()).toContain('Nora'))
    expect(said()).toContain(reason)
    expect(screen.queryByTestId('Finding.RuleBugButton')).not.toBeInTheDocument()
    expect(put.mock.calls[1][0]).toBe('/releases/rel1/findings/fn3/closure')
    expect(put.mock.calls[1][1]).toEqual(
      expect.objectContaining({ rowVersion: 1, reason: 'NOT_A_BUG', note: reason }),
    )
    expect(put.mock.calls).toHaveLength(2)
  })

  it('J4 step 1 TP-004 AC17: Write finding on a failed result of the run opens a new finding for it', async () => {
    serve()
    const { user } = open(RUN_ROUTE)

    const results = await screen.findByTestId('Run.Results')
    const write = await within(results).findAllByTestId('Run.WriteFindingButton')
    // The run also holds a passed result and one not run: only the failed one offers it.
    expect(write).toHaveLength(1)
    const offered = within(results)
      .getAllByRole('listitem')
      .find((item) => item.contains(write[0]))
    expect(offered).toHaveTextContent(TEST_TITLE)

    await user.click(write[0])

    await waitFor(() => expect(address).toMatch(new RegExp(`^${FINDINGS_ROUTE}/new\\?`)))
    const asked = new URL(address, 'http://tcms.test').searchParams
    expect(asked.get('runId')).toBe('rr1')
    expect(asked.get('testId')).toBe('rt4')
    expect(await screen.findByTestId('Finding.SaveButton')).toBeInTheDocument()
  })

  it('J4 step 2 TP-005 AC2 AC17: a new finding arrives filled from the test and is saved with the account', async () => {
    const { post } = serve()
    post.mockImplementation((async (path: string, body: FindingInput) => {
      if (path !== '/releases/rel1/findings') throw new Error(`unmocked write: ${path}`)
      return stored(
        bugFinding({
          id: 'fn9',
          number: 2,
          title: body.title,
          owner: NORA,
          createdBy: NORA,
          steps: null,
          expected: null,
          decidedBy: null,
          actual: body.actual ?? null,
          account: body.account ?? null,
          missing: ['STEPS', 'EXPECTED', 'DECIDED_BY'],
          attachments: [shot('/api/v1/releases/rel1/findings/fn9/attachments/att-shot/content')],
        }),
      )
    }) as never)
    const { user } = open(`${FINDINGS_ROUTE}/new?runId=rr1&testId=rt4`)

    expect(await screen.findByDisplayValue(TEST_TITLE)).toBeInTheDocument()
    expect(await screen.findByDisplayValue(/no second approver is asked/)).toBeInTheDocument()
    expect(await screen.findByDisplayValue('stage')).toBeInTheDocument()
    expect(await screen.findByDisplayValue('2.4.0+318')).toBeInTheDocument()
    await user.type(await textbox(/account/i), ACCOUNT)
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() => expect(address).toBe(`${FINDINGS_ROUTE}/fn9`))
    expect(post).toHaveBeenCalledTimes(1)
    expect(post.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        runId: 'rr1',
        testId: 'rt4',
        kind: 'BUG',
        title: TEST_TITLE,
        actual: expect.stringContaining(OBSERVED),
        account: ACCOUNT,
        foundInKey: 'FI-12',
      }),
    )
    const sent = post.mock.calls[0][1] as FindingInput
    expect([sent.environment ?? 'stage', sent.build ?? '2.4.0+318']).toEqual(['stage', '2.4.0+318'])
    const missing = await screen.findByTestId('Finding.MissingList')
    expect(missing).toHaveTextContent(/steps/i)
    expect(missing).toHaveTextContent(/expected/i)
    expect(missing).toHaveTextContent(/decid/i)
    expect(missing).not.toHaveTextContent(/account/i)
  })

  it('AC17 TP-006: the run page lists the run’s findings, each linking to its finding', async () => {
    const logged = bugFinding({ status: 'LOGGED', outcome: 'NEW_BUG', issueKey: 'FI-31' })
    const question = questionFinding()
    serve({ run: run1([markOf(logged), markOf(question)]) })
    open(RUN_ROUTE)

    const listed = await screen.findByTestId('Run.Findings')
    const linkTo = (title: string) =>
      within(listed).getByRole('link', { name: (name) => name.includes(title) })
    await waitFor(() => expect(linkTo(BUG_TITLE)).toHaveAttribute('href', `${FINDINGS_ROUTE}/fn1`))
    expect(linkTo(QUESTION_TITLE)).toHaveAttribute('href', `${FINDINGS_ROUTE}/fn2`)
  })
})
