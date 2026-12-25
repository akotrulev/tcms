/**
 * Plan 051, task FE1: Today's web journeys (`docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`,
 * AC1–AC7, J4, and AC26's states and keyboard reach for Today and Activity). The app's own router, the
 * spec's test ids and wording, the API played by `api` doubles that `contractDoubles` checks against the
 * contract. Ranking and membership are the server's (AC3–AC6): these state what the screen does with the
 * list it is served.
 *
 * The runner and the Board are other tasks' screens, so both are stood in for: a journey here ends at
 * the address it lands on.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  PermissionKey,
  Project,
  ReleaseProof,
  Stack,
  TestExecutionSummary,
  Today,
  TodayItem,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import { servingADriftedBody } from '../../test/contractDoubles'
import {
  aHomeActivity,
  aProject,
  aProofCase,
  aProofIssue,
  aProofTotals,
  aReleaseProof,
  aRun,
  aStack,
  aToday,
  aTodayItem,
  aUserRef,
  anAiShare,
  anAssistStatus,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.mock('../runs/ExecutionPage', () => ({
  ExecutionPage: () => <div data-testid="Runner.StandIn" />,
}))
vi.mock('../board/SprintBoardPage', () => ({
  SprintBoardPage: () => <div data-testid="Board.StandIn" />,
}))

vi.setConfig({ testTimeout: 60_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const HM = aProject({ id: 'p1', key: 'HM', name: 'Home market' })
const QT = aProject({ id: 'p2', key: 'QT', name: 'Quote tool' })
const OLD = aProject({ id: 'p3', key: 'OLD', name: 'Old shop', archived: true })

// ── staged records ──────────────────────────────────────────────────────────

const item = (overrides: Partial<TodayItem>) =>
  aTodayItem({
    projectKey: 'HM',
    releaseId: 'rel1',
    releaseVersion: '2.4',
    stackName: 'Web',
    targetDate: '2027-01-29',
    ...overrides,
  })

const TO_RUN = item({
  kind: 'CASES_TO_RUN',
  tier: 1,
  issueKey: 'HM-1',
  title: 'Declined card keeps the basket',
  count: 3,
  casesToRun: 3,
  estimatedSec: 1500,
})

const RETEST = item({ kind: 'RETEST', tier: 1, issueKey: 'HM-2', title: 'Pay with a saved card' })

const FAILED = item({
  kind: 'CASES_FAILED',
  tier: 2,
  issueKey: 'HM-3',
  title: 'Wallet payment returns to the payment step',
  count: 1,
})

const PROPOSAL = item({
  kind: 'CASE_PROPOSAL',
  tier: 3,
  issueKey: null,
  releaseId: null,
  releaseVersion: null,
  stackName: null,
  targetDate: null,
  title: 'Test case proposals',
  count: 3,
})

const ANYONES = item({
  kind: 'CASES_TO_RUN',
  owner: 'ANYONE',
  tier: 1,
  issueKey: 'HM-5',
  title: 'Search keeps the price filter',
  count: 2,
  casesToRun: 2,
  estimatedSec: null,
})

const today = (yours: TodayItem[], open: TodayItem[] = []): Today => {
  const next = yours[0] ?? open[0] ?? null
  return aToday({
    nextUp: next,
    yours: yours.filter((each) => each !== next),
    open: open.filter((each) => each !== next),
    yoursTotal: yours.length,
    openTotal: open.length,
  })
}

const cases = (...ids: string[]) =>
  ids.map((id, index) => aProofCase({ caseId: id, caseKey: `TC-${index + 1}`, outcome: 'NOT_RUN' }))

const PROOF = aReleaseProof({
  version: '2.4',
  stackName: 'Web',
  targetDate: '2027-01-29',
  totals: aProofTotals({ issues: 12, built: 7, proven: 4, failing: 1 }),
  issues: [
    aProofIssue({ key: 'HM-1', releaseState: 'IN', proof: 'TO_TEST', cases: cases('c1', 'c2', 'c3') }),
    aProofIssue({ key: 'HM-5', releaseState: 'IN', proof: 'TO_TEST', cases: cases('c4', 'c5') }),
  ],
})

const MOBILE_PROOF = aReleaseProof({
  releaseId: 'rel2',
  stackId: 'st2',
  stackName: 'Mobile',
  version: '1.9',
  totals: aProofTotals({ issues: 5, built: 2, proven: 1, failing: 0 }),
})

const WEB = aStack({
  id: 'st1',
  name: 'Web',
  openRelease: { id: 'rel1', version: '2.4', targetDate: '2027-01-29', status: 'OPEN' },
})
const MOBILE = aStack({
  id: 'st2',
  name: 'Mobile',
  position: 1,
  openRelease: { id: 'rel2', version: '1.9', targetDate: null, status: 'OPEN' },
})

const execution = (n: number): TestExecutionSummary => ({
  id: `ex${n}`,
  caseId: `c${n}`,
  caseKey: `TC-${n}`,
  caseTitle: 'A case',
  caseVersionNo: 1,
  status: null,
  assignee: null,
  executedBy: null,
  executedAt: null,
  durationMs: null,
  defects: [],
  quarantined: false,
})

// ── the server double ───────────────────────────────────────────────────────

interface World {
  projects: Project[]
  today: (projectId: string | null) => Today | Error | Promise<never>
  stacks: Stack[]
  proofs: Record<string, ReleaseProof | Error>
  activity: Error | null
  keys: PermissionKey[]
  runNeedsApproval: boolean
}

let world: World

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const bare = url.pathname
  const only = url.searchParams.get('projectId')

  if (bare === '/home/today') return world.today(only)
  if (bare === '/home/activity') return world.activity ?? aHomeActivity()
  if (bare === '/home/ai-share') return anAiShare()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(world.keys, {}, only)
  if (bare === '/projects') return world.projects
  const project = world.projects.find((each) => bare === `/projects/${each.id}`)
  if (project) return project
  if (bare === '/projects/p1/stacks') return world.stacks
  const releaseId = /^\/releases\/([^/]+)\/proof$/.exec(bare)?.[1]
  if (releaseId) return world.proofs[releaseId]
  if (bare === '/projects/p1/runs/r9') {
    return { ...aRun({ id: 'r9' }), executions: [1, 2, 3, 4, 5].map(execution) }
  }
  if (bare === '/projects/p1/runs/r7') {
    return { ...aRun({ id: 'r7' }), executions: [execution(2), execution(3)] }
  }
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    projects: [HM, QT],
    today: () => today([]),
    stacks: [WEB],
    proofs: { rel1: PROOF, rel2: MOBILE_PROOF },
    activity: null,
    keys: MEMBER_KEYS,
    runNeedsApproval: false,
    ...overrides,
  }
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    const answer = await read(path)
    if (answer instanceof Error) throw answer
    return answer
  }) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string, body: object) => {
    if (path !== '/projects/p1/runs') throw new Error(`unmocked write: ${path}`)
    if (world.runNeedsApproval && !('overrideApprovalGate' in body)) {
      throw new ApiError(409, 'TC-2 is not approved.')
    }
    return aRun({ id: 'r9' })
  }) as never)
  return { get, post }
}

// ── the app ─────────────────────────────────────────────────────────────────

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
  const { unmount } = render(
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
  return { user, unmount }
}

type User = ReturnType<typeof userEvent.setup>

// ── finding things ──────────────────────────────────────────────────────────

const region = (testId: string) => screen.getByTestId(testId)

const arrives = (testId: string) => screen.findByTestId(testId, undefined, ARRIVES)

const regionReads = (testId: string, words: string | RegExp) =>
  waitFor(() => expect(region(testId)).toHaveTextContent(words), ARRIVES)

const address = () => screen.getByTestId('Address').textContent

const rowsOf = (testId: string) => within(region(testId)).queryAllByTestId('Today.Row')

function row(subject: string): HTMLElement {
  const found = screen.getAllByTestId('Today.Row').find((each) => each.textContent?.includes(subject))
  if (!found) throw new Error(`no row for ${subject}`)
  return found
}

/** Waits for the control to be there and usable: a permission gate draws a new node as it opens. */
async function press(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled(), ARRIVES)
  await user.click(control())
}

async function tabTo(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled(), ARRIVES)
  for (let presses = 0; presses < 100; presses += 1) {
    if (document.activeElement === control()) return
    await user.tab()
  }
  throw new Error('the keyboard does not reach the control')
}

const startButton = () => within(region('Today.NextUp')).getByTestId('Today.NextUp.Action')

const runnerAt = (executionId: string, from: string, runId = 'r9') =>
  `/projects/p1/runs/${runId}/executions/${executionId}?mode=focus&from=${encodeURIComponent(from)}`

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('Today journeys', () => {
  it('AC1: opening the product shows Today, and what happened is on Activity, one click away', async () => {
    serve({ today: () => today([TO_RUN]) })
    const { user } = open('/')

    await regionReads('Today.NextUp', 'HM-1')
    expect(address()).toBe('/')
    expect(region('Today.Header')).toBeInTheDocument()
    expect(screen.queryByTestId('Home.Done')).not.toBeInTheDocument()

    await user.click(region('Today.ActivityLink'))

    await arrives('Activity.Header')
    expect(address()).toBe('/activity')
    for (const testId of ['Home.Digest', 'Home.InProgress', 'Home.Done', 'Home.AiShare']) {
      expect(await arrives(testId)).toBeInTheDocument()
    }
    expect(screen.queryByTestId('Home.NeedsYou')).not.toBeInTheDocument()
  })

  it('AC2: one next thing with its reason and one main action, then what waits, then what is open', async () => {
    serve({ today: () => today([TO_RUN, RETEST, FAILED, PROPOSAL], [ANYONES]) })
    open('/')

    await regionReads('Today.NextUp', 'Declined card keeps the basket')
    const next = region('Today.NextUp')
    expect(next).toHaveTextContent('Ready to test')
    expect(next).toHaveTextContent('Somebody is waiting on you')
    expect(next).toHaveTextContent('3 cases to run, about 25 min')
    expect(next).toHaveTextContent('Web 2.4, target 2027-01-29')
    expect(within(next).getByTestId('Today.NextUp.Action')).toHaveTextContent('Start testing')
    expect(within(next).getByTestId('Today.NextUp.Open')).toHaveAttribute(
      'href',
      '/projects/p1/board?issue=HM-1',
    )

    expect(region('Today.Yours')).toHaveTextContent('Waiting on you3')
    expect(rowsOf('Today.Yours')).toHaveLength(3)
    expect(region('Today.Yours')).not.toHaveTextContent('HM-1')
    expect(region('Today.Open')).toHaveTextContent('Open to anyone1')
    expect(rowsOf('Today.Open')).toHaveLength(1)

    expect(row('HM-2')).toHaveTextContent('Ready to test again')
    expect(within(row('HM-2')).getByRole('link', { name: 'Retest: HM-2' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1',
    )
    expect(within(row('Test case proposals')).getByRole('link')).toHaveAttribute(
      'href',
      '/projects/p1/generated-cases',
    )
    expect(within(row('HM-5')).getByRole('button', { name: 'Start testing: HM-5' })).toBeInTheDocument()
    expect(row('HM-5')).not.toHaveTextContent('about')
  })

  it('AC3: draws the server’s order, says why each tier is next, and takes an open item when none is yours', async () => {
    serve({ today: () => today([FAILED, RETEST, PROPOSAL]) })
    const first = open('/')

    await regionReads('Today.NextUp', 'Your own work is stuck')
    expect(rowsOf('Today.Yours').map((each) => each.textContent)).toEqual([
      expect.stringContaining('HM-2'),
      expect.stringContaining('Test case proposals'),
    ])
    first.unmount()

    serve({ today: () => today([PROPOSAL]) })
    const second = open('/')
    await regionReads('Today.NextUp', 'Work for you to pick up')
    expect(region('Today.Yours')).toHaveTextContent('Nothing else waits on you')
    second.unmount()

    serve({ today: () => today([], [ANYONES]) })
    open('/')
    await regionReads('Today.NextUp', 'Nothing waits on you, so this one is open to anyone')
    expect(region('Today.Yours')).toHaveTextContent('Nothing waits on you')
    expect(region('Today.Open')).toHaveTextContent('Nothing else is open to anyone')
  })

  it('AC4: Start testing runs the cases not yet run and opens the first of them', async () => {
    const { post } = serve({ today: () => today([TO_RUN]) })
    const { user } = open('/')

    await press(user, startButton)

    await arrives('Runner.StandIn')
    expect(address()).toBe(runnerAt('ex1', '/'))
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      { name: '2.4 · HM-1', releaseVersion: '2.4', releaseStack: 'Web', caseIds: ['c1', 'c2', 'c3'] },
      expect.anything(),
    )
  })

  it('AC4: an item open to anyone starts from its row', async () => {
    const { post } = serve({ today: () => today([RETEST], [ANYONES]) })
    const { user } = open('/')

    await press(user, () => screen.getByRole('button', { name: 'Start testing: HM-5' }))

    await arrives('Runner.StandIn')
    expect(address()).toBe(runnerAt('ex4', '/'))
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('AC4: an unfinished run is continued, not made again', async () => {
    const running = item({ ...TO_RUN, testRunId: 'r7' })
    const { post } = serve({ today: () => today([running]) })
    const { user } = open('/')

    await regionReads('Today.NextUp', 'Continue testing')
    await press(user, startButton)

    await arrives('Runner.StandIn')
    expect(address()).toBe(runnerAt('ex2', '/', 'r7'))
    expect(post).not.toHaveBeenCalled()
  })

  it('AC4: a run refused for an unapproved case says why, and can be run anyway', async () => {
    // The refused create is the subject.
    drivingAFailedWrite()
    const { post } = serve({ today: () => today([TO_RUN]), runNeedsApproval: true })
    const { user } = open('/')

    await press(user, startButton)

    expect(await arrives('Today.Refusal')).toHaveTextContent('TC-2 is not approved.')
    await user.click(screen.getByTestId('Today.RunAnywayButton'))

    await arrives('Runner.StandIn')
    expect(post.mock.calls.at(-1)?.[1]).toMatchObject({ overrideApprovalGate: true })
  })

  it('AC4: a reader who may not run tests sees the control disabled with the reason', async () => {
    const { post } = serve({ today: () => today([TO_RUN]), keys: ['project:read'] })
    open('/')

    await waitFor(() => expect(startButton().title).toMatch(/record results/i), ARRIVES)
    expect(startButton()).toBeDisabled()
    expect(post).not.toHaveBeenCalled()
  })

  it('J4 AC5: a failed case waits on the assignee; done again, it reads ready to test for the tester', async () => {
    serve({ today: () => today([FAILED]) })
    const engineer = open('/')

    await regionReads('Today.NextUp', 'Failed in testing')
    expect(region('Today.NextUp')).toHaveTextContent('1 case failed')
    expect(screen.getByRole('link', { name: 'See what failed: HM-3' })).toHaveAttribute(
      'href',
      '/projects/p1/board?issue=HM-3',
    )
    expect(screen.getByTestId('Today.NextUp.Open')).toHaveAttribute('href', '/issues/HM-3')

    await engineer.user.click(screen.getByTestId('Today.NextUp.Action'))

    await arrives('Board.StandIn')
    expect(address()).toBe('/projects/p1/board?issue=HM-3')
    engineer.unmount()

    serve({
      today: () =>
        today([item({ ...TO_RUN, issueKey: 'HM-3', title: FAILED.title, count: 1, casesToRun: 1 })]),
    })
    open('/')

    await regionReads('Today.NextUp', 'Ready to test')
    expect(region('Today.NextUp')).toHaveTextContent('HM-3')
    expect(region('Today.NextUp')).not.toHaveTextContent('Failed in testing')
  })

  it('AC6: an item leaves once its cause is gone, and nothing is dismissed by hand', async () => {
    serve({ today: () => today([RETEST, FAILED]) })
    const { user } = open('/')

    await regionReads('Today.NextUp', 'HM-2')
    expect(screen.queryByRole('button', { name: /dismiss|snooze|not now/i })).not.toBeInTheDocument()

    world.today = () => today([FAILED])
    await user.click(region('Today.ActivityLink'))
    await arrives('Activity.Header')
    await user.click(screen.getByTestId('Nav.Wordmark'))

    await regionReads('Today.NextUp', 'HM-3')
    await waitFor(() => expect(region('Today.NextUp')).not.toHaveTextContent('HM-2'), ARRIVES)
    expect(rowsOf('Today.Yours')).toHaveLength(0)
  })

  it('AC6: an archived project is not offered, and the filter is in the address', async () => {
    const { get } = serve({ projects: [HM, QT, OLD], today: () => today([RETEST]) })
    const { user } = open('/')

    await regionReads('Today.NextUp', 'HM-2')
    const filter = region('Today.ProjectFilter')
    await within(filter).findByRole('option', { name: /Quote tool/ }, ARRIVES)
    expect(within(filter).queryByRole('option', { name: /Old shop/ })).not.toBeInTheDocument()

    await user.selectOptions(filter, 'p2')

    await waitFor(() => expect(address()).toBe('/?project=p2'), ARRIVES)
    await waitFor(
      () => expect(get.mock.calls.map(([path]) => path)).toContain('/home/today?projectId=p2'),
      ARRIVES,
    )
    await waitFor(
      () => expect(region('Today.ActivityLink')).toHaveAttribute('href', '/activity?project=p2'),
      ARRIVES,
    )
  })

  it('AC7: a project’s Today lists that project and shows the pulse of each stack’s open release', async () => {
    const { get } = serve({ stacks: [WEB, MOBILE], today: () => today([TO_RUN]) })
    const { user } = open('/projects/p1/today')

    await regionReads('Today.NextUp', 'HM-1')
    expect(get.mock.calls.map(([path]) => path)).toContain('/home/today?projectId=p1')
    expect(screen.queryByTestId('Today.ProjectFilter')).not.toBeInTheDocument()

    await waitFor(() => expect(screen.getAllByTestId('Today.Pulse.Stack')).toHaveLength(2), ARRIVES)
    await regionReads('Today.Pulse', '7 of 12')
    await regionReads('Today.Pulse', '2 of 5')
    const [web, mobile] = screen.getAllByTestId('Today.Pulse.Stack')
    expect(web).toHaveTextContent('Web 2.4')
    expect(web).toHaveTextContent('Target 2027-01-29')
    expect(web).toHaveTextContent('Built7 of 12')
    expect(web).toHaveTextContent('Proven4 of 12')
    expect(web).toHaveTextContent('Failing1')
    expect(mobile).toHaveTextContent('Mobile 1.9')
    expect(mobile).toHaveTextContent('No target date')
    expect(within(web).getByTestId('Today.Pulse.BoardLink')).toHaveAttribute(
      'href',
      '/projects/p1/board?stack=st1',
    )
    expect(within(web).getByRole('link', { name: 'Can we cut?' })).toHaveAttribute(
      'href',
      '/projects/p1/ship-room?stack=st1',
    )

    await user.selectOptions(screen.getByTestId('Today.Pulse.StackPicker'), 'st2')

    await waitFor(() => expect(screen.getAllByTestId('Today.Pulse.Stack')).toHaveLength(1), ARRIVES)
    expect(address()).toBe('/projects/p1/today?stack=st2')
  })

  it('AC7: with no stack the pulse says where to add one', async () => {
    serve({ stacks: [] })
    open('/projects/p1/today')

    await regionReads('Today.Pulse', 'Add your first stack in')
    expect(screen.queryByTestId('Today.Pulse.BoardLink')).not.toBeInTheDocument()
  })

  it('AC7: across projects there is no pulse', async () => {
    serve()
    open('/')

    await regionReads('Today.NextUp', 'Nothing is next')
    expect(screen.queryByTestId('Today.Pulse')).not.toBeInTheDocument()
  })
})

describe('AC26: Today and Activity load, fail and are empty on their own, by keyboard', () => {
  const failed = () => new ApiError(500, 'Server Error')

  it('AC26: each region of Today shows a skeleton until it answers', async () => {
    serve({ today: () => new Promise<never>(() => {}) })
    open('/projects/p1/today')

    for (const testId of ['Today.NextUp', 'Today.Yours', 'Today.Open']) {
      expect(await arrives(`${testId}.Content.Loading`)).toBeInTheDocument()
    }
    await regionReads('Today.Pulse', '7 of 12')
  })

  it('AC26: a failed read says so with a retry, never as nothing waiting, and the pulse still reads', async () => {
    // The failed Today read is the subject.
    drivingAFailedRead()
    serve({ today: failed })
    const { user } = open('/projects/p1/today')

    for (const testId of ['Today.NextUp', 'Today.Yours', 'Today.Open']) {
      expect(await arrives(`${testId}.Content.Error`)).toBeInTheDocument()
    }
    expect(screen.queryByText('Nothing waits on you')).not.toBeInTheDocument()
    await regionReads('Today.Pulse', '7 of 12')

    world.today = () => today([RETEST])
    await user.click(screen.getByTestId('Today.NextUp.Content.Retry'))

    await regionReads('Today.NextUp', 'HM-2')
  })

  it('AC26: a wrong-shaped answer is a failure', async () => {
    // The drifted body is the subject: it must read as failed, not as empty.
    drivingAFailedRead()
    servingADriftedBody()
    serve({ today: () => aToday({ yours: undefined }) })
    open('/')

    expect(await arrives('Today.NextUp.Content.Error')).toBeInTheDocument()
    expect(screen.queryByText('Nothing is next')).not.toBeInTheDocument()
  })

  it('AC26: a failed proof fails its stack’s pulse alone, and never reads as nothing to test', async () => {
    // One release's proof fails: the subject.
    drivingAFailedRead()
    serve({ stacks: [WEB, MOBILE], proofs: { rel1: failed(), rel2: MOBILE_PROOF }, today: () => today([RETEST]) })
    open('/projects/p1/today')

    expect(await arrives('Today.Pulse.Proof.Error')).toBeInTheDocument()
    await regionReads('Today.Pulse', '2 of 5')
    await regionReads('Today.NextUp', 'HM-2')
    expect(screen.getByTestId('Today.Pulse.Proof.Retry')).toBeInTheDocument()
  })

  it('AC26: an empty Today says so in each region', async () => {
    serve()
    open('/')

    await regionReads('Today.NextUp', 'Nothing is next')
    expect(region('Today.Yours')).toHaveTextContent('Nothing waits on you')
    expect(region('Today.Open')).toHaveTextContent('Nothing is open to anyone')
  })

  it('AC26: with no project Today says so and links to Projects', async () => {
    serve({ projects: [OLD] })
    open('/')

    expect(await arrives('Today.NoProject')).toHaveTextContent('No project yet')
    expect(screen.getByRole('link', { name: 'Go to Projects' })).toHaveAttribute('href', '/projects')
    expect(screen.queryByTestId('Today.NextUp')).not.toBeInTheDocument()
  })

  it('AC26: the keyboard reaches Start testing and starts the run', async () => {
    serve({ today: () => today([TO_RUN]) })
    const { user } = open('/')

    await tabTo(user, startButton)
    await user.keyboard('{Enter}')

    await arrives('Runner.StandIn')
  })

  it('AC26: the keyboard reaches a row’s action, the pulse’s links and Activity', async () => {
    serve({ today: () => today([FAILED, RETEST]) })
    const { user } = open('/projects/p1/today')

    await regionReads('Today.NextUp', 'HM-3')
    await regionReads('Today.Pulse', '7 of 12')
    await tabTo(user, () => screen.getByRole('link', { name: 'Retest: HM-2' }))
    await tabTo(user, () => screen.getByTestId('Today.Pulse.ShipRoomLink'))

    for (let presses = 0; presses < 40; presses += 1) await user.tab({ shift: true })
    await tabTo(user, () => screen.getByTestId('Today.ActivityLink'))
    await user.keyboard('{Enter}')

    await arrives('Activity.Header')
    expect(address()).toBe('/activity?project=p1')
  })

  it('AC26: Activity’s filters work by keyboard, and a failed read retries', async () => {
    // The failed activity read is the subject.
    drivingAFailedRead()
    serve({ activity: failed() })
    const { user } = open('/activity')

    for (const testId of ['Home.Digest', 'Home.InProgress', 'Home.Done']) {
      expect(await arrives(`${testId}.Content.Error`)).toBeInTheDocument()
    }
    await regionReads('Home.AiShare', 'No project to measure')

    await tabTo(user, () => screen.getByRole('button', { name: '30 days' }))
    await user.keyboard('{Enter}')
    await waitFor(() => expect(address()).toBe('/activity?since=30d'), ARRIVES)

    world.activity = null
    await tabTo(user, () => screen.getByTestId('Home.Done.Content.Retry'))
    await user.keyboard('{Enter}')

    await regionReads('Home.Done', 'Nothing was finished in this period')
  })
})
