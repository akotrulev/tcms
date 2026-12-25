import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import type { BoardCard, EffectivePermissions, PermissionKey } from '../api/types'
import {
  aBudgetBurn,
  aBurnUpReport,
  aClient,
  aClientBillingSummary,
  aClientContact,
  aClientDetail,
  aClientRef,
  aCumulativeFlowReport,
  aCycleTimeReport,
  anAssistStatus,
  anEpicTimeRollup,
  anIssue,
  anIssueSummary,
  anIssueType,
  aPersonCapacity,
  aProject,
  aProjectWorkflow,
  aSelfCapacity,
  aStaffingCapacityView,
  aStatusRef,
  aTimeRollup,
  aTimesheetPeriod,
  aToday,
  projectSettings,
  aRefinement,
} from '../test/fixtures'
import { allModules, heldPermissions } from '../test/permissions'
import { createTestQueryClient } from '../test/queryClient'
import { TestProviders } from '../test/TestProviders'
import { ColorSchemeProvider } from './colorScheme'
import { AppRouter } from './router'

/**
 * Every panel, column and field a switched-off module takes with it on a screen that is not its own
 * (plan 050, "Where each module shows itself"), one row each: drawn with the module on, absent and
 * never read with it off.
 */

const TIMEOUT = 30_000

type Module = keyof EffectivePermissions['modules']

const KEYS: PermissionKey[] = [
  'project:read',
  'project:contribute',
  'project:settings',
  'project:create',
  'issue:write',
  'time:log',
  'time:approve',
  'company:read',
  'company:settings',
  'staffing:directory',
  'client:read',
  'client:edit',
  'ratecard:read',
  'billing:read',
]

const EPIC = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC', countsTowardCompletion: false })
const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })

const CARD: BoardCard = {
  id: 'ACME-118',
  title: 'Guest checkout',
  derived: false,
  sourceType: 'ISSUE',
  sourceId: 'aaaaaaaa-1111-4111-8111-aaaaaaaaaaaa',
  kind: 'ISSUE',
  description: null,
  status: { name: 'Ready', kind: 'NOT_STARTED' },
  priority: 'MEDIUM',
  dueDate: null,
  overdue: false,
  projectId: 'p1',
  projectKey: 'ACME',
  linkedKey: null,
  allowedTransitions: [],
}

const EMPTY_DASHBOARD = {
  generatedAt: '2026-08-01T09:00:00Z',
  lifecycle: [],
  health: [],
  healthComputedAt: '2026-08-01T08:00:00Z',
  byFeature: [],
  byOwner: [],
  byLastRun: [],
  automationCoverage: { automated: 0, toBeAutomated: 0, manual: 0, notAutomatable: 0, coveragePercent: 0 },
  recentActivity: [],
}

function answer(modules: EffectivePermissions['modules'], path: string): unknown {
  const project = aProject({ id: 'p1', key: 'ACME', client: modules.clients ? aClientRef() : null })
  const summary = (key: string, type: typeof EPIC) => anIssueSummary({ key, title: `Title ${key}`, type })

  if (/^\/me\/permissions/.test(path)) return { ...heldPermissions(KEYS), modules }
  if (/^\/home\/today(\?|$)/.test(path)) return aToday()
  if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (/^\/projects\/p1\/classification$/.test(path)) return []
  if (/^\/projects(\?|$)/.test(path)) return [project]
  if (/^\/projects\/p1$/.test(path)) return project
  if (/\/dashboard(\?|$)/.test(path)) return EMPTY_DASHBOARD
  if (/\/settings$/.test(path)) return projectSettings({ projectId: 'p1' })
  if (/\/settings\/client-options$/.test(path)) return [{ id: 'cl1', name: 'Acme Retail' }]
  if (/\/workflow$/.test(path)) return aProjectWorkflow({ statuses: [aStatusRef()], types: [EPIC, STORY] })
  if (/\/budget-burn$/.test(path)) return aBudgetBurn({ basis: 'HOURS', budgetHours: 100 })
  if (/\/analytics\/burn-up/.test(path)) return aBurnUpReport()
  if (/\/analytics\/cycle-time/.test(path)) return aCycleTimeReport()
  if (/\/analytics\/flow/.test(path)) return aCumulativeFlowReport()
  if (/^\/cases\/search/.test(path)) return { items: [], page: 0, size: 25, total: 0 }
  if (path.includes('/ai-proposals')) return { items: [], page: 0, size: 20, total: 0 }
  if (/^\/board\?/.test(path)) return [CARD]
  if (/^\/issues\/[^/]+\/(comments|test-cases|doc-links|case-suggestions)$/.test(path)) return []
  if (/^\/issues\/[^/]+\/refinement$/.test(path)) return aRefinement()
  if (/^\/issues\/search/.test(path)) return []
  if (/^\/issues\/ACME-101$/.test(path)) return anIssue({ key: 'ACME-101', type: EPIC, projectId: 'p1' })
  if (/^\/issues\/ACME-118$/.test(path)) return anIssue({ key: 'ACME-118', type: STORY, projectId: 'p1' })
  if (/^\/issues(\?|$)/.test(path)) {
    return path.includes('level=EPIC') ? [summary('ACME-101', EPIC)] : [summary('ACME-118', STORY)]
  }
  if (/^\/timesheets\/periods\/current/.test(path)) return aTimesheetPeriod()
  if (/^\/time\/rollup\/issues\?/.test(path)) return [aTimeRollup({ issueKey: 'ACME-118' })]
  if (/^\/time\/rollup\/issues\//.test(path)) return aTimeRollup({ issueKey: 'ACME-118' })
  if (/^\/time\/rollup\/epics\//.test(path)) return anEpicTimeRollup({ epicKey: 'ACME-101' })
  if (/^\/staffing\/capacity\/me/.test(path)) return aSelfCapacity()
  if (/^\/staffing\/capacity/.test(path)) return aStaffingCapacityView({ people: [aPersonCapacity()] })
  if (/^\/clients\/cl1\/billing$/.test(path)) return aClientBillingSummary()
  if (/^\/clients\/cl1$/.test(path)) return aClientDetail({ client: aClient(), contacts: [aClientContact()] })
  if (/^\/clients(\?|$)/.test(path)) return [aClient()]
  if (/^\/(users|timesheets\/periods|rate-cards)(\?|$)/.test(path)) return []
  if (/^\/projects\/p1\/(members|releases|stacks|boards|labels|backlog|doc-pages\/search)/.test(path)) return []

  throw new Error(`unmocked read: ${path}`)
}

function open(route: string, modules: EffectivePermissions['modules']) {
  const get = vi
    .spyOn(api, 'get')
    .mockImplementation((async (path: string) => answer(modules, path)) as typeof api.get)
  get.mockClear()
  const view = render(
    <TestProviders client={createTestQueryClient()} route={route} userId="u1">
      <ColorSchemeProvider>
        <AppRouter />
      </ColorSchemeProvider>
    </TestProviders>,
  )
  return { ...view, paths: () => get.mock.calls.map(([path]) => path) }
}

interface Surface {
  name: string
  module: Module
  route: string
  /** Drawn either way: its arrival says the screen has loaded. */
  anchor: () => Promise<unknown>
  drawn: () => Promise<unknown>
  absent: () => unknown
  /** The read the surface makes, which must not happen with its module off. */
  read?: RegExp
  /** What a reader does before the surface is on screen. */
  reach?: () => Promise<void>
}

const testId = (id: string) => () => screen.findByTestId(id)
const noTestId = (id: string) => () => expect(screen.queryByTestId(id)).toBeNull()
const text = (value: string | RegExp) => () => screen.findByText(value)
const noText = (value: string | RegExp) => () => expect(screen.queryByText(value)).toBeNull()

const byTestId = (name: string, module: Module, route: string, anchor: string, id: string, read?: RegExp): Surface => ({
  name,
  module,
  route,
  anchor: testId(anchor),
  drawn: testId(id),
  absent: noTestId(id),
  read,
})

const SETTINGS = '/projects/p1/settings/general'

const SURFACES: Surface[] = [
  byTestId('My work: This period', 'time', '/my-work', 'MyWork.Issues.Row', 'MyWork.Period', /^\/timesheets\//),
  byTestId('My work: Timesheet approvals link', 'time', '/my-work', 'MyWork.Issues.Row', 'MyWork.Awaiting.Approvals'),
  byTestId('My work: capacity figure', 'staffing', '/my-work', 'MyWork.Period.Logged', 'MyWork.Period.Capacity', /^\/staffing\//),
  byTestId('My work: capacity meter', 'staffing', '/my-work', 'MyWork.Period.Logged', 'MyWork.Period.Meter', /^\/staffing\//),
  byTestId('Timesheet: capacity tile', 'staffing', '/timesheets', 'Timesheet.Kpi.Logged', 'Timesheet.Kpi.Capacity', /^\/staffing\//),
  byTestId('Issue: Time panel', 'time', '/issues/ACME-118', 'Issue.Moves', 'Issue.Time', /^\/time\//),
  byTestId('Issue: Logged in Details', 'time', '/issues/ACME-118', 'Issue.Moves', 'Issue.Details.Logged', /^\/time\//),
  byTestId('Epic: Estimate vs actual', 'time', '/issues/ACME-101', 'Issue.Moves', 'Issue.Time.Epic', /^\/time\//),
  byTestId('Work table: Logged column', 'time', '/projects/p1/work', 'WorkTable.Table', 'WorkTable.Row.Logged', /^\/time\//),
  byTestId('Work table: tracking footnote', 'time', '/projects/p1/work', 'WorkTable.Table', 'WorkTable.MoneyBoundary'),
  {
    name: 'Work table: Logged in the column picker',
    module: 'time',
    route: '/projects/p1/work',
    anchor: testId('WorkTable.Table'),
    reach: async () => {
      const user = userEvent.setup()
      await user.click(await screen.findByTestId('WorkTable.Filters.Open'))
      await user.click(await screen.findByTestId('WorkTable.Columns'))
      await screen.findByTestId('WorkTable.Columns.est')
    },
    drawn: testId('WorkTable.Columns.logged'),
    absent: noTestId('WorkTable.Columns.logged'),
  },
  {
    name: 'Analytics: Estimate accuracy',
    module: 'time',
    route: '/projects/p1/analytics',
    anchor: testId('AnalyticsPage.Header'),
    drawn: text('Estimate accuracy'),
    absent: noText('Estimate accuracy'),
    read: /^\/time\//,
  },
  byTestId('Settings: Time panel', 'time', SETTINGS, 'GeneralSettings.Types.Panel', 'GeneralSettings.Time.Panel'),
  byTestId('Settings: Client panel', 'clients', SETTINGS, 'GeneralSettings.Types.Panel', 'GeneralSettings.Client.Panel', /client-options/),
  byTestId('Settings: Budget row', 'billing', SETTINGS, 'GeneralSettings.trackTime', 'GeneralSettings.Budget.Ceiling', /budget-burn/),
  {
    name: 'Settings: budget note',
    module: 'billing',
    route: SETTINGS,
    anchor: testId('GeneralSettings.trackTime'),
    drawn: text(/A budget is a ceiling/),
    absent: noText(/A budget is a ceiling/),
  },
  byTestId('Overview: client', 'clients', '/projects/p1', 'ProjectOverview.Header', 'ProjectOverview.Client'),
  byTestId('Overview: budget meter', 'billing', '/projects/p1', 'ProjectOverview.Header', 'ProjectOverview.Budget', /budget-burn/),
  byTestId('Projects: client filter', 'clients', '/projects', 'Projects.Card', 'Projects.ClientFilter', /^\/clients/),
  byTestId('Projects: client on a card', 'clients', '/projects', 'Projects.Card', 'Projects.Card.Client', /^\/clients/),
  {
    name: 'New project: Client field',
    module: 'clients',
    route: '/projects',
    anchor: testId('Projects.Card'),
    reach: async () => {
      const button = await screen.findByTestId('Projects.New')
      await waitFor(() => expect(button).toBeEnabled())
      await userEvent.setup().click(button)
      await screen.findByTestId('Projects.Create.Name')
    },
    drawn: testId('Projects.Create.Client'),
    absent: noTestId('Projects.Create.Client'),
    read: /^\/clients/,
  },
  byTestId('Client: billing panel', 'billing', '/clients/cl1', 'Client.Contacts', 'Client.Billing', /billing/),
  byTestId('Client: billing tiles', 'billing', '/clients/cl1', 'Client.Contacts', 'Client.Billing.Kpi.Hours', /billing/),
  byTestId('Client: rate card panel', 'billing', '/clients/cl1', 'Client.Contacts', 'Client.RateCard', /rate-cards/),
  byTestId('Capacity: Utilisation', 'time', '/staffing', 'Staffing.Timeline', 'Staffing.Utilisation'),
]

describe('A module’s panels, columns and fields on other screens', () => {
  it.each(SURFACES)('draws $name with $module on', { timeout: TIMEOUT }, async (surface) => {
    open(surface.route, allModules())

    await surface.anchor()
    await surface.reach?.()

    // Waited on as one: a cell is replaced when the read behind it lands.
    await waitFor(async () => expect(await surface.drawn()).toBeInTheDocument())
  })

  it.each(SURFACES)('leaves $name out, unread, with $module off', { timeout: TIMEOUT }, async (surface) => {
    const { paths } = open(surface.route, allModules({ [surface.module]: false }))

    await surface.anchor()
    await surface.reach?.()

    surface.absent()
    if (surface.read) expect(paths().filter((path) => surface.read!.test(path))).toEqual([])
  })

  it('ignores a client filter left in the address while Clients is off', { timeout: TIMEOUT }, async () => {
    open('/projects?client=cl1', allModules({ clients: false }))

    expect(await screen.findByTestId('Projects.Card')).toBeInTheDocument()
  })

  it('shows a module route as loading, neither its page nor switched off, until the switches are known', async () => {
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (/^\/me\/permissions/.test(path)) return new Promise(() => {})
      return answer(allModules(), path)
    }) as typeof api.get)
    render(
      <TestProviders client={createTestQueryClient()} route="/timesheets" userId="u1">
        <ColorSchemeProvider>
          <AppRouter />
        </ColorSchemeProvider>
      </TestProviders>,
    )

    expect(await screen.findByTestId('Route.Loading')).toBeInTheDocument()
    expect(screen.queryByTestId('ModuleOff.Page')).toBeNull()
    expect(screen.queryByTestId('Timesheet.Kpi.Logged')).toBeNull()
  })
})
