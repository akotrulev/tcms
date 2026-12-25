/**
 * Plan 040, task Q4: the web journeys J1–J3 and the screens' halves of AC4, AC5, AC12, AC14 and AC16
 * (`docs/specs/2026-12-20-issue-sorting-design.md` `## Experience`).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * plan's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * the issue's Area, Audience and Stack are native selects; the summary is edited by activating
 * `Issue.Summary`, typing into the "Summary" textbox and pressing Enter; a proposal is a list item or
 * table row holding a textbox with the name (edit it to rename), and choosing in
 * `Classification.ProposalMapSelect` decides it at once.
 */
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  ClassificationDimension,
  Issue,
  PermissionKey,
  Project,
  RepositoryDashboard,
} from '../../api/types'
import type { components } from '../../api/schema'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aBudgetBurn,
  aCumulativeFlowReport,
  aCycleTimeReport,
  aCaseSummary,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  anIssue,
  anIssueType,
  aProject,
  aProjectWorkflow,
  aServerAgent,
  aStack,
  aStackRef,
  aUserRef,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { openFilters } from '../../test/filters'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'

vi.setConfig({ testTimeout: 60_000 })

type AreaProposal = components['schemas']['AreaProposal']

const KEY = 'PRJ-1'
const ISSUE_ROUTE = `/issues/${KEY}`
const CLASSIFICATION_ROUTE = '/projects/p1/settings/classification'
const SUMMARY = 'Refunds now reach the card within a day.'

/** Anything on screen that is about sorting; a sortable column's "Sort by" is not. */
const SORTING_WORDS = /waiting to be sorted|sort unsorted|sorting|proposed (new )?area|suggested/i

const value = (id: string, name: string) => ({ id, parentId: null, name, path: id, color: null })

const AREA: ClassificationDimension = {
  id: 'd-area',
  key: 'area',
  name: 'Area',
  cardinality: 'MULTI',
  hierarchical: false,
  locked: false,
  appliesTo: 'BOTH',
  values: [value('a-pay', 'Payments'), value('a-chk', 'Checkout'), value('a-ref', 'Payments › Refunds')],
}

const AUDIENCE: ClassificationDimension = {
  id: 'd-aud',
  key: 'audience',
  name: 'Audience',
  cardinality: 'SINGLE',
  hierarchical: false,
  locked: false,
  appliesTo: 'ISSUE',
  values: [value('u-cus', 'Customer facing'), value('u-ope', 'Operator facing'), value('u-int', 'Internal')],
}

const STACKS = [aStack({ id: 'st1', name: 'Backend' }), aStack({ id: 'st2', name: 'Web', position: 1 })]

const unsorted = (overrides: Partial<Issue> = {}) =>
  anIssue({
    key: KEY,
    title: 'Refund is slow',
    type: anIssueType({ id: 'ty-task', name: 'Sub-task', level: 'TASK' }),
    ...overrides,
  })

const sorted = (overrides: Partial<Issue> = {}) =>
  unsorted({
    area: { id: 'a-pay', name: 'Payments' },
    audience: { id: 'u-ope', name: 'Operator facing' },
    stackId: 'st1',
    stack: aStackRef({ id: 'st1', name: 'Backend' }),
    summary: SUMMARY,
    suggested: ['AREA', 'AUDIENCE', 'STACK', 'SUMMARY'],
    ...overrides,
  })

const PROJECT: Project = aProject({ id: 'p1' })

const DASHBOARD: RepositoryDashboard = {
  generatedAt: '2026-08-01T09:00:00Z',
  lifecycle: [],
  health: [],
  healthComputedAt: '2026-08-01T08:00:00Z',
  byFeature: [
    { id: 'a-pay', label: 'Payments', segments: [{ key: 'DRAFT', count: 3, filter: { lifecycleStatus: ['DRAFT'] } }] },
  ],
  byOwner: [],
  byLastRun: [],
  automationCoverage: { automated: 0, toBeAutomated: 0, manual: 0, notAutomatable: 0, coveragePercent: 0 },
  recentActivity: [],
}

interface World {
  ai: boolean
  keys: PermissionKey[]
  issue: Issue
  proposals: AreaProposal[]
  jobs: AiJob[]
}

let world: World

function read(path: string): unknown {
  const bare = path.replace(/\?.*$/, '')
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(world.keys)
  if (bare === '/projects') return [PROJECT]
  if (bare === '/issues') return []
  if (bare === `/issues/${KEY}`) return world.issue
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases)$/.test(bare)) return []
  if (bare === '/projects/p1') return PROJECT

  const sub = /^\/projects\/p1\/(.+)$/.exec(bare)?.[1]
  switch (sub) {
    case 'workflow':
      return aProjectWorkflow()
    case 'settings':
      return projectSettings({ projectId: 'p1' })
    case 'stacks':
      return STACKS
    case 'classification':
      return [AREA, AUDIENCE]
    case 'area-proposals':
      return world.proposals
    case 'members':
      return [aUserRef()]
    case 'server-agent':
      return aServerAgent()
    case 'ai-jobs':
      return anAiJobPage({ items: world.jobs, total: world.jobs.length })
    case 'cases':
      return { items: [aCaseSummary()], facets: [], page: 0, size: 25, total: 1 }
    case 'dashboard':
      return DASHBOARD
    case 'budget-burn':
      return aBudgetBurn()
    case 'analytics/cycle-time':
      return aCycleTimeReport()
    case 'analytics/flow':
      return aCumulativeFlowReport()
    case 'reports/capabilities':
      return { formats: ['HTML', 'MD'], types: ['aggregate_execution', 'coverage_matrix', 'run_summary'] }
    case 'releases':
    case 'reports':
    case 'reports/jobs':
    case 'runs':
    case 'plans':
    case 'doc-pages':
    case 'suites':
    case 'case-verifications':
    case 'conditions':
    case 'step-suggestions':
    case 'tags':
      return []
  }
  throw new Error(`unmocked read: ${path}`)
}

function mockApi(overrides: Partial<World> = {}) {
  world = { ai: true, keys: MEMBER_KEYS, issue: sorted(), proposals: [], jobs: [], ...overrides }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }) as never)
  // A by-hand write answers the whole issue with the named fields set and no longer suggested.
  const patch = vi.spyOn(api, 'patch').mockImplementation((async (path: string, body: Record<string, unknown>) => {
    if (path !== `/issues/${KEY}`) throw new Error(`unmocked write: ${path}`)
    const issue = { ...world.issue }
    const named = (dimension: ClassificationDimension, id: unknown) => {
      const found = dimension.values.find((entry) => entry.id === id)
      return found ? { id: found.id, name: found.name } : null
    }
    if ('areaId' in body) Object.assign(issue, { area: named(AREA, body.areaId), proposedArea: null })
    if ('audienceId' in body) issue.audience = named(AUDIENCE, body.audienceId)
    if ('summary' in body) issue.summary = body.summary as string | null
    if ('stackId' in body) {
      const stack = STACKS.find((entry) => entry.id === body.stackId)
      issue.stackId = stack?.id ?? null
      issue.stack = stack ? aStackRef({ id: stack.id, name: stack.name }) : null
    }
    const written = { areaId: 'AREA', audienceId: 'AUDIENCE', summary: 'SUMMARY', stackId: 'STACK' } as const
    const gone = Object.entries(written).flatMap(([member, field]) => (member in body ? [field] : []))
    issue.suggested = issue.suggested.filter((field) => !(gone as string[]).includes(field))
    world.issue = issue
    return issue
  }) as never)
  return { post, patch }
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
              <TestProviders client={createTestQueryClient()} route={route} userId="u1">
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

/** The issue page once its lists have arrived: a select without its options proves nothing. */
async function issueReady() {
  const area = await screen.findByTestId('Issue.AreaSelect')
  await within(area).findByRole('option', { name: 'Checkout' })
  return area
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey('u1')
})

afterEach(() => {
  vi.unstubAllGlobals()
  forgetModelKey('u1')
})

describe('Issue sorting journeys (plan 040)', () => {
  it('J1 TP-001 AC6 AC7: a Member opens an issue, reads the four values and presses Confirm', async () => {
    const { post } = mockApi()
    post.mockImplementation((async (path: string) => {
      if (path !== `/issues/${KEY}/sorting/confirm`) throw new Error(`unmocked write: ${path}`)
      world.issue = { ...world.issue, suggested: [] }
      return world.issue
    }) as never)
    const { user } = open(ISSUE_ROUTE)

    const area = await issueReady()
    expect(screen.getByTestId('Issue.Summary')).toHaveTextContent(SUMMARY)
    expect(area).toHaveDisplayValue('Payments')
    expect(screen.getByTestId('Issue.AudienceSelect')).toHaveDisplayValue('Operator facing')
    expect(screen.getByTestId('Issue.Stack.Select')).toHaveDisplayValue('Backend')
    expect(screen.getAllByText(/^suggested$/i).length).toBeGreaterThanOrEqual(3)

    await user.click(screen.getByTestId('Issue.ConfirmSortingButton'))

    await waitFor(() => expect(screen.queryAllByText(/^suggested$/i)).toHaveLength(0))
    expect(screen.queryByTestId('Issue.ConfirmSortingButton')).not.toBeInTheDocument()
    expect(post.mock.calls.map(([path]) => path)).toEqual([`/issues/${KEY}/sorting/confirm`])
    expect(screen.getByTestId('Issue.AreaSelect')).toHaveDisplayValue('Payments')
  })

  it('J2 TP-002 AC11 AC12: a Manager adds, renames, maps and dismisses proposed areas', async () => {
    drivingAFailedWrite() // The last proposal was decided elsewhere: the dismiss is a 404.
    const proposal = (name: string, issueCount: number): AreaProposal => ({
      name,
      issueCount,
      issueKeys: Array.from({ length: issueCount }, (_, index) => `PRJ-${index + 1}`),
    })
    const { post } = mockApi({
      keys: MANAGER_KEYS,
      proposals: [proposal('Refunds', 3), proposal('Exports', 1), proposal('Chargebacks', 2), proposal('Legacy', 1)],
    })
    post.mockImplementation((async (path: string, body: { name: string }) => {
      const action = /^\/projects\/p1\/area-proposals\/(accept|dismiss)$/.exec(path)?.[1]
      if (!action) throw new Error(`unmocked write: ${path}`)
      world.proposals = world.proposals.filter((entry) => entry.name !== body.name)
      if (body.name === 'Legacy') throw new ApiError(404, 'No issue carries that name.')
      return action === 'accept' ? value('a-new', body.name) : undefined
    }) as never)
    const { user } = open(CLASSIFICATION_ROUTE)

    /** Every decision removes its row, so the next one to decide is always the first. */
    const first = async (name: string, left: number) => {
      await waitFor(() => expect(screen.getAllByTestId('Classification.ProposalAcceptButton')).toHaveLength(left))
      const row = screen.getAllByTestId('Classification.ProposalAcceptButton')[0].closest<HTMLElement>('li, tr')!
      expect(within(row).getByRole('textbox')).toHaveValue(name)
      return within(row)
    }

    const list = await screen.findByTestId('Classification.ProposalList')
    const refunds = await first('Refunds', 4)
    expect(list).toHaveTextContent('3')
    await user.click(refunds.getByTestId('Classification.ProposalAcceptButton'))

    const exports = await first('Exports', 3)
    await user.clear(exports.getByRole('textbox'))
    await user.type(exports.getByRole('textbox'), 'Data export')
    await user.click(exports.getByTestId('Classification.ProposalAcceptButton'))

    const chargebacks = await first('Chargebacks', 2)
    await user.selectOptions(chargebacks.getByTestId('Classification.ProposalMapSelect'), 'a-pay')

    const legacy = await first('Legacy', 1)
    await user.click(legacy.getByTestId('Classification.ProposalDismissButton'))

    await waitFor(() => expect(screen.queryByTestId('Classification.ProposalList')).not.toBeInTheDocument())
    expect(post.mock.calls.map(([path, body]) => [path.split('/').pop(), body])).toEqual([
      ['accept', expect.objectContaining({ name: 'Refunds' })],
      ['accept', expect.objectContaining({ name: 'Exports', newName: 'Data export' })],
      ['accept', expect.objectContaining({ name: 'Chargebacks', areaId: 'a-pay' })],
      ['dismiss', { name: 'Legacy' }],
    ])
  })

  it('J3 TP-003 AC3 AC16: AI work queues the unsorted issues and runs the waiting row on my key', async () => {
    const { post } = mockApi({ issue: unsorted() })
    post.mockImplementation((async (path: string) => {
      if (path !== '/projects/p1/sorting/request') throw new Error(`unmocked write: ${path}`)
      world.jobs = [
        anAiJob({ kind: 'issues.sort', title: 'Sort new and changed issues', waitingReason: 'NO_SERVER_AGENT' }),
      ]
      return { queued: 3 }
    }) as never)
    const gateway = vi.fn(async () => new Response(null, { status: 202 }))
    vi.stubGlobal('fetch', gateway)
    const { user } = open('/projects/p1/ai')

    await user.click(await screen.findByTestId('AiWork.SortUnsortedButton'))

    const row = await screen.findByTestId('AiWork.Row')
    expect(row).toHaveTextContent('Sort new and changed issues')
    expect(document.body).toHaveTextContent(/\b3\b[^.]*queued|queued[^.]*\b3\b/i)
    // No key yet: the way forward is the key, and nothing is claimed.
    expect(within(row).getByTestId('AiWork.AddKeyLink')).toHaveAttribute('href', '/account/ai')
    expect(gateway).not.toHaveBeenCalled()

    act(() =>
      saveModelKey('u1', { key: 'sk-ant-test-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false }),
    )
    await user.click(within(screen.getByTestId('AiWork.Row')).getByTestId('AiWork.RunButton'))

    await waitFor(() => expect(gateway).toHaveBeenCalledTimes(1))
    expect(String((gateway.mock.calls[0] as unknown[])[0])).toContain('/api/assist/jobs/aj1/run')
  })

  it('AC4 TP-008: with AI off, no screen mentions sorting', async () => {
    mockApi({ ai: false, keys: MANAGER_KEYS, issue: unsorted({ sortingPending: true }) })

    const issuePage = open(ISSUE_ROUTE)
    await issueReady()
    expect(screen.getByTestId('Issue.AudienceSelect')).toBeInTheDocument()
    expect(screen.queryByTestId('Issue.SortingPending')).not.toBeInTheDocument()
    expect(document.body).not.toHaveTextContent(SORTING_WORDS)
    issuePage.unmount()

    const createForm = open('/projects/p1/work/new')
    expect(await screen.findByRole('combobox', { name: /area/i })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: /audience/i })).toBeInTheDocument()
    expect(document.body).not.toHaveTextContent(SORTING_WORDS)
    createForm.unmount()

    const settings = open(CLASSIFICATION_ROUTE)
    await screen.findByTestId('Classification.audience')
    expect(screen.queryByTestId('Classification.ProposalList')).not.toBeInTheDocument()
    expect(document.body).not.toHaveTextContent(SORTING_WORDS)
    settings.unmount()

    open('/projects/p1/ai')
    expect(await screen.findByTestId('NotFound')).toBeInTheDocument()
    expect(screen.queryByTestId('AiWork.SortUnsortedButton')).not.toBeInTheDocument()
    expect(document.body).not.toHaveTextContent(SORTING_WORDS)
  })

  it('AC5 TP-001: a Member sets and then corrects the four values on the issue page', async () => {
    const { patch } = mockApi({ issue: unsorted() })
    const { user } = open(ISSUE_ROUTE)

    const area = await issueReady()
    await user.selectOptions(area, 'a-pay')
    await waitFor(() => expect(screen.getByTestId('Issue.AreaSelect')).toHaveDisplayValue('Payments'))
    await user.selectOptions(screen.getByTestId('Issue.AudienceSelect'), 'u-int')
    await waitFor(() => expect(screen.getByTestId('Issue.AudienceSelect')).toHaveDisplayValue('Internal'))
    await user.selectOptions(screen.getByTestId('Issue.Stack.Select'), 'st2')
    await waitFor(() => expect(screen.getByTestId('Issue.Stack.Select')).toHaveDisplayValue('Web'))
    await user.click(screen.getByTestId('Issue.Summary'))
    await user.type(screen.getByRole('textbox', { name: /summary/i }), 'Refunds are faster.{Enter}')
    await waitFor(() => expect(screen.getByTestId('Issue.Summary')).toHaveTextContent('Refunds are faster.'))

    await user.selectOptions(screen.getByTestId('Issue.AreaSelect'), 'a-chk')
    await waitFor(() => expect(screen.getByTestId('Issue.AreaSelect')).toHaveDisplayValue('Checkout'))

    expect(patch.mock.calls.map(([, body]) => body)).toEqual([
      expect.objectContaining({ areaId: 'a-pay' }),
      expect.objectContaining({ audienceId: 'u-int' }),
      expect.objectContaining({ stackId: 'st2' }),
      expect.objectContaining({ summary: 'Refunds are faster.' }),
      expect.objectContaining({ areaId: 'a-chk' }),
    ])

    // A refused save restores what was there and says why.
    drivingAFailedWrite()
    patch.mockRejectedValueOnce(new ApiError(400, 'Payments has been retired.'))
    await user.selectOptions(screen.getByTestId('Issue.AreaSelect'), 'a-pay')

    expect((await screen.findAllByText(/Payments has been retired/)).length).toBeGreaterThan(0)
    expect(screen.getByTestId('Issue.AreaSelect')).toHaveDisplayValue('Checkout')
  })

  it('AC12 TP-058: a Member gets no proposal action and can still give one issue an existing area', async () => {
    const { post, patch } = mockApi({
      issue: unsorted({ proposedArea: 'Refunds' }),
      proposals: [{ name: 'Refunds', issueCount: 2, issueKeys: [KEY, 'PRJ-2'] }],
    })

    const settings = open(CLASSIFICATION_ROUTE)
    const list = await screen.findByTestId('Classification.ProposalList')
    expect(list).toHaveTextContent('Refunds')
    expect(list).toHaveTextContent('2')
    expect(screen.queryByTestId('Classification.ProposalAcceptButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Classification.ProposalMapSelect')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Classification.ProposalDismissButton')).not.toBeInTheDocument()
    settings.unmount()

    const { user } = open(ISSUE_ROUTE)
    const area = await issueReady()
    expect(screen.getByTestId('Issue.ProposedArea')).toHaveTextContent('Proposed new area: Refunds')
    expect(screen.queryByTestId('Issue.AddProposedAreaButton')).not.toBeInTheDocument()

    await user.selectOptions(area, 'a-pay')

    await waitFor(() => expect(screen.queryByTestId('Issue.ProposedArea')).not.toBeInTheDocument())
    expect(patch.mock.calls.map(([, body]) => body)).toEqual([expect.objectContaining({ areaId: 'a-pay' })])
    expect(post).not.toHaveBeenCalled()
  })

  it('AC14 TP-059: the case form, filters, dashboard and reports say Area and show no tree', async () => {
    mockApi({ keys: MANAGER_KEYS })

    const filters = open('/projects/p1/cases')
    await screen.findByTestId('Cases.Filters.Open')
    await openFilters(filters.user, 'Cases.Filters')
    const filter = await screen.findByRole('combobox', { name: 'Filter by area' })
    expect(within(filter).getByRole('option', { name: 'Area: any' })).toBeInTheDocument()
    expect(within(filter).getByRole('option', { name: 'Payments › Refunds' }).textContent).toBe('Payments › Refunds')
    expect(screen.queryByRole('combobox', { name: /feature|audience/i })).not.toBeInTheDocument()
    filters.unmount()

    const form = open('/projects/p1/cases/new')
    const classification = await screen.findByTestId('CaseEditor.Classification')
    expect(classification).toHaveTextContent('Area')
    expect(classification).not.toHaveTextContent(/feature|audience/i)
    expect(within(classification).queryByRole('tree')).not.toBeInTheDocument()
    form.unmount()

    const dashboard = open('/projects/p1/analytics')
    expect(await screen.findByText('By area')).toBeInTheDocument()
    expect(screen.queryByText('By feature')).not.toBeInTheDocument()
    dashboard.unmount()

    const { user } = open('/projects/p1/reports')
    await user.click(await screen.findByTestId('Reports.GenerateButton'))
    await user.selectOptions(
      await screen.findByRole('combobox', { name: /report/i }),
      await screen.findByTestId('Reports.Generate.Type.aggregate_execution'),
    )
    const dialog = screen.getByRole('dialog')
    expect(await within(dialog).findByText('Areas')).toBeInTheDocument()
    expect(dialog).not.toHaveTextContent(/feature/i)
  })

  it('AC16 TP-065: the queue button says how many were queued, or that none needed it', async () => {
    const { post } = mockApi({ issue: unsorted() })
    let queued = 3
    post.mockImplementation((async (path: string) => {
      if (path !== '/projects/p1/sorting/request') throw new Error(`unmocked write: ${path}`)
      return { queued }
    }) as never)
    const { user } = open('/projects/p1/ai')

    await user.click(await screen.findByTestId('AiWork.SortUnsortedButton'))
    await waitFor(() => expect(document.body).toHaveTextContent(/\b3\b[^.]*queued|queued[^.]*\b3\b/i))

    queued = 0
    await user.click(screen.getByTestId('AiWork.SortUnsortedButton'))
    await waitFor(() => expect(document.body).toHaveTextContent(/none needed|nothing needed|no issues? needed/i))
    expect(post).toHaveBeenCalledTimes(2)
  })
})
