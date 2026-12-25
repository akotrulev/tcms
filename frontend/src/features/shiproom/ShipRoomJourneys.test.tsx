/**
 * Plan 051, task FE3: the Ship room and its proof map against
 * `docs/specs/2026-12-25-sprint-and-testing-workspace-design.md` — AC17–AC22, AC26 and journey J3 —
 * through the app's own router, with the API played by contract-checked doubles.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  PermissionKey,
  ReleaseProof,
  Stack,
  TestExecutionSummary,
  TestRunDetail,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aHomeActivity,
  aProject,
  aReleaseChanges,
  aReleaseProof,
  aRun,
  aToday,
  anAssistStatus,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { API, CHANGES, CUT_RELEASES, NORA, PROOF, READY_PROOF, WEB } from './testSupport'

vi.setConfig({ testTimeout: 60_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

interface World {
  keys: PermissionKey[]
  stacks: Stack[]
  proof: ReleaseProof | 'failing' | 'never'
  changes: typeof CHANGES
  releases: typeof CUT_RELEASES
}

let world: World

const PROJECT = aProject({ id: 'p1', key: 'WEB', name: 'Web shop' })

/** A run made by "Run again", holding the case it was made for, not yet run. */
const MADE: TestRunDetail = {
  ...aRun({ id: 'r9' }),
  executions: [
    {
      id: 'ex9',
      caseId: 'c2',
      caseKey: 'TC-2',
      caseTitle: 'A declined card',
      caseVersionNo: 1,
      status: null,
      assignee: null,
      executedBy: null,
      executedAt: null,
      durationMs: null,
      defects: [],
      quarantined: false,
    } satisfies TestExecutionSummary,
  ],
}

function read(path: string): unknown {
  const [bare] = path.split('?')
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/home/today') return aToday()
  if (bare === '/me/permissions') return heldPermissions(world.keys, {}, 'p1')
  if (bare === '/projects') return [PROJECT]
  if (bare === '/projects/p1') return PROJECT
  if (bare === '/projects/p1/stacks') return world.stacks
  if (bare === '/projects/p1/boards' || bare === '/projects/p1/members' || bare === '/projects/p1/labels') return []
  if (bare === '/projects/p1/runs/r9') return MADE
  if (bare === '/releases/rel1/proof') {
    if (world.proof === 'failing') throw new ApiError(500, 'Server Error')
    if (world.proof === 'never') return new Promise(() => {})
    return world.proof
  }
  if (bare === '/releases/rel9/proof') {
    return aReleaseProof({ releaseId: 'rel9', stackId: 'st2', stackName: 'API', version: '1.0' })
  }
  if (bare === '/releases/rel1/changes') {
    return aReleaseChanges({ items: world.changes, total: world.changes.length })
  }
  if (bare === '/releases/rel9/changes') return aReleaseChanges()
  if (bare === '/home/activity') return aHomeActivity({ releases: world.releases })
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    keys: MEMBER_KEYS,
    stacks: [WEB],
    proof: PROOF,
    changes: CHANGES,
    releases: CUT_RELEASES,
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/runs') return aRun({ id: 'r9' })
    throw new Error(`unmocked write: ${path}`)
  }) as never)
  post.mockClear()
  return { post }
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
              <TestProviders client={createTestQueryClient()} route={route} userId={NORA.id}>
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

const SHIP = '/projects/p1/ship-room'
const MAP = '/projects/p1/ship-room/proof'

const find = (testId: string) => screen.findByTestId(testId, {}, ARRIVES)
const address = () => screen.getByTestId('Address').textContent
const arrivesAt = (to: string) => waitFor(() => expect(address()).toBe(to), ARRIVES)
const obstacles = async () => {
  await find('ShipRoom.Obstacles')
  return screen.getAllByTestId('ShipRoom.Obstacle')
}

beforeEach(() => {
  vi.restoreAllMocks()
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-25T09:00:00Z'))
})

afterEach(() => {
  vi.useRealTimers()
})

describe('the Ship room', () => {
  it('AC17: says the release is not ready to cut and counts what stands in the way', async () => {
    serve()

    open(SHIP)

    const verdict = await find('ShipRoom.Verdict')
    expect(verdict).toHaveTextContent('Not ready to cut')
    expect(within(verdict).getByRole('heading', { name: '5 things stand in the way.' })).toBeInTheDocument()
    expect(verdict).toHaveTextContent('Web 2.4.0')
    expect(verdict).toHaveTextContent('Cut planned 2026-12-30 · 3 working days left')
  })

  it('AC17: says nothing is tested yet, with no target date invented', async () => {
    serve({ proof: aReleaseProof({ version: '2.4.0', stackName: 'Web' }) })

    open(SHIP)

    const verdict = await find('ShipRoom.Verdict')
    expect(verdict).toHaveTextContent('Nothing tested yet')
    expect(verdict).toHaveTextContent('No target date')
    expect(verdict).toHaveTextContent('No story is in this release yet.')
  })

  it('AC17: offers the cut on a ready release to who may cut', async () => {
    serve({ proof: READY_PROOF, keys: MANAGER_KEYS })

    open(SHIP)

    expect(await find('ShipRoom.Verdict')).toHaveTextContent('Ready to cut')
    expect(await screen.findByRole('link', { name: 'Cut release' }, ARRIVES)).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/cut',
    )
  })

  it('AC17: offers no cut while something stands in the way, whoever reads', async () => {
    serve({ keys: MANAGER_KEYS })

    open(SHIP)

    await find('ShipRoom.Verdict')
    expect(screen.queryByTestId('ShipRoom.CutLink')).not.toBeInTheDocument()
  })

  it('AC18: shows Built, Proven and Unblocked of the same total', async () => {
    serve()

    open(SHIP)

    expect(await find('ShipRoom.Gauge.Built')).toHaveTextContent('2 of 5')
    expect(screen.getByTestId('ShipRoom.Gauge.Proven')).toHaveTextContent('1 of 5')
    expect(screen.getByTestId('ShipRoom.Gauge.Unblocked')).toHaveTextContent('4 of 5')
  })

  it('AC19: lists what stands in the way, biggest first, each with its count', async () => {
    serve()

    open(SHIP)

    const rows = await obstacles()
    expect(rows.map((row) => within(row).getByRole('link').textContent)).toEqual([
      'See the blocked stories',
      'See the failures',
      'See what is to test',
      'See stories with no case',
      'See what is not built',
    ])
    expect(rows[0]).toHaveTextContent('1 story is blocked')
    expect(rows[1]).toHaveTextContent('1 story is failing')
    expect(rows[2]).toHaveTextContent('2 stories are still to test')
    expect(rows[3]).toHaveTextContent('1 story has no test case')
    expect(rows[4]).toHaveTextContent('3 stories are not built')
  })

  it.each([
    ['See the blocked stories', '/projects/p1/board?stack=st1&show=blocked'],
    ['See what is to test', '/projects/p1/board?stack=st1&show=to-test'],
    ['See stories with no case', '/projects/p1/board?stack=st1&show=no-case'],
  ])('J3: "%s" opens the Board with that filter on', async (name, to) => {
    serve()
    const user = open(SHIP)

    await user.click(await screen.findByRole('link', { name }, ARRIVES))

    await arrivesAt(to)
  })

  it('J3: the failures open the proof map with the failing story first', async () => {
    serve()
    const user = open(SHIP)

    await user.click(await screen.findByRole('link', { name: 'See the failures' }, ARRIVES))

    await arrivesAt(`${MAP}?stack=st1`)
    const rows = await screen.findAllByTestId('ProofMap.Row', {}, ARRIVES)
    expect(rows[0]).toHaveTextContent('WEB-1')
  })

  it('AC19: an obstacle is opened by keyboard', async () => {
    serve()
    const user = open(SHIP)
    const link = await screen.findByRole('link', { name: 'See the blocked stories' }, ARRIVES)

    link.focus()
    await user.keyboard('{Enter}')

    await arrivesAt('/projects/p1/board?stack=st1&show=blocked')
  })

  it('AC20: shows what changed since the previous working day, with who and when', async () => {
    serve()

    open(SHIP)

    const changes = await find('ShipRoom.Changes')
    const [failed, built] = within(changes).getAllByRole('listitem')
    expect(failed).toHaveTextContent('Case failed WEB-1 TC-2 A declined card')
    expect(failed).toHaveTextContent('Nora · 2026-12-24 16:02 UTC')
    expect(built).toHaveTextContent('Story built')
    expect(built).toHaveTextContent('a pull request')
  })

  it("AC21: lists the stack's cut releases being tested, each opening its release page", async () => {
    serve()

    open(SHIP)

    const testing = await find('ShipRoom.InTesting')
    const link = within(testing).getByRole('link', { name: 'Web 2.3.1' })
    expect(link).toHaveAttribute('href', '/projects/p1/releases/rel0')
    expect(testing).toHaveTextContent('14 passed · 3 failed · 2 to test')
    expect(within(testing).getAllByRole('listitem')).toHaveLength(1)
  })

  it('S6: picking another stack reads that stack’s release', async () => {
    serve({ stacks: [WEB, API] })
    const user = open(SHIP)
    await find('ShipRoom.Verdict')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Stack' }), 'st2')

    await waitFor(() => expect(screen.getByTestId('ShipRoom.Verdict')).toHaveTextContent('API 1.0'), ARRIVES)
    expect(address()).toBe(`${SHIP}?stack=st2`)
  })

  it('AC26: shows each region loading while its read is out, and reads the others', async () => {
    serve({ proof: 'never' })

    open(SHIP)

    expect(await find('ShipRoom.Verdict.Region.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('ShipRoom.Obstacles.Region.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('ShipRoom.Stages.Region.Loading')).toBeInTheDocument()
    expect(await find('ShipRoom.Changes')).toBeInTheDocument()
  })

  it('AC26, J3: a failed proof read says so with a retry while the other regions still read', async () => {
    drivingAFailedRead()
    serve({ proof: 'failing' })
    const user = open(SHIP)

    expect(await find('ShipRoom.Verdict.Region.Error')).toBeInTheDocument()
    expect(await find('ShipRoom.Changes')).toBeInTheDocument()
    expect(await find('ShipRoom.InTesting')).toBeInTheDocument()

    world.proof = PROOF
    await user.click(screen.getByTestId('ShipRoom.Verdict.Region.Retry'))

    expect(await find('ShipRoom.Verdict')).toHaveTextContent('Not ready to cut')
  })

  it('AC26: an empty region says what would fill it', async () => {
    serve({ proof: aReleaseProof(), changes: [], releases: [] })

    open(SHIP)

    expect(await find('ShipRoom.Changes.Region.Empty')).toHaveTextContent('Nothing changed')
    expect(await find('ShipRoom.InTesting.Region.Empty')).toHaveTextContent('Nothing being tested')
    expect(await find('ShipRoom.Stages.Region.Empty')).toHaveTextContent('No story in this release yet')
    expect(await find('ShipRoom.Obstacles.Region.Empty')).toHaveTextContent('Nothing stands in the way')
  })

  it('AC26: a project with no stack is shown how to add one', async () => {
    serve({ stacks: [], keys: MANAGER_KEYS })

    open(SHIP)

    const empty = await find('ShipRoom.Sprint.Empty')
    expect(empty).toHaveTextContent('No stack, so no release')
    expect(await find('ShipRoom.Sprint.AddStack')).toBeInTheDocument()
  })
})

describe('the proof map', () => {
  it('AC22: shows one row per story, failing first, with a mark per case', async () => {
    serve()

    open(MAP)

    const rows = await screen.findAllByTestId('ProofMap.Row', {}, ARRIVES)
    expect(rows).toHaveLength(5)
    expect(rows[0]).toHaveTextContent('WEB-1')
    expect(within(rows[0]).getByRole('button', { name: 'TC-1, Passed' })).toBeInTheDocument()
    expect(within(rows[0]).getByRole('button', { name: 'TC-2, Failed' })).toBeInTheDocument()
    expect(rows[3]).toHaveTextContent('No test case yet')
  })

  it('AC22: picking a case shows its result, who ran it and when', async () => {
    serve()
    const user = open(MAP)

    await user.click(await screen.findByRole('button', { name: 'TC-2, Failed' }, ARRIVES))

    const selected = screen.getByTestId('ProofMap.Selected')
    expect(selected).toHaveTextContent('A declined card')
    expect(selected).toHaveTextContent('Failed')
    expect(selected).toHaveTextContent('2026-12-24 16:02 UTC, Nora')
    expect(selected).toHaveTextContent('2.4.0-118')
    expect(address()).toBe(`${MAP}?case=c2`)
  })

  it('AC22: "Run again" makes a run of that one case and opens the runner', async () => {
    drivingAFailedRead() // the runner behind the address reads what this test does not stage
    const { post } = serve()
    const user = open(`${MAP}?case=c2`)
    const again = () => screen.getByTestId('ProofMap.RerunButton')
    await waitFor(() => expect(again()).toBeEnabled(), ARRIVES)

    await user.click(again())

    await waitFor(() => expect(address()).toContain('/projects/p1/runs/r9/executions/ex9?mode=focus'), ARRIVES)
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      expect.objectContaining({ caseIds: ['c2'], releaseVersion: '2.4.0', releaseStack: 'Web' }),
      expect.anything(),
    )
  })

  it('AC22: "Open the story" opens it on the Board', async () => {
    serve()
    const user = open(`${MAP}?case=c2`)

    await user.click(await screen.findByRole('link', { name: 'Open the story' }, ARRIVES))

    await arrivesAt('/projects/p1/board?stack=st1&issue=WEB-1')
  })

  it('AC22: the list gives the same facts as text', async () => {
    serve()
    const user = open(MAP)
    await screen.findAllByTestId('ProofMap.Row', {}, ARRIVES)

    await user.click(screen.getByRole('button', { name: 'List' }))

    const table = screen.getByRole('table')
    expect(within(table).getAllByRole('row')).toHaveLength(6)
    expect(table).toHaveTextContent('TC-2 A declined card — Failed · Nora · 2026-12-24 16:02 UTC · build 2.4.0-118')
    expect(table).toHaveTextContent('TC-4 The basket is emptied — Before the last change')
    expect(table).toHaveTextContent('No test case yet')
    expect(address()).toBe(`${MAP}?as=list`)
  })

  it('AC26: a case is picked by keyboard', async () => {
    serve()
    const user = open(MAP)
    const mark = await screen.findByRole('button', { name: 'TC-6, Blocked or skipped' }, ARRIVES)

    mark.focus()
    await user.keyboard('{Enter}')

    expect(screen.getByTestId('ProofMap.Selected')).toHaveTextContent('A gift card pays')
  })

  it('S7: goes back to the Ship room of the same stack', async () => {
    serve()
    const user = open(`${MAP}?stack=st1`)
    await screen.findAllByTestId('ProofMap.Row', {}, ARRIVES)

    const back = screen.getByTestId('ProofMap.Back')
    expect(back).toHaveAccessibleName('Ship room')
    await user.click(back)

    await arrivesAt(`${SHIP}?stack=st1`)
  })

  it('AC26: shows loading while the proof is read', async () => {
    serve({ proof: 'never' })

    open(MAP)

    expect(await find('ProofMap.Region.Loading')).toBeInTheDocument()
  })

  it('AC26: a failed proof read says so and reads again on retry', async () => {
    drivingAFailedRead()
    serve({ proof: 'failing' })
    const user = open(MAP)
    await find('ProofMap.Region.Error')

    world.proof = PROOF
    await user.click(screen.getByTestId('ProofMap.Region.Retry'))

    expect(await screen.findAllByTestId('ProofMap.Row', {}, ARRIVES)).toHaveLength(5)
  })

  it('AC26: a release with no story says what would fill the map', async () => {
    serve({ proof: aReleaseProof() })

    open(MAP)

    expect(await find('ProofMap.Region.Empty')).toHaveTextContent('No story in this release yet')
  })
})
