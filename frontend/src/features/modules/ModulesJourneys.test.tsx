import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { createAppQueryClient } from '../../app/queryClient'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { ApiError, api } from '../../api/client'
import type { BoardCard, EffectivePermissions, PermissionKey, RepositoryDashboard } from '../../api/types'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import { useNotify } from '../../notifications/useNotify'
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
} from '../../test/fixtures'
import { MEMBER_KEYS, allModules, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

/**
 * The journeys and screen criteria of the company module switches (plan 050, task Q2).
 *
 * Every screen is reached through the app's own router, and the one double behind them answers as the
 * server is specified to: a read of a module that is off is refused `module-off`, so a panel that
 * still asks for it fails the test as well as one that still draws.
 *
 * Every absence is asserted after something else on the same screen has arrived, and `AC13` asserts
 * the same places present with the modules on.
 */

/** Each test walks several screens, and every one of them is a lazy chunk. */
const JOURNEY_TIMEOUT = 60_000

const ADMIN_KEYS: PermissionKey[] = [
  'project:read',
  'project:contribute',
  'project:settings',
  'project:members',
  'project:audit',
  'project:create',
  'case:create',
  'issue:write',
  'time:log',
  'time:approve',
  'company:read',
  'company:settings',
  'company:teams',
  'company:idp',
  'token:issue',
  'audit:view',
  'staffing:directory',
  'client:read',
  'client:create',
  'client:edit',
  'ratecard:read',
  'ratecard:manage',
  'billing:read',
  'billing:budget',
  'billing:invoice',
]

type CompanyModules = EffectivePermissions['modules']
type Module = 'Time' | 'Staffing' | 'Clients' | 'Billing'

const switchedOff = (module: Module) =>
  `${module} is switched off for this company. A company administrator can switch it on under Administration → Modules.`

const refusal = (module: Module) =>
  new ApiError(403, switchedOff(module), null, null, null, 'Switched off', null, null, null, 'module-off')

/** What the company holds and who is asking. A test writes to it to stand for another administrator. */
interface World {
  modules: CompanyModules
  keys: PermissionKey[]
}

const PROJECT = 'p1'
const EPIC_TYPE = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC', countsTowardCompletion: false })
const STORY_TYPE = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })

const issue = (key: string) =>
  anIssue({
    key,
    title: key === 'ACME-101' ? 'Checkout rebuild' : 'Guest checkout',
    type: key === 'ACME-101' ? EPIC_TYPE : STORY_TYPE,
    projectId: PROJECT,
    projectKey: 'ACME',
    estimateHours: 8,
  })

const card: BoardCard = {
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
  projectId: PROJECT,
  projectKey: 'ACME',
  linkedKey: null,
  allowedTransitions: [],
}

const DASHBOARD: RepositoryDashboard = {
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

/** Which module a read belongs to, or `null` for a path no switch covers. */
function moduleOf(path: string): Module | null {
  if (/^\/(clients\/[^/]+\/billing|billing|rate-cards|budgets|invoices|expenses)\b/.test(path)) return 'Billing'
  if (/^\/projects\/[^/]+\/budget(-burn)?$/.test(path)) return 'Billing'
  if (/^\/(timesheets|time)\//.test(path) || /^\/timesheets(\?|$)/.test(path)) return 'Time'
  if (/^\/staffing\//.test(path) || /^\/projects\/[^/]+\/staffing(\?|$)/.test(path)) return 'Staffing'
  if (/^\/clients(\?|\/|$)/.test(path) || /\/settings\/client-options$/.test(path)) return 'Clients'
  return null
}

const isOn = (world: World, module: Module) =>
  world.modules[module.toLowerCase() as keyof CompanyModules]

function answer(world: World, path: string): unknown {
  const owner = moduleOf(path)
  if (owner !== null && !isOn(world, owner)) throw refusal(owner)

  const client = world.modules.clients ? aClientRef() : null
  const project = aProject({ id: PROJECT, key: 'ACME', name: 'Acme Storefront', client })

  if (/^\/me\/permissions(\?|$)/.test(path)) {
    return {
      ...heldPermissions(world.keys, {}, path.includes('projectId=') ? PROJECT : null),
      modules: { ...world.modules },
    }
  }
  if (/^\/home\/today(\?|$)/.test(path)) return aToday()
  if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (/^\/projects\/p1\/classification$/.test(path)) return []
  if (path === '/users') return []
  if (/^\/projects(\?|$)/.test(path)) return [project]
  if (/^\/projects\/[^/]+$/.test(path)) return project
  if (/^\/projects\/[^/]+\/dashboard(\?|$)/.test(path)) return DASHBOARD
  if (/^\/projects\/[^/]+\/settings$/.test(path)) return projectSettings({ projectId: PROJECT })
  if (/\/settings\/client-options$/.test(path)) return [{ id: 'cl1', name: 'Acme Retail' }]
  if (/^\/projects\/[^/]+\/workflow$/.test(path)) {
    return aProjectWorkflow({ statuses: [aStatusRef()], types: [EPIC_TYPE, STORY_TYPE] })
  }
  if (/^\/projects\/[^/]+\/budget-burn$/.test(path)) {
    return aBudgetBurn({ basis: 'HOURS', budgetHours: 100, approvedHours: 25, burnPercent: 25 })
  }
  if (/^\/projects\/[^/]+\/(members|releases|stacks|boards|labels|backlog)(\?|$)/.test(path)) return []
  if (/^\/projects\/[^/]+\/analytics\/burn-up(\?|$)/.test(path)) return aBurnUpReport()
  if (/^\/projects\/[^/]+\/analytics\/cycle-time(\?|$)/.test(path)) return aCycleTimeReport()
  if (/^\/projects\/[^/]+\/analytics\/flow(\?|$)/.test(path)) return aCumulativeFlowReport()
  if (/^\/projects\/[^/]+\/doc-pages\/search(\?|$)/.test(path)) return []
  if (/^\/cases\/search(\?|$)/.test(path)) return { items: [], page: 0, size: 25, total: 0 }
  if (path.includes('/ai-proposals')) return { items: [], page: 0, size: 20, total: 0 }
  if (/^\/board\?/.test(path)) return [card]

  if (/^\/issues\/search(\?|$)/.test(path)) return []
  if (/^\/issues\/[^/]+\/(comments|test-cases|doc-links|case-suggestions)$/.test(path)) return []
  if (/^\/issues\/[^/]+\/refinement$/.test(path)) return aRefinement()
  if (/^\/issues\/[^/?]+$/.test(path)) return issue(path.split('/')[2])
  if (/^\/issues(\?|$)/.test(path)) {
    const epic = path.includes('level=EPIC')
    return [
      anIssueSummary({
        key: epic ? 'ACME-101' : 'ACME-118',
        title: epic ? 'Checkout rebuild' : 'Guest checkout',
        type: epic ? EPIC_TYPE : STORY_TYPE,
      }),
    ]
  }

  if (/^\/timesheets\/periods\/current(\?|$)/.test(path)) return aTimesheetPeriod()
  if (/^\/timesheets\/periods(\?|$)/.test(path)) return []
  if (/^\/time\/rollup\/issues(\?|$)/.test(path)) return []
  if (/^\/time\/rollup\/issues\//.test(path)) return aTimeRollup({ issueKey: 'ACME-118', estimateHours: 8 })
  if (/^\/time\/rollup\/epics\//.test(path)) return anEpicTimeRollup({ epicKey: 'ACME-101' })

  if (/^\/staffing\/capacity\/me(\?|$)/.test(path)) return aSelfCapacity()
  if (/^\/staffing\/capacity(\?|$)/.test(path)) {
    return aStaffingCapacityView({
      people: [
        aPersonCapacity({
          allocatedPercent: 50,
          allocatedCapacityHours: 40,
          freePercent: 50,
          approvedHours: world.modules.time ? 30 : null,
          utilisationPercent: world.modules.time ? 75 : null,
        }),
      ],
    })
  }

  if (/^\/clients\/[^/]+\/billing$/.test(path)) return aClientBillingSummary()
  if (/^\/clients\/[^/]+$/.test(path)) {
    return aClientDetail({ client: aClient(), contacts: [aClientContact()] })
  }
  if (/^\/clients(\?|$)/.test(path)) return [aClient()]
  if (/^\/rate-cards(\?|$)/.test(path)) return []

  throw new Error(`unmocked read: ${path}`)
}

/** Serves one company. `put` is the switch endpoint storing what it is sent. */
function serve(modules: Partial<CompanyModules> = {}, keys: PermissionKey[] = ADMIN_KEYS) {
  const world: World = { modules: allModules(modules), keys }
  const get = vi
    .spyOn(api, 'get')
    .mockImplementation((async (path: string) => answer(world, path)) as typeof api.get)
  const put = vi.spyOn(api, 'put').mockImplementation((async (path: string, body: unknown) => {
    if (path !== '/company/modules') throw new Error(`unmocked write: ${path}`)
    world.modules = { ...(body as CompanyModules) }
    return body
  }) as typeof api.put)
  return { world, get, put }
}

function app() {
  return (
    <ColorSchemeProvider>
      <AppRouter />
    </ColorSchemeProvider>
  )
}

function open(route: string) {
  return render(
    <TestProviders client={createTestQueryClient()} route={route} userId="u1">
      {app()}
    </TestProviders>,
  )
}

/** The app's own query client, for the one behaviour that lives in it: what a refusal does. */
function AppClientTree({ route }: { route: string }) {
  const notify = useNotify()
  const [client] = useState(() => createAppQueryClient({ notify, onUnauthorized: () => {} }))
  return (
    <TestProviders client={client} route={route} userId="u1">
      {app()}
    </TestProviders>
  )
}

const find = (testId: string) => screen.findByTestId(testId)
const gone = (testId: string) => expect(screen.queryByTestId(testId)).toBeNull()

type User = ReturnType<typeof userEvent.setup>

/** Opens a top-bar menu, waits for `ready`, reads the entries it lists and closes it. */
async function entriesOf(user: User, trigger: string, ready: RegExp): Promise<string[]> {
  await user.click(await find(trigger))
  const menu = await screen.findByRole('menu')
  await within(menu).findByRole('menuitem', { name: ready })
  const names = within(menu)
    .getAllByRole('menuitem')
    .map((item) => item.textContent ?? '')
  await user.keyboard('{Escape}')
  await waitFor(() => expect(screen.queryByRole('menu')).toBeNull())
  return names
}

/** The launcher, once its permission-gated entries have arrived. */
const launcher = (user: User) => entriesOf(user, 'Nav.Launcher', /^API tokens/)
const userMenu = (user: User) => entriesOf(user, 'TopBar.UserMenuButton', /Security/)

const listing = (entries: string[], label: string) => entries.filter((entry) => entry.startsWith(label))

/** An off module's address: the switched-off page, naming the module. */
async function switchedOffAt(route: string, module: Module) {
  const view = open(route)
  expect(await find('ModuleOff.Page')).toHaveTextContent(`${module} is switched off`)
  view.unmount()
}

describe('Company module switches', () => {
  it('J1 TP-001 switches Time off through the confirmation, and shows what the server holds when a save is refused', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    const { put } = serve()
    open('/admin/modules')

    await user.click(await find('Modules.Time.Switch'))
    expect(await find('Modules.Confirm.Dialog')).toHaveTextContent('Time')
    expect(put).not.toHaveBeenCalled()
    await user.click(screen.getByTestId('Modules.Confirm.Button'))

    await waitFor(() => expect(screen.getByTestId('Modules.Time.Switch')).not.toBeChecked())
    expect(put.mock.calls[0].slice(0, 2)).toEqual([
      '/company/modules',
      { time: false, staffing: true, clients: true, billing: false },
    ])
    await waitFor(() => expect(screen.getByTestId('Modules.Billing.Switch')).not.toBeChecked())
    const menu = await userMenu(user)
    expect(listing(menu, 'Timesheet')).toEqual([])

    drivingAFailedWrite()
    put.mockRejectedValue(new ApiError(500, 'The server could not save that.'))
    await user.click(screen.getByTestId('Modules.Staffing.Switch'))
    await user.click(await find('Modules.Confirm.Button'))

    await waitFor(() =>
      expect(screen.getByTestId('Modules.Page')).toHaveTextContent(
        /did not save|didn.t save|not saved|could not save|couldn.t save/i,
      ),
    )
    expect(screen.getByTestId('Modules.Staffing.Switch')).toBeChecked()
  })

  it('J2 TP-002 switches Time back on with one press, asking nothing', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    const { put } = serve({ time: false, billing: false })
    open('/admin/modules')

    const time = await find('Modules.Time.Switch')
    await waitFor(() => expect(time).not.toBeChecked())
    await user.click(time)

    await waitFor(() => expect(screen.getByTestId('Modules.Time.Switch')).toBeChecked())
    gone('Modules.Confirm.Dialog')
    expect(put.mock.calls.map((call) => call.slice(0, 2))).toEqual([
      ['/company/modules', { time: true, staffing: true, clients: true, billing: false }],
    ])
    const menu = await userMenu(user)
    expect(listing(menu, 'Timesheets')).toHaveLength(1)
    expect(listing(menu, 'Timesheet approvals')).toHaveLength(1)
  })

  it('J3 TP-003 says an old module address is switched off, and who can change that', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    const off = { time: false, staffing: false, clients: false, billing: false }

    serve(off)
    const administrator = open('/timesheets')
    const page = await find('ModuleOff.Page')
    expect(page).toHaveTextContent('Time is switched off')
    expect(page).toHaveTextContent(/nothing (was|is|has been) deleted/i)
    await user.click(screen.getByTestId('ModuleOff.Manage'))
    expect(await find('Modules.Page')).toBeInTheDocument()
    administrator.unmount()

    serve(off, MEMBER_KEYS)
    for (const [route, module] of [
      ['/timesheets/approvals', 'Time'],
      ['/staffing', 'Staffing'],
      ['/clients/cl1', 'Clients'],
      ['/billing/invoices/inv1', 'Billing'],
    ] as const) {
      const view = open(route)
      const offPage = await find('ModuleOff.Page')
      expect(offPage).toHaveTextContent(`${module} is switched off`)
      await waitFor(() => expect(offPage).toHaveTextContent('Ask a company administrator.'))
      gone('ModuleOff.Manage')
      view.unmount()
    }
  })

  it('AC1 TP-004 lists Modules with four switches for a holder of company settings, and nothing for anybody else', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()

    serve({ staffing: false })
    const administrator = open('/admin/modules')
    await waitFor(async () => expect(await find('Modules.Time.Switch')).toBeChecked())
    expect(screen.getByTestId('Modules.Staffing.Switch')).not.toBeChecked()
    expect(screen.getByTestId('Modules.Clients.Switch')).toBeChecked()
    expect(screen.getByTestId('Modules.Billing.Switch')).toBeChecked()
    const listed = await launcher(user)
    expect(listing(listed, 'Modules')).toHaveLength(1)
    administrator.unmount()

    serve({}, MEMBER_KEYS)
    open('/admin/modules')
    const offered = await entriesOf(user, 'Nav.Launcher', /^Org chart/)
    expect(listing(offered, 'Modules')).toEqual([])
    gone('Modules.Time.Switch')
  })

  it('AC3 TP-005 asks before switching a module off, saying nothing is deleted, and does not ask to switch one on', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    const { put } = serve()
    open('/admin/modules')

    const staffing = await find('Modules.Staffing.Switch')
    await waitFor(() => expect(staffing).toBeChecked())
    await user.click(staffing)

    const dialog = await find('Modules.Confirm.Dialog')
    expect(dialog).toHaveTextContent('Staffing')
    expect(dialog).toHaveTextContent(/nothing (is|will be) deleted/i)
    expect(dialog).toHaveTextContent(/back on/i)
    expect(dialog).not.toHaveTextContent('Billing')
    await user.click(within(dialog).getByRole('button', { name: /cancel/i }))
    await waitFor(() => gone('Modules.Confirm.Dialog'))
    expect(screen.getByTestId('Modules.Staffing.Switch')).toBeChecked()
    expect(put).not.toHaveBeenCalled()

    await user.click(screen.getByTestId('Modules.Staffing.Switch'))
    await user.click(await find('Modules.Confirm.Button'))
    await waitFor(() => expect(screen.getByTestId('Modules.Staffing.Switch')).not.toBeChecked())

    await waitFor(() => expect(screen.getByTestId('Modules.Staffing.Switch')).toBeEnabled())
    await user.click(screen.getByTestId('Modules.Staffing.Switch'))
    await waitFor(() => expect(screen.getByTestId('Modules.Staffing.Switch')).toBeChecked())
    gone('Modules.Confirm.Dialog')
    expect(put).toHaveBeenCalledTimes(2)
  })

  it('AC4 TP-006 keeps Billing off without Time and Clients, and takes it off with either', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()

    for (const missing of [{ time: false }, { clients: false }]) {
      serve({ ...missing, billing: false })
      const view = open('/admin/modules')
      const billing = await find('Modules.Billing.Switch')
      await waitFor(() => expect(billing).toBeDisabled())
      expect(screen.getByTestId('Modules.Page')).toHaveTextContent('Needs Time and Clients.')
      view.unmount()
    }

    for (const [module, stored] of [
      ['Time', { time: false, staffing: true, clients: true, billing: false }],
      ['Clients', { time: true, staffing: true, clients: false, billing: false }],
    ] as const) {
      const { put } = serve()
      put.mockClear()
      const view = open('/admin/modules')
      const toggle = await find(`Modules.${module}.Switch`)
      await waitFor(() => expect(toggle).toBeChecked())
      await user.click(toggle)

      expect(await find('Modules.Confirm.Dialog')).toHaveTextContent('Billing')
      expect(put).not.toHaveBeenCalled()
      await user.click(screen.getByTestId('Modules.Confirm.Button'))

      await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
      expect(put.mock.calls[0][1]).toEqual(stored)
      await waitFor(() => expect(screen.getByTestId('Modules.Billing.Switch')).not.toBeChecked())
      view.unmount()
    }
  })

  it('AC7 TP-007 shows no entry, panel or field of Time while it is off, and keeps estimates', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    serve({ time: false, billing: false })

    const myWork = open('/my-work')
    await find('MyWork.Issues.Row')
    await launcher(user)
    gone('MyWork.Period')
    expect(screen.queryByRole('link', { name: /Timesheet approvals/ })).toBeNull()

    expect(listing(await userMenu(user), 'Timesheet')).toEqual([])

    await user.click(screen.getByTestId('TopBar.Search'))
    const input = await find('Palette.Input')
    await user.type(input, 'Security')
    expect((await screen.findAllByTestId('Palette.Row')).length).toBeGreaterThan(0)
    await user.clear(input)
    await user.type(input, 'Timesheet')
    await waitFor(() =>
      expect(
        screen.queryAllByTestId('Palette.Row').filter((row) => row.textContent?.includes('Timesheet')),
      ).toEqual([]),
    )
    myWork.unmount()

    await switchedOffAt('/timesheets', 'Time')
    await switchedOffAt('/timesheets/approvals', 'Time')

    const story = open('/issues/ACME-118')
    expect(await find('Issue.Details')).toHaveTextContent('Estimate')
    await find('Issue.Moves')
    gone('Issue.Time')
    gone('Issue.Details.Logged')
    story.unmount()

    const epic = open('/issues/ACME-101')
    await find('Issue.Moves')
    gone('Issue.Time.Epic')
    epic.unmount()

    const table = open(`/projects/${PROJECT}/work`)
    await find('WorkTable.Table')
    await screen.findByText('Guest checkout')
    gone('WorkTable.Row.Logged')
    expect(screen.queryByRole('columnheader', { name: /Logged/ })).toBeNull()
    table.unmount()

    const analytics = open(`/projects/${PROJECT}/analytics`)
    await find('AnalyticsPage.Header')
    expect(screen.queryByText('Estimate accuracy')).toBeNull()
    analytics.unmount()

    open(`/projects/${PROJECT}/settings/general`)
    await find('GeneralSettings.Types.Panel')
    gone('GeneralSettings.Time.Panel')
    gone('GeneralSettings.trackTime')
  })

  it('AC8 TP-008 shows nothing of Staffing while it is off, its addresses and capacity figures included', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    serve({ staffing: false })

    const myWork = open('/my-work')
    await find('MyWork.Period.Logged')
    gone('MyWork.Period.Capacity')
    gone('MyWork.Period.Capacity.Region')
    gone('MyWork.Period.Meter')
    const listed = await launcher(user)
    expect(listing(listed, 'Capacity')).toEqual([])
    expect(listing(listed, 'Directory')).toEqual([])
    expect(listing(listed, 'Org chart')).toHaveLength(1)
    myWork.unmount()

    const general = open(`/projects/${PROJECT}/settings/general`)
    const more = await entriesOf(user, 'Nav.More', /^Settings/)
    expect(listing(more, 'Team')).toEqual([])
    general.unmount()

    for (const route of ['/staffing', '/directory', '/directory/u1', `/projects/${PROJECT}/staffing`]) {
      await switchedOffAt(route, 'Staffing')
    }

    open('/timesheets')
    await find('Timesheet.Kpi.Logged')
    gone('Timesheet.Kpi.Capacity')
    gone('Timesheet.Kpi.Capacity.Region')
  })

  it('AC9 TP-009 shows no client, client filter or client field on any screen while Clients is off', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    serve({ clients: false, billing: false })

    const projects = open('/projects')
    await find('Projects.Card')
    expect(listing(await launcher(user), 'Clients')).toEqual([])
    gone('Projects.ClientFilter')
    gone('Projects.Card.Client')
    await user.click(await find('Projects.New'))
    await find('Projects.Create.Name')
    gone('Projects.Create.Client')
    projects.unmount()

    await switchedOffAt('/clients', 'Clients')
    await switchedOffAt('/clients/cl1', 'Clients')

    const overview = open(`/projects/${PROJECT}`)
    await find('ProjectOverview.Header')
    await screen.findAllByText('Acme Storefront')
    gone('ProjectOverview.Client')
    overview.unmount()

    open(`/projects/${PROJECT}/settings/general`)
    await find('GeneralSettings.Types.Panel')
    gone('GeneralSettings.Client.Panel')
  })

  it('AC10 TP-010 shows no Billing page, client panel or budget while Billing is off', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    serve({ billing: false })

    const clientPage = open('/clients/cl1')
    await find('Client.Contacts')
    expect(listing(await launcher(user), 'Billing')).toEqual([])
    gone('Client.Billing')
    gone('Client.Billing.Tiles')
    gone('Client.RateCard')
    clientPage.unmount()

    await switchedOffAt('/billing', 'Billing')
    await switchedOffAt('/billing/invoices/inv1', 'Billing')

    const overview = open(`/projects/${PROJECT}`)
    await find('ProjectOverview.Client')
    gone('ProjectOverview.Budget')
    overview.unmount()

    open(`/projects/${PROJECT}/settings/general`)
    await find('GeneralSettings.trackTime')
    gone('GeneralSettings.Budget.Ceiling')
    gone('GeneralSettings.Budget.Edit')
  })

  it('AC11 TP-011 shows allocation but no approved hours and no utilisation while Time is off', { timeout: JOURNEY_TIMEOUT }, async () => {
    serve({ time: false, billing: false })
    open('/staffing')

    await find('Staffing.Timeline')
    gone('Staffing.Utilisation')
    expect(screen.queryByText('75%')).toBeNull()
  })

  it('AC12 TP-012 lists no entry of an off module on Your access', { timeout: JOURNEY_TIMEOUT }, async () => {
    const hidden = async () => {
      // API tokens is hidden from a member by permission, so its line says the list has arrived.
      await screen.findByText('API tokens', { selector: 'strong' })
      return screen
        .getAllByTestId('Access.HiddenEntry')
        .map((entry) => entry.querySelector('strong')?.textContent)
    }

    serve({}, MEMBER_KEYS)
    const allOn = open('/account/access')
    await waitFor(async () => expect(await hidden()).toEqual(expect.arrayContaining(['Clients', 'Billing'])))
    allOn.unmount()

    serve({ time: false, staffing: false, clients: false, billing: false }, MEMBER_KEYS)
    open('/account/access')
    await waitFor(async () => {
      const labels = await hidden()
      for (const label of ['Capacity', 'Directory', 'Team', 'Clients', 'Billing', 'Timesheets']) {
        expect(labels).not.toContain(label)
      }
    })
  })

  it('AC13 TP-013 shows entries, panels, Track time and the client again once the modules are back on', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()
    const { world, put } = serve({ time: false, staffing: false, clients: false, billing: false })

    const modules = open('/admin/modules')
    for (const module of ['Time', 'Staffing', 'Clients', 'Billing'] as const) {
      const toggle = await find(`Modules.${module}.Switch`)
      await waitFor(() => expect(toggle).toBeEnabled())
      await user.click(toggle)
      await waitFor(() => expect(screen.getByTestId(`Modules.${module}.Switch`)).toBeChecked())
    }
    expect(world.modules).toEqual(allModules())
    expect(put).toHaveBeenCalledTimes(4)
    modules.unmount()

    const general = open(`/projects/${PROJECT}/settings/general`)
    expect(await find('GeneralSettings.trackTime')).toBeChecked()
    await waitFor(() => expect(screen.getByTestId('GeneralSettings.Client.Select')).toHaveValue('cl1'))
    expect(await find('GeneralSettings.Budget.Ceiling')).toBeInTheDocument()
    const more = await entriesOf(user, 'Nav.More', /^Settings/)
    expect(listing(more, 'Team')).toHaveLength(1)
    general.unmount()

    const myWork = open('/my-work')
    await find('MyWork.Period.Logged')
    await find('MyWork.Period.Capacity')
    expect(screen.getByRole('link', { name: /Timesheet approvals/ })).toBeInTheDocument()
    const listed = await launcher(user)
    for (const label of ['Capacity', 'Directory', 'Clients', 'Billing']) {
      expect(listing(listed, label)).toHaveLength(1)
    }
    myWork.unmount()

    const story = open('/issues/ACME-118')
    await find('Issue.Time')
    story.unmount()

    const table = open(`/projects/${PROJECT}/work`)
    await find('WorkTable.Row.Logged')
    table.unmount()

    const analytics = open(`/projects/${PROJECT}/analytics`)
    await screen.findByText('Estimate accuracy')
    analytics.unmount()

    const overview = open(`/projects/${PROJECT}`)
    expect(await find('ProjectOverview.Client')).toHaveTextContent('Acme Retail')
    await find('ProjectOverview.Budget')
    overview.unmount()

    const clientPage = open('/clients/cl1')
    await find('Client.Billing')
    await find('Client.RateCard')
    clientPage.unmount()

    const staffing = open('/staffing')
    await find('Staffing.Utilisation')
    staffing.unmount()
  })

  it('AC17 TP-014 applies a change to its author at once, and updates an open screen that calls a module now off', { timeout: JOURNEY_TIMEOUT }, async () => {
    const user = userEvent.setup()

    serve()
    const administrator = open('/admin/modules')
    const staffing = await find('Modules.Staffing.Switch')
    await waitFor(() => expect(staffing).toBeChecked())
    const before = await launcher(user)
    expect(listing(before, 'Capacity')).toHaveLength(1)
    await user.click(screen.getByTestId('Modules.Staffing.Switch'))
    await user.click(await find('Modules.Confirm.Button'))
    await waitFor(() => expect(screen.getByTestId('Modules.Staffing.Switch')).not.toBeChecked())
    const after = await launcher(user)
    expect(listing(after, 'Capacity')).toEqual([])
    expect(listing(after, 'Directory')).toEqual([])
    administrator.unmount()

    const { world, get } = serve({}, MEMBER_KEYS)
    get.mockClear()
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      throw refusal('Time')
    }) as typeof api.post)
    render(
      <NotificationsProvider>
        <AppClientTree route="/timesheets" />
      </NotificationsProvider>,
    )
    const submit = await find('Timesheet.Submit')
    const permissionReads = () =>
      get.mock.calls.filter(([path]) => path.startsWith('/me/permissions')).length
    const readsBefore = permissionReads()

    // Another administrator switches Time off while this timesheet is open.
    world.modules = allModules({ time: false, billing: false })
    drivingAFailedWrite()
    drivingAFailedRead()
    await user.click(submit)

    expect(post).toHaveBeenCalled()
    expect((await screen.findAllByText(switchedOff('Time'), { exact: false })).length).toBeGreaterThan(0)
    await waitFor(() => expect(permissionReads()).toBeGreaterThan(readsBefore))
    expect(await find('ModuleOff.Page')).toHaveTextContent('Time is switched off')
    expect(listing(await userMenu(user), 'Timesheet')).toEqual([])
  })
})
