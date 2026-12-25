/**
 * Plan 047, task Q5: the web journeys J1–J4 and the screens' halves of AC3 and AC14
 * (`docs/specs/2026-12-20-test-cases-by-area-design.md` `## Experience`; test plan
 * `docs/test-plans/047-test-cases-by-area.md`, TP-001–006). "J2", "J3" and "J4" are the test plan's
 * numbers: they are the spec's J4, J2 and J3.
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract
 * (and the gateway's run of a job by a `fetch` double). The doubles stand in for the server, so every
 * state they serve is staged, never decided here. Read-only to FE1 and FE2, which repair wiring only
 * (a label, a role or a control they chose differently from the spec).
 *
 * Where the spec names no control or no shape, these tests assume:
 * - one `Story.LinkedCases.ReviewRow` per waiting suggestion and per waiting proposal, holding its
 *   title, reason and its own Accept, Reject and (a proposal) Edit;
 * - asking for suggestions posts the request and, with a key saved, runs the job through the gateway;
 *   the job in the AI work list is of kind `case.suggest` and its `subjectKey` is the issue's key;
 * - the case editor's text is the textbox named "The case as Gherkin", filled from the proposal;
 * - the verdict drawer is a dialog with radios for the result and for what was checked, and its note
 *   is the textbox inside `Verdict.NoteEditor`;
 * - on a closed release the row's `ReleaseContents.CasesChip` opens the drawer's list;
 * - an issue's cases show as waiting for suggestions by the word "Looking" in its row.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  AiProposal,
  CaseSuggestion,
  GherkinParseResult,
  IssueTestCase,
  ReleaseContents,
  ReleaseIssue,
  ReleaseIssueCases,
  StepKeyword,
  TestCaseSummary,
  TestRun,
  TestRunInput,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aCase,
  aCaseCounts,
  aCaseSuggestion,
  aCaseSuggestionRequest,
  aCaseSummary,
  aConfiguration,
  aProject,
  aProjectWorkflow,
  aRefinement,
  aRelease,
  aReleaseArea,
  aReleaseCase,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aReleaseReadiness,
  aReleaseTesting,
  aRun,
  aServerAgent,
  aStack,
  aStatusRef,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAiProposal,
  anAiProposalSummary,
  anAssistStatus,
  anIssue,
  anIssueTestCase,
  anIssueType,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { saveModelKey } from '../assistant/keyStore'

vi.setConfig({ testTimeout: 60_000 })

const ISSUE_ROUTE = '/issues/PAY-12'
const RELEASE_ROUTE = '/projects/p1/releases/rel1'
const AT = '2026-12-22T09:00:00Z'
const WHEN = /2026-12-22|22 Dec|Dec 22|ago|today|yesterday|just now/i
/** Longer than one poll of the AI work list, so a screen that waits for the poll is not too late. */
const AFTER_A_POLL = { timeout: 20_000 }

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MARA = aUserRef({ id: 'u3', displayName: 'Mara', email: 'mara@acme.test' })

const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const CHECKOUT = { id: 'a-chk', name: 'Checkout' }

const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })

const PROPOSED_TITLE = 'Refund a declined card'
const PROPOSED_REASON = 'No case covers refunding a declined card.'
const PROPOSED_TEXT = [
  'Feature: Payments',
  '',
  `  Scenario: ${PROPOSED_TITLE}`,
  '    Given a declined payment',
  '    When it is refunded',
  '    Then nothing is charged back',
  '',
].join('\n')

// ── staged records ──────────────────────────────────────────────────────────

const linkedCase = (n: number, title: string): IssueTestCase =>
  anIssueTestCase({ caseId: `c${n}`, caseKey: `TC-${n}`, title })

const suggestion = (id: string, n: number, caseTitle: string, reason: string): CaseSuggestion =>
  aCaseSuggestion({ id, caseId: `c${n}`, caseKey: `TC-${n}`, caseTitle, reason, createdBy: NORA })

const proposalFor = (issueKey: string): AiProposal =>
  anAiProposal({
    id: 'ap1',
    title: PROPOSED_TITLE,
    issueKey,
    reason: PROPOSED_REASON,
    testCase: {
      title: PROPOSED_TITLE,
      stepFormat: 'GHERKIN',
      priority: 'MEDIUM',
      automationStatus: 'MANUAL',
      steps: [
        { keyword: 'GIVEN', action: 'a declined payment' },
        { keyword: 'WHEN', action: 'it is refunded' },
        { keyword: 'THEN', action: 'nothing is charged back' },
      ],
    },
  })

const released = (
  key: string,
  areaId: string,
  overrides: Parameters<typeof aReleaseIssue>[0] = {},
): ReleaseIssue =>
  aReleaseIssue({ key, title: `Card ${key}`, areaId, status: DONE, testState: 'TO_TEST', ...overrides })

const cut = (issues: ReleaseIssue[], overrides: Partial<ReleaseContents> = {}): ReleaseContents =>
  aReleaseContents({
    version: '2.4.0',
    status: 'CUT',
    cutAt: AT,
    cutBy: MARA,
    areas: [PAYMENTS, CHECKOUT],
    releaseAreas: [aReleaseArea({ areaId: PAYMENTS.id }), aReleaseArea({ areaId: CHECKOUT.id })],
    issues,
    testing: aReleaseTesting({ toTest: issues.length }),
    ...overrides,
  })

const ran = (n: number, outcome: 'PASSED' | 'FAILED' | 'STALE', title: string) =>
  aReleaseCase({
    caseId: `c${n}`,
    caseKey: `TC-${n}`,
    title,
    outcome,
    statusKind: outcome === 'FAILED' ? 'FAILED' : 'PASSED',
    runId: 'r12',
    runKey: 'TR-12',
    executedBy: NORA,
    executedAt: AT,
  })

const notRun = (n: number, title: string) => aReleaseCase({ caseId: `c${n}`, caseKey: `TC-${n}`, title })

// ── the server double ───────────────────────────────────────────────────────

interface World {
  ai: boolean
  /** By issue key. */
  linked: Record<string, IssueTestCase[]>
  suggestions: Record<string, CaseSuggestion[]>
  proposals: AiProposal[]
  jobs: AiJob[]
  contents: ReleaseContents
  /** By issue key, of the release `rel1`. */
  releaseCases: Record<string, ReleaseIssueCases>
  runs: Record<string, TestRun>
  search: TestCaseSummary[]
}

let world: World

const pageOf = <T,>(items: T[]) => ({ items, page: 0, size: 50, total: items.length })

function issueRead(bare: string): unknown {
  if (bare === '/issues') return []
  const [, key, rest] = /^\/issues\/([^/]+)(\/.*)?$/.exec(bare) ?? []
  if (!key) return undefined
  if (rest === undefined) {
    return anIssue({ key, title: `Card ${key}`, type: STORY, status: DONE, projectKey: 'PAY' })
  }
  if (rest === '/test-cases') return world.linked[key] ?? []
  if (rest === '/case-suggestions') return world.suggestions[key] ?? []
  if (rest === '/comments' || rest === '/doc-links') return []
  if (rest === '/refinement') return aRefinement()
  return undefined
}

function releaseRead(bare: string): unknown {
  const match = /^\/releases\/rel1(\/.*)?$/.exec(bare)
  if (!match) return undefined
  const rest = match[1]
  const { status, version, cutAt, cutBy, closedAt, closedBy, testing } = world.contents
  if (rest === undefined) {
    return aRelease({ status, version, cutAt, cutBy, closedAt, closedBy, testing })
  }
  if (rest === '/contents') return world.contents
  if (rest === '/readiness') return aReleaseReadiness({ releaseId: 'rel1', status })
  if (/^\/issues\/[^/]+\/verdicts$/.test(rest)) return []
  const key = /^\/issues\/([^/]+)\/cases$/.exec(rest)?.[1]
  return key ? (world.releaseCases[key] ?? aReleaseIssueCases()) : undefined
}

function proposalRead(rest: string, url: URL): unknown {
  if (rest === '/ai-proposals') {
    const issueKey = url.searchParams.get('issueKey')
    return pageOf(
      world.proposals
        .filter((proposal) => issueKey === null || proposal.issueKey === issueKey)
        .map(({ id, title, issueKey: of, reason }) =>
          anAiProposalSummary({ id, title, issueKey: of, reason, stepCount: 3 }),
        ),
    )
  }
  return world.proposals.find((proposal) => `/ai-proposals/${proposal.id}` === rest)
}

/** What the case editor reads about the project. */
function editorRead(rest: string): unknown {
  if (rest === '/cases') return { ...pageOf(world.search), facets: [] }
  if (['/suites', '/conditions', '/step-suggestions', '/tags', '/classification'].includes(rest)) return []
  return undefined
}

function projectRead(url: URL): unknown {
  const match = /^\/projects\/p1(\/.*)?$/.exec(url.pathname)
  if (!match) return undefined
  const rest = match[1]
  if (rest === undefined) return aProject({ id: 'p1' })
  if (rest === '/workflow') return aProjectWorkflow({ statuses: [DONE] })
  if (rest === '/settings') return projectSettings({ projectId: 'p1', trackTime: false })
  if (rest === '/stacks') return [aStack()]
  if (rest === '/members') return [MARA, NORA]
  if (rest === '/configurations') return [aConfiguration()]
  if (['/releases', '/labels', '/case-verifications', '/statuses'].includes(rest)) return []
  if (rest === '/server-agent') return aServerAgent()
  if (rest === '/ai-jobs') return anAiJobPage(pageOf(world.jobs))
  if (rest.startsWith('/ai-jobs/')) return world.jobs.find((job) => `/ai-jobs/${job.id}` === rest)
  if (rest.startsWith('/ai-proposals')) return proposalRead(rest, url)
  const runId = /^\/runs\/([^/]+)$/.exec(rest)?.[1]
  if (runId) return world.runs[runId] && { ...world.runs[runId], executions: [] }
  return editorRead(rest)
}

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const bare = url.pathname
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return world.ai ? anAssistStatus() : anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(MEMBER_KEYS, {}, url.searchParams.has('projectId') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  const body = issueRead(bare) ?? releaseRead(bare) ?? projectRead(url)
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

const unmocked = async (path: string) => {
  throw new Error(`unmocked write: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    ai: true,
    linked: {},
    suggestions: {},
    proposals: [],
    jobs: [],
    contents: cut([]),
    releaseCases: {},
    runs: {},
    search: [],
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  return {
    post: vi.spyOn(api, 'post').mockImplementation(unmocked as never),
    put: vi.spyOn(api, 'put').mockImplementation(unmocked as never),
    patch: vi.spyOn(api, 'patch').mockImplementation(unmocked as never),
  }
}

// ── suggestion jobs ─────────────────────────────────────────────────────────

/** What the server does with `requestCaseSuggestions`: one waiting job for the issue. */
function queueJobFor(path: string) {
  const key = /^\/issues\/([^/]+)\/case-suggestions\/request$/.exec(path)?.[1]
  if (!key) throw new Error(`unmocked write: ${path}`)
  const jobId = `aj-${key}`
  world.jobs = [
    ...world.jobs,
    anAiJob({
      id: jobId,
      kind: 'case.suggest',
      title: `Suggest test cases: ${key}`,
      waitingReason: 'NEEDS_A_PERSON',
      requestedBy: NORA,
      subjectId: `issue-${key}`,
      subjectKey: key,
    }),
  ]
  return aCaseSuggestionRequest({ jobId })
}

/** The gateway claims a job and runs it; it stays running until the test says it is done. */
function gatewayRuns() {
  const claimed: string[] = []
  vi.stubGlobal('fetch', async (input: RequestInfo | URL) => {
    const id = /^\/api\/assist\/jobs\/([^/]+)\/run$/.exec(String(input))?.[1]
    if (!id) throw new Error(`unmocked fetch: ${String(input)}`)
    claimed.push(id)
    world.jobs = world.jobs.map((job) =>
      job.id === id ? { ...job, state: 'RUNNING', waitingReason: null, startedAt: AT } : job,
    )
    return new Response(null, { status: 202 })
  })
  return claimed
}

const finishJobs = () => {
  world.jobs = world.jobs.map((job) => ({ ...job, state: 'DONE', waitingReason: null, finishedAt: AT }))
}

const saveNorasKey = () =>
  saveModelKey(NORA.id, {
    key: 'sk-ant-test-0000',
    provider: 'anthropic',
    model: 'claude-sonnet-5-5',
    remembered: false,
  })

// ── the app ─────────────────────────────────────────────────────────────────

let address = ''

function AddressProbe() {
  const { pathname, search } = useLocation()
  useEffect(() => {
    address = `${pathname}${search}`
  }, [pathname, search])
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

/** Waits for the control to be there and usable: a permission gate draws a new node as it opens. */
async function press(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled())
  await user.click(control())
}

function holding(testId: string, text: string): HTMLElement {
  const found = screen.getAllByTestId(testId).find((element) => element.textContent?.includes(text))
  if (!found) throw new Error(`no ${testId} holds “${text}”`)
  return found
}

const reviewRow = (text: string) => holding('Story.LinkedCases.ReviewRow', text)

const issueRow = (key: string) => holding('ReleaseContents.IssueRow', key)

const caseRow = (caseKey: string) => holding('Verdict.CaseRow', caseKey)

const linkedKeys = () =>
  screen.queryAllByTestId('Story.LinkedCases.Row').map((row) => /TC-\d+/.exec(row.textContent ?? '')?.[0])

function areaGroup(areaName: string): HTMLElement {
  const found = screen
    .getAllByTestId('ReleaseContents.AreaGroup')
    .find((group) => within(group).queryByRole('heading', { name: new RegExp(`^${areaName} ·`) }) !== null)
  if (!found) throw new Error(`no group for ${areaName}`)
  return found
}

const dialog = () => screen.getByRole('dialog')

async function openCases(user: User, key: string) {
  if (screen.queryByRole('dialog')) await user.keyboard('{Escape}')
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  await press(user, () => within(issueRow(key)).getByTestId('ReleaseContents.RecordButton'))
  await screen.findAllByTestId('Verdict.CaseRow')
}

const radio = (name: RegExp) => within(dialog()).getByRole('radio', { name })

const noteBox = () =>
  within(screen.getByTestId('Verdict.NoteEditor')).getByRole<HTMLTextAreaElement>('textbox')

const noteLines = () => noteBox().value.split('\n').filter((line) => line.trim() !== '')

const useResults = (user: User) => press(user, () => screen.getByTestId('Verdict.UseResultsButton'))

const expectNothingChosenForChecked = () => {
  expect(radio(/^screen checked/i)).not.toBeChecked()
  expect(radio(/^api only/i)).not.toBeChecked()
  expect(radio(/^evidence only/i)).not.toBeChecked()
}

const suggestControls = () => [
  ...screen.queryAllByTestId('Story.LinkedCases.Suggest'),
  ...screen.queryAllByTestId('ReleaseContents.SuggestCasesButton'),
  ...screen.queryAllByRole('button', { name: /suggest/i }),
]

beforeEach(() => {
  vi.restoreAllMocks()
  window.localStorage.clear()
  window.sessionStorage.clear()
  address = ''
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('Test cases by area (plan 047)', () => {
  // Spec J1 (AC1, AC2, AC4, AC5), test plan TP-001.
  it('J1 TP-001 AC1 AC2 AC4 AC5: a Member asks for suggestions, accepts and rejects what waits, edits a proposed case and accepts it, and it is linked', async () => {
    const { post } = serve({ linked: { 'PAY-12': [linkedCase(1, 'Pay with a saved card')] } })
    saveNorasKey()
    const claimed = gatewayRuns()
    post.mockImplementation((async (path: string, body?: { caseIds?: string[] }) => {
      if (path === '/issues/PAY-12/case-suggestions/sg1/accept') {
        world.linked['PAY-12'] = [...world.linked['PAY-12'], linkedCase(4, 'Pay by card')]
        world.suggestions['PAY-12'] = world.suggestions['PAY-12'].filter((row) => row.id !== 'sg1')
        return world.linked['PAY-12']
      }
      if (path === '/issues/PAY-12/case-suggestions/sg2/reject') {
        world.suggestions['PAY-12'] = world.suggestions['PAY-12'].filter((row) => row.id !== 'sg2')
        return world.linked['PAY-12']
      }
      if (path === '/projects/p1/ai-proposals/ap1/accept') {
        world.proposals = []
        return aCase({ id: 'c9', key: 'TC-9', title: PROPOSED_TITLE })
      }
      if (path === '/issues/PAY-12/test-cases' && body?.caseIds?.join() === 'c9') {
        world.linked['PAY-12'] = [...world.linked['PAY-12'], linkedCase(9, PROPOSED_TITLE)]
        return world.linked['PAY-12']
      }
      return queueJobFor(path)
    }) as never)
    vi.spyOn(api, 'postForText').mockImplementation((async (path: string) => {
      if (path !== '/projects/p1/cases/render-gherkin') throw new Error(`unmocked write: ${path}`)
      return PROPOSED_TEXT
    }) as never)
    vi.spyOn(api, 'postText').mockImplementation((async (path: string, text: string) => {
      if (path !== '/projects/p1/cases/parse-gherkin') throw new Error(`unmocked write: ${path}`)
      return parsed(text)
    }) as never)
    const { user } = open(ISSUE_ROUTE)

    await press(user, () => screen.getByTestId('Story.LinkedCases.Suggest'))
    expect(await screen.findByTestId('Story.LinkedCases.Looking')).toHaveTextContent(/looking for test cases/i)
    await waitFor(() => expect(claimed).toEqual(['aj-PAY-12']))

    world.suggestions['PAY-12'] = [
      suggestion('sg1', 4, 'Pay by card', 'It checks paying by card.'),
      suggestion('sg2', 7, 'Pay by invoice', 'It checks paying by invoice.'),
    ]
    world.proposals = [proposalFor('PAY-12')]
    finishJobs()
    await waitFor(
      () => expect(screen.getAllByTestId('Story.LinkedCases.ReviewRow')).toHaveLength(3),
      AFTER_A_POLL,
    )
    expect(screen.queryByTestId('Story.LinkedCases.Looking')).not.toBeInTheDocument()
    expect(reviewRow('Pay by card')).toHaveTextContent('TC-4')
    expect(reviewRow('Pay by card')).toHaveTextContent('It checks paying by card.')
    expect(reviewRow(PROPOSED_TITLE)).toHaveTextContent(PROPOSED_REASON)
    expect(linkedKeys()).toEqual(['TC-1'])

    await press(user, () => within(reviewRow('Pay by card')).getByTestId('Story.LinkedCases.Accept'))
    await waitFor(() => expect(linkedKeys()).toEqual(['TC-1', 'TC-4']))
    await press(user, () => within(reviewRow('Pay by invoice')).getByTestId('Story.LinkedCases.Reject'))
    await waitFor(() => expect(screen.getAllByTestId('Story.LinkedCases.ReviewRow')).toHaveLength(1))
    expect(linkedKeys()).toEqual(['TC-1', 'TC-4'])

    await press(user, () => within(reviewRow(PROPOSED_TITLE)).getByTestId('Story.LinkedCases.Edit'))
    expect(await screen.findByTestId('CaseEditor.FromProposal')).toHaveTextContent('PAY-12')
    expect(address).toMatch(/^\/projects\/p1\/cases\/new\?(.*&)?proposal=ap1/)
    const scenario = () => screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'The case as Gherkin' })
    await waitFor(() => expect(scenario().value).toContain('a declined payment'))
    await user.type(scenario(), '\n    And the statement shows no refund')
    await press(user, () => screen.getByTestId('CaseEditor.AcceptProposal'))

    await waitFor(() => expect(address).toBe(ISSUE_ROUTE))
    await waitFor(() => expect(linkedKeys()).toEqual(['TC-1', 'TC-4', 'TC-9']))
    expect(screen.queryByTestId('Story.LinkedCases.ReviewRow')).not.toBeInTheDocument()
    const accepted = post.mock.calls.find(([path]) => path === '/projects/p1/ai-proposals/ap1/accept')
    expect(accepted?.[1]).toEqual(
      expect.objectContaining({
        testCase: expect.objectContaining({
          title: PROPOSED_TITLE,
          steps: expect.arrayContaining([
            expect.objectContaining({ action: 'a declined payment' }),
            expect.objectContaining({ action: 'the statement shows no refund' }),
          ]),
        }),
      }),
    )
  })

  // Spec J4 (AC1, AC3, AC8), test plan TP-002.
  it('J2 TP-002 AC1 AC8: a release issue shows its case counts, and an area asks for its issues that have none', async () => {
    const contents = cut([
      released('PAY-1', PAYMENTS.id, {
        cases: aCaseCounts({ linked: 3, passed: 2, failed: 1, caseIds: ['c1', 'c2', 'c3'] }),
      }),
      released('PAY-2', PAYMENTS.id, { cases: aCaseCounts({ toReview: 2 }) }),
      released('PAY-3', PAYMENTS.id),
      released('PAY-4', PAYMENTS.id),
      released('CHK-1', CHECKOUT.id),
    ])
    const { post } = serve({ contents })
    saveNorasKey()
    const claimed = gatewayRuns()
    post.mockImplementation((async (path: string) => queueJobFor(path)) as never)
    const { user } = open(RELEASE_ROUTE)

    const chipOf = (key: string) => within(issueRow(key)).getByTestId('ReleaseContents.CasesChip')
    await waitFor(() => expect(chipOf('PAY-1')).toHaveTextContent(/3 cases/))
    expect(chipOf('PAY-1')).toHaveTextContent(/2 passed/)
    expect(chipOf('PAY-1')).toHaveTextContent(/1 failed/)
    expect(chipOf('PAY-2')).toHaveTextContent(/2 to review/)
    expect(within(issueRow('PAY-3')).queryByTestId('ReleaseContents.CasesChip')).not.toBeInTheDocument()

    await press(user, () => within(areaGroup('Payments')).getByTestId('ReleaseContents.SuggestCasesButton'))

    await waitFor(() => expect(issueRow('PAY-3')).toHaveTextContent(/looking/i))
    expect(issueRow('PAY-4')).toHaveTextContent(/looking/i)
    expect(issueRow('PAY-1')).not.toHaveTextContent(/looking/i)
    await waitFor(() => expect([...claimed].sort()).toEqual(['aj-PAY-3', 'aj-PAY-4']))
    expect(post.mock.calls.map(([path]) => path).sort()).toEqual([
      '/issues/PAY-3/case-suggestions/request',
      '/issues/PAY-4/case-suggestions/request',
    ])

    world.suggestions['PAY-3'] = [suggestion('sg3', 4, 'Pay by card', 'It checks paying by card.')]
    world.proposals = [proposalFor('PAY-3')]
    world.contents = {
      ...world.contents,
      issues: world.contents.issues.map((issue) => {
        if (issue.key === 'PAY-3') return { ...issue, cases: aCaseCounts({ toReview: 2 }) }
        if (issue.key === 'PAY-4') return { ...issue, cases: aCaseCounts({ toReview: 1 }) }
        return issue
      }),
    }
    finishJobs()

    await waitFor(() => expect(chipOf('PAY-3')).toHaveTextContent(/2 to review/), AFTER_A_POLL)
    expect(chipOf('PAY-4')).toHaveTextContent(/1 to review/)
    expect(issueRow('PAY-3')).not.toHaveTextContent(/looking/i)

    await press(user, () => within(issueRow('PAY-3')).getByTestId('ReleaseContents.RecordButton'))
    await waitFor(() => expect(dialog()).toHaveTextContent('Pay by card'))
    expect(dialog()).toHaveTextContent(PROPOSED_TITLE)
  })

  // Spec J2 (AC9, AC10), test plan TP-003.
  it('J3 TP-003 AC9 AC10: the drawer lists each result and one press fills the verdict without saving it', async () => {
    const { post, put } = serve({
      contents: cut([
        released('PAY-1', PAYMENTS.id),
        released('PAY-2', PAYMENTS.id),
        released('PAY-3', PAYMENTS.id),
      ]),
      releaseCases: {
        'PAY-1': aReleaseIssueCases({
          cases: [ran(1, 'PASSED', 'Pay by card'), ran(2, 'FAILED', 'Refund a card'), notRun(3, 'Void a card')],
          suggestedResult: 'FAIL',
        }),
        'PAY-2': aReleaseIssueCases({ cases: [ran(1, 'PASSED', 'Pay by card')], suggestedResult: 'PASS' }),
        'PAY-3': aReleaseIssueCases({ cases: [ran(5, 'STALE', 'Pay by invoice')] }),
      },
    })
    const { user } = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')

    await openCases(user, 'PAY-1')
    expect(caseRow('TC-1')).toHaveTextContent('Pay by card')
    expect(caseRow('TC-1')).toHaveTextContent(/passed/i)
    expect(caseRow('TC-1')).toHaveTextContent('TR-12')
    expect(caseRow('TC-1')).toHaveTextContent('Nora')
    expect(caseRow('TC-1')).toHaveTextContent(WHEN)
    expect(caseRow('TC-2')).toHaveTextContent(/failed/i)
    expect(caseRow('TC-3')).toHaveTextContent(/not run/i)

    await useResults(user)

    expect(radio(/^failed/i)).toBeChecked()
    expectNothingChosenForChecked()
    expect(noteLines()).toHaveLength(3)
    expect(noteLines().find((line) => line.includes('TC-1'))).toMatch(/passed.*TR-12|TR-12.*passed/i)
    expect(noteLines().find((line) => line.includes('TC-2'))).toMatch(/failed.*TR-12|TR-12.*failed/i)
    expect(noteLines().find((line) => line.includes('TC-3'))).toMatch(/not run/i)
    expect(screen.getByTestId('Verdict.SaveButton')).toBeDisabled()

    await openCases(user, 'PAY-2')
    await user.type(noteBox(), 'Checked on staging')
    await useResults(user)

    expect(radio(/^passed/i)).toBeChecked()
    expectNothingChosenForChecked()
    expect(noteBox()).toHaveValue('Checked on staging')

    await openCases(user, 'PAY-3')
    expect(caseRow('TC-5')).toHaveTextContent(/before the last change/i)
    expect(screen.queryByTestId('Verdict.UseResultsButton')).not.toBeInTheDocument()

    expect(put).not.toHaveBeenCalled()
    expect(post).not.toHaveBeenCalled()
  })

  // Spec J3 (AC11, AC12), test plan TP-004.
  it('J4 TP-004 AC11 AC12: the release starts or continues a run, and a refused one offers the override', async () => {
    drivingAFailedWrite()
    const linked = (...caseIds: string[]) => ({
      cases: aCaseCounts({ linked: caseIds.length, notRun: caseIds.length, caseIds }),
    })
    const { post } = serve({
      contents: cut([
        released('PAY-1', PAYMENTS.id, linked('c1', 'c2')),
        released('PAY-2', PAYMENTS.id, linked('c2')),
        released('PAY-3', PAYMENTS.id, linked('c3')),
      ]),
      releaseCases: {
        'PAY-1': aReleaseIssueCases({ cases: [notRun(1, 'Pay by card'), notRun(2, 'Refund a card')] }),
        'PAY-2': aReleaseIssueCases({
          cases: [notRun(2, 'Refund a card')],
          openRun: { runId: 'r8', runKey: 'TR-8' },
        }),
        'PAY-3': aReleaseIssueCases({ cases: [notRun(3, 'Void a card')] }),
      },
    })
    let made = 8
    post.mockImplementation((async (path: string, body: TestRunInput) => {
      if (path !== '/projects/p1/runs') throw new Error(`unmocked write: ${path}`)
      made += 1
      const run = aRun({ id: `r${made}`, key: `TR-${made}`, name: body.name, releaseVersion: '2.4.0' })
      world.runs[run.id] = run
      return run
    }) as never)
    const sent = () => post.mock.calls.map(([, body]) => body as TestRunInput)
    const casesOf = (input: TestRunInput) => [...(input.caseIds ?? [])].sort()
    const forThisRelease = { releaseVersion: '2.4.0', releaseStack: 'Backend' }

    const first = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')
    await openCases(first.user, 'PAY-1')
    await press(first.user, () => screen.getByTestId('Verdict.RunCasesButton'))

    await waitFor(() => expect(address).toBe('/projects/p1/runs/r9'))
    expect(sent()[0]).toEqual(expect.objectContaining(forThisRelease))
    expect(sent()[0].name).toContain('PAY-1')
    expect(casesOf(sent()[0])).toEqual(['c1', 'c2'])
    first.unmount()

    const second = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')
    await openCases(second.user, 'PAY-2')
    const resume = screen.getByTestId('Verdict.ContinueRunLink')
    expect(resume).toHaveTextContent('TR-8')
    expect(resume).toHaveAttribute('href', '/projects/p1/runs/r8')

    await openCases(second.user, 'PAY-3')
    post.mockImplementationOnce((async () => {
      throw new ApiError(409, 'TC-3 is not approved.')
    }) as never)
    await press(second.user, () => screen.getByTestId('Verdict.RunCasesButton'))

    await waitFor(() => expect(dialog()).toHaveTextContent(/not approved/i))
    expect(address).toContain(RELEASE_ROUTE)
    expect(sent()[1].overrideApprovalGate ?? false).toBe(false)
    await press(second.user, () => screen.getByTestId('Verdict.RunAnywayButton'))

    await waitFor(() => expect(address).toBe('/projects/p1/runs/r10'))
    expect(sent()[2]).toEqual(expect.objectContaining({ ...forThisRelease, overrideApprovalGate: true }))
    expect(casesOf(sent()[2])).toEqual(['c3'])
    second.unmount()

    const third = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')
    await press(third.user, () => within(areaGroup('Payments')).getByTestId('ReleaseContents.RunCasesButton'))

    await waitFor(() => expect(address).toBe('/projects/p1/runs/r11'))
    expect(sent()[3]).toEqual(expect.objectContaining(forThisRelease))
    expect(sent()[3].name).toContain('Payments')
    expect(casesOf(sent()[3])).toEqual(['c1', 'c2', 'c3'])
  })

  // Spec AC3 (and AC13), test plan TP-005.
  it('AC3 AI off TP-005 AC13: nothing offers Suggest, while linking, results, running and filling work', async () => {
    const { post, put } = serve({
      ai: false,
      linked: { 'PAY-12': [linkedCase(1, 'Pay with a saved card')] },
      search: [aCaseSummary({ id: 'c2', key: 'TC-2', title: 'Refund a card' })],
      contents: cut([
        released('PAY-1', PAYMENTS.id, { cases: aCaseCounts({ linked: 1, passed: 1, caseIds: ['c1'] }) }),
        released('PAY-2', PAYMENTS.id),
      ]),
      releaseCases: {
        'PAY-1': aReleaseIssueCases({ cases: [ran(1, 'PASSED', 'Pay by card')], suggestedResult: 'PASS' }),
      },
    })
    put.mockImplementation((async (path: string) => {
      if (path !== '/issues/PAY-12/test-cases') throw new Error(`unmocked write: ${path}`)
      world.linked['PAY-12'] = [...world.linked['PAY-12'], linkedCase(2, 'Refund a card')]
      return world.linked['PAY-12']
    }) as never)
    post.mockImplementation((async (path: string, body: TestRunInput) => {
      if (path !== '/projects/p1/runs') throw new Error(`unmocked write: ${path}`)
      world.runs.r9 = aRun({ id: 'r9', key: 'TR-9', name: body.name, releaseVersion: '2.4.0' })
      return world.runs.r9
    }) as never)
    const issue = open(ISSUE_ROUTE)

    await waitFor(() => expect(linkedKeys()).toEqual(['TC-1']))
    expect(suggestControls()).toHaveLength(0)
    await press(issue.user, () => screen.getByTestId('Story.LinkedCases.Link'))
    await issue.user.click(screen.getByTestId('Story.LinkedCases.Dialog.Picker'))
    await issue.user.click(await screen.findByRole('option', { name: /TC-2/ }))
    await press(issue.user, () => screen.getByTestId('Story.LinkedCases.Dialog.Save'))

    await waitFor(() => expect(linkedKeys()).toEqual(['TC-1', 'TC-2']))
    expect(put.mock.calls.map(([path, body]) => [path, body])).toEqual([
      ['/issues/PAY-12/test-cases', { caseIds: ['c1', 'c2'] }],
    ])
    issue.unmount()

    const release = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')
    expect(within(issueRow('PAY-1')).getByTestId('ReleaseContents.CasesChip')).toHaveTextContent(/1 passed/)
    expect(suggestControls()).toHaveLength(0)
    await openCases(release.user, 'PAY-1')
    expect(caseRow('TC-1')).toHaveTextContent(/passed/i)
    expect(suggestControls()).toHaveLength(0)

    await useResults(release.user)

    expect(radio(/^passed/i)).toBeChecked()
    expect(noteLines().find((line) => line.includes('TC-1'))).toContain('TR-12')

    await press(release.user, () => screen.getByTestId('Verdict.RunCasesButton'))

    await waitFor(() => expect(address).toBe('/projects/p1/runs/r9'))
    expect(post).toHaveBeenCalledTimes(1)
  })

  // Spec AC14, test plan TP-006.
  it('AC14 TP-006: a closed release shows counts and the cases, and offers nothing to suggest, run or fill', async () => {
    const { post, put } = serve({
      contents: cut(
        [
          released('PAY-1', PAYMENTS.id, {
            cases: aCaseCounts({ linked: 2, passed: 1, failed: 1, caseIds: ['c1', 'c2'] }),
          }),
          released('PAY-2', PAYMENTS.id, { cases: aCaseCounts({ toReview: 2 }) }),
        ],
        { status: 'CLOSED', closedAt: AT, closedBy: MARA },
      ),
      releaseCases: {
        // Served as an open release would be: the screen offers neither on a closed one.
        'PAY-1': aReleaseIssueCases({
          cases: [ran(1, 'PASSED', 'Pay by card'), ran(2, 'FAILED', 'Refund a card')],
          suggestedResult: 'FAIL',
          openRun: { runId: 'r8', runKey: 'TR-8' },
        }),
      },
    })
    const { user } = open(RELEASE_ROUTE)
    await screen.findAllByTestId('ReleaseContents.IssueRow')

    const chipOf = (key: string) => within(issueRow(key)).getByTestId('ReleaseContents.CasesChip')
    expect(chipOf('PAY-1')).toHaveTextContent(/2 cases/)
    expect(chipOf('PAY-1')).toHaveTextContent(/1 passed/)
    expect(chipOf('PAY-1')).toHaveTextContent(/1 failed/)
    expect(chipOf('PAY-2')).toHaveTextContent(/2 to review/)
    expect(screen.queryByTestId('ReleaseContents.RunCasesButton')).not.toBeInTheDocument()
    expect(suggestControls()).toHaveLength(0)

    await user.click(chipOf('PAY-1'))

    await screen.findAllByTestId('Verdict.CaseRow')
    expect(caseRow('TC-1')).toHaveTextContent(/passed/i)
    expect(caseRow('TC-2')).toHaveTextContent(/failed/i)
    expect(caseRow('TC-1')).toHaveTextContent('TR-12')
    expect(caseRow('TC-1')).toHaveTextContent('Nora')
    expect(caseRow('TC-1')).toHaveTextContent(WHEN)
    expect(screen.queryByRole('button', { name: /link test cases/i })).not.toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.UseResultsButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.RunCasesButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.ContinueRunLink')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.SaveButton')).not.toBeInTheDocument()
    expect(suggestControls()).toHaveLength(0)
    expect(post).not.toHaveBeenCalled()
    expect(put).not.toHaveBeenCalled()
  })
})

/** The server's reading of the text, as far as these journeys write it. */
function parsed(text: string): GherkinParseResult {
  return {
    title: /Scenario:\s*(.+)/.exec(text)?.[1].trim() ?? null,
    objective: null,
    tags: [],
    background: [],
    steps: [...text.matchAll(/^\s*(Given|When|Then|And)\s+(.+)$/gm)].map(([, keyword, action]) => ({
      id: null,
      keyword: keyword.toUpperCase() as StepKeyword,
      action: action.trim(),
      testData: null,
      expectedResult: null,
      docString: null,
      dataTable: null,
    })),
  }
}
