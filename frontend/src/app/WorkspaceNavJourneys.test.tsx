/**
 * Plan 051, task FE4: the navigation of the sprint and testing workspace, AC23, AC24 and journey J5 of
 * `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`, through the app's own router with the
 * API played by `api` doubles that `contractDoubles` checks against the contract.
 *
 * The screens behind the tabs are built by other tasks, so navigation is bound to the address and each
 * screen's `<h1>` only. The redirects AC24 names (a project's own address, the Work board view) belong to
 * those tasks and are not asserted here.
 *
 * jsdom applies no stylesheet, so the switch between the top tabs and the bottom bar at 600 px is asserted
 * as the utilities that carry it; both are in the document at once.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../a11y/AnnouncerProvider'
import { ApiError, api } from '../api/client'
import type { Today } from '../api/types'
import { SessionRecoveryContext } from '../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../components/ui'
import { NotificationsProvider } from '../notifications/NotificationsProvider'
import {
  aHomeActivity,
  aProject,
  aProjectWorkflow,
  aStatusRef,
  aToday,
  aTodayItem,
  anAiShare,
  anAssistStatus,
  anIssueType,
  projectSettings,
} from '../test/fixtures'
import { MANAGER_KEYS, heldPermissions } from '../test/permissions'
import { createTestQueryClient } from '../test/queryClient'
import { drivingAFailedRead } from '../test/renderFailures'
import { TestProviders } from '../test/TestProviders'
import { ColorSchemeProvider } from './colorScheme'
import { AppRouter } from './router'

vi.setConfig({ testTimeout: 30_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 10_000 }

const PROJECT = aProject({ id: 'p1', key: 'ACME', name: 'Acme Payments' })

const WAITING = aToday({
  yours: [aTodayItem({ issueKey: 'ACME-1' }), aTodayItem({ issueKey: 'ACME-2' })],
  yoursTotal: 2,
})

interface World {
  today: () => Promise<Today>
  ai: boolean
}

function read(world: World, path: string): unknown {
  const bare = path.split('?')[0]
  if (bare === '/home/today') return world.today()
  if (bare === '/home/activity') return aHomeActivity()
  if (bare === '/home/ai-share') return anAiShare()
  if (bare === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(MANAGER_KEYS)
  if (bare === '/projects') return [PROJECT]
  if (bare === '/projects/p1') return PROJECT
  if (bare === '/projects/p1/workflow') {
    return aProjectWorkflow({ statuses: [aStatusRef()], types: [anIssueType()] })
  }
  if (bare === '/projects/p1/settings') return projectSettings({ projectId: 'p1', trackTime: false })
  if (/^\/projects\/p1\/(boards|members|releases|stacks|labels)$/.test(bare)) return []
  if (bare === '/issues') return []
  if (bare === '/cases/search') return { items: [], page: 0, size: 6, total: 0 }
  if (bare === '/issues/search' || bare === '/projects/p1/doc-pages/search') return []
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  const world: World = { today: async () => WAITING, ai: false, ...overrides }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(world, path)) as never)
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function Address() {
  const location = useLocation()
  return <output data-testid="Address">{`${location.pathname}${location.search}`}</output>
}

function open(route: string) {
  const user = userEvent.setup()
  render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId="u1">
                <AppRouter />
                <Address />
              </TestProviders>
            </TooltipProvider>
          </SessionRecoveryContext.Provider>
        </NotificationsProvider>
      </AnnouncerProvider>
    </ColorSchemeProvider>,
  )
  return user
}

type User = ReturnType<typeof userEvent.setup>

const address = () => screen.getByTestId('Address').textContent

const topTabs = () => within(screen.getByTestId('Nav.ProjectTabs'))
const bottomBar = () => within(screen.getByTestId('Nav.BottomTabs'))

const barReady = () => screen.findByTestId('Nav.ProjectTabs', {}, ARRIVES)

const heading = (name: string) => screen.findByRole('heading', { level: 1, name }, ARRIVES)

const hrefsOf = (links: HTMLElement[]) => links.map((link) => link.getAttribute('href'))

async function openMenu(user: User, trigger: string) {
  await user.click(screen.getByTestId(trigger))
  return within(await screen.findByRole('menu'))
}

const MORE = [
  'Plan',
  'Test plans',
  'Test runs',
  'Documents',
  'AI work',
  'Analytics',
  'Test reports',
  'Team',
  'Settings',
]

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('the project tab bar', () => {
  it('AC23: reads Today, Board, Ship room, a divider, then Test cases and Releases', async () => {
    serve()
    open('/projects/p1/today')
    await barReady()

    const links = topTabs().getAllByRole('link')
    expect(hrefsOf(links)).toEqual([
      '/projects/p1/today',
      '/projects/p1/board',
      '/projects/p1/ship-room',
      '/projects/p1/cases',
      '/projects/p1/releases',
    ])
    expect(links[1]).toHaveTextContent('Board')
    expect(links[2]).toHaveTextContent('Ship room')
    expect(links[3]).toHaveTextContent('Test cases')
    expect(links[4]).toHaveTextContent('Releases')
    const divider = links[2].nextElementSibling
    expect(divider).toHaveAttribute('aria-hidden', 'true')
    expect(divider?.nextElementSibling).toBe(links[3])
  })

  it('AC23: keeps the three first tabs on a narrow bar, and folds Test cases and Releases into More', async () => {
    serve()
    open('/projects/p1/today')
    await barReady()

    for (const id of ['Nav.Link.Today', 'Nav.Link.Board', 'Nav.Link.Shiproom']) {
      expect(topTabs().getByTestId(id)).not.toHaveClass('max-lg:hidden')
    }
    for (const id of ['Nav.Link.Testcases', 'Nav.Link.Releases']) {
      expect(topTabs().getByTestId(id)).toHaveClass('max-lg:hidden')
    }
  })

  it('AC23: More holds Plan, Test plans, Test runs, Documents, AI work, Analytics, Test reports, Team and Settings', async () => {
    serve({ ai: true })
    const user = open('/projects/p1/today')
    await barReady()

    const menu = await openMenu(user, 'Nav.More')
    await menu.findByTestId('Nav.Link.AIwork', {}, ARRIVES)

    const items = menu.getAllByRole('menuitem')
    expect(items.map((item) => item.textContent)).toEqual(['Test cases', 'Releases', ...MORE])
    for (const folded of items.slice(0, 2)) expect(folded).toHaveClass('lg:hidden')
    expect(menu.queryByRole('menuitem', { name: /Overview|^Work$/ })).not.toBeInTheDocument()
  })

  it('AC23: the Today tab carries the count of what waits on the reader in the project', async () => {
    serve()
    open('/projects/p1/board')

    expect(await screen.findByTestId('Nav.TodayCount', {}, ARRIVES)).toHaveTextContent('2')
    expect(topTabs().getByTestId('Nav.Link.Today')).toHaveAccessibleName(/^Today\s*2\s*waiting on you$/)
    expect(screen.getByTestId('Nav.BottomTabs.TodayCount')).toHaveTextContent('2')
    expect(api.get).toHaveBeenCalledWith('/home/today?projectId=p1', expect.anything())
  })

  it.each([
    ['nothing waits', async () => aToday()],
    ['the read is still loading', () => new Promise<Today>(() => {})],
  ])('AC23: the tabs carry no number when %s', async (_when, today) => {
    serve({ today })
    open('/projects/p1/board')
    await barReady()
    await waitFor(() => expect(api.get).toHaveBeenCalledWith('/home/today?projectId=p1', expect.anything()))

    expect(topTabs().getByRole('link', { name: 'Today' })).toBeInTheDocument()
    expect(screen.queryByTestId('Nav.TodayCount')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Nav.BottomTabs.TodayCount')).not.toBeInTheDocument()
  })

  it('AC23: a failed count leaves the tabs working, with no number', async () => {
    drivingAFailedRead()
    serve({
      today: async () => {
        throw new ApiError(500, 'Internal Server Error')
      },
    })
    const user = open('/projects/p1/board')
    await barReady()
    await waitFor(() => expect(api.get).toHaveBeenCalledWith('/home/today?projectId=p1', expect.anything()))

    expect(screen.queryByTestId('Nav.TodayCount')).not.toBeInTheDocument()
    await user.click(topTabs().getByRole('link', { name: 'Today' }))
    expect(await heading('Today')).toBeInTheDocument()
  })

  it.each([
    ['Nav.Link.Board', '/projects/p1/board', 'Board'],
    ['Nav.Link.Shiproom', '/projects/p1/ship-room', 'Ship room'],
    ['Nav.Link.Today', '/projects/p1/today', 'Today'],
  ])('AC23: %s opens its screen and is marked as the current place', async (id, path, title) => {
    serve()
    const user = open('/projects/p1/ship-room/proof')
    await barReady()

    await user.click(topTabs().getByTestId(id))

    expect(await heading(title)).toBeInTheDocument()
    expect(address()).toBe(path)
    expect(topTabs().getByTestId(id)).toHaveAttribute('aria-current', 'page')
  })

  it('AC23: the proof map belongs to the Ship room tab', async () => {
    serve()
    open('/projects/p1/ship-room/proof')
    await barReady()

    expect(topTabs().getByTestId('Nav.Link.Shiproom')).toHaveAttribute('aria-current', 'page')
    expect(bottomBar().getByTestId('Nav.BottomTabs.Shiproom')).toHaveAttribute('aria-current', 'page')
  })
})

describe('the bottom bar on a phone', () => {
  it('AC23: the bar is drawn below 600 px only, where the top tabs and More are not', async () => {
    serve()
    open('/projects/p1/today')
    await barReady()

    expect(screen.getByTestId('Nav.BottomTabs')).toHaveClass('fixed', 'bottom-0', 'sm:hidden')
    expect(screen.getByTestId('Nav.ProjectTabs')).toHaveClass('max-sm:hidden')
    expect(screen.getByTestId('Nav.More')).toHaveClass('max-sm:hidden')
  })

  it('AC23: holds Today, Board, Ship room and More', async () => {
    serve()
    open('/projects/p1/today')
    await barReady()

    expect(hrefsOf(bottomBar().getAllByRole('link'))).toEqual([
      '/projects/p1/today',
      '/projects/p1/board',
      '/projects/p1/ship-room',
    ])
    expect(bottomBar().getByRole('button', { name: 'More' })).toBeInTheDocument()
    expect(bottomBar().getByTestId('Nav.BottomTabs.Today')).toHaveAttribute('aria-current', 'page')
  })

  it('AC23: its More opens the same entries, and names the one the reader is on', async () => {
    serve()
    const user = open('/projects/p1/today')
    await barReady()

    const menu = await openMenu(user, 'Nav.BottomTabs.More')
    expect(menu.getAllByRole('menuitem').map((item) => item.textContent)).toEqual([
      'Test cases',
      'Releases',
      ...MORE.filter((label) => label !== 'AI work'),
    ])

    await user.click(menu.getByTestId('Nav.Link.Plan'))

    expect(await heading('Plan')).toBeInTheDocument()
    expect(address()).toBe('/projects/p1/work')
    expect(bottomBar().getByRole('button', { name: 'More: Plan' })).toBeInTheDocument()
  })

  it('AC23: is not drawn when the reader has no project', async () => {
    serve()
    vi.mocked(api.get).mockImplementation((async (path: string) =>
      path === '/projects' ? [] : read({ today: async () => aToday(), ai: false }, path)) as never)
    open('/activity')
    await heading('Activity')

    expect(screen.queryByTestId('Nav.BottomTabs')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Nav.ProjectTabs')).not.toBeInTheDocument()
  })
})

describe('J5 find what moved', () => {
  it('J5 AC23: More, then Plan, reaches the Backlog, Table, Timeline and Calendar views in one step each', async () => {
    serve()
    const user = open('/projects/p1/today')
    await barReady()

    const menu = await openMenu(user, 'Nav.More')
    await user.click(menu.getByTestId('Nav.Link.Plan'))

    expect(await heading('Plan')).toBeInTheDocument()
    expect(address()).toBe('/projects/p1/work')
    const views = within(screen.getByRole('navigation', { name: 'Work views' }))
    for (const name of ['Backlog', 'Table', 'Timeline', 'Calendar']) {
      expect(views.getByRole('link', { name })).toBeInTheDocument()
    }
    expect(screen.getByTestId('Nav.More')).toHaveTextContent('Plan')
  })

  it('J5 AC24: an old Work address still lands, titled Plan', async () => {
    serve()
    open('/projects/p1/work')

    expect(await heading('Plan')).toBeInTheDocument()
    expect(address()).toBe('/projects/p1/work')
  })

  it('J5 AC24: the launcher reads Today at Home’s address, Activity, My work, Projects', async () => {
    serve()
    const user = open('/projects/p1/board')
    await barReady()

    const menu = await openMenu(user, 'Nav.Launcher')
    const you = within(menu.getByTestId('Nav.Launcher.You'))
    const items = you.getAllByRole('menuitem')
    expect(items.map((item) => item.querySelector('span > span')?.textContent)).toEqual([
      'Today',
      'Activity',
      'My work',
      'Projects',
    ])
    expect(hrefsOf(items)).toEqual(['/', '/activity', '/my-work', '/projects'])

    await user.click(you.getByTestId('Nav.Link.Activity'))

    expect(await heading('Activity')).toBeInTheDocument()
    expect(address()).toBe('/activity')
  })

  it.each(['Test plans', 'Test runs', 'Documents', 'Ship room', 'Activity'])(
    'J5 AC23: the palette finds %s by name',
    async (name) => {
      serve()
      const user = open('/projects/p1/today')
      await barReady()

      await user.click(screen.getByTestId('TopBar.Search'))
      await user.type(await screen.findByTestId('Palette.Input'), name)

      const palette = within(screen.getByTestId('Palette'))
      expect(await palette.findByRole('option', { name: new RegExp(`^${name}`) })).toBeInTheDocument()
    },
  )
})
