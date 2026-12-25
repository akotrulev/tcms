/**
 * Plan 051: the journeys that cross the workspace's screens (J1–J5, AC15, AC19, AC24), each through the
 * app's own router with every screen real. The API is one stateful set of `api` doubles that
 * `contractDoubles` checks against the contract: a result recorded in the runner is what Today, the
 * Board, the Ship room and the proof map read next.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../a11y/AnnouncerProvider'
import { api } from '../api/client'
import type { ExecutionResultInput } from '../api/queries'
import type {
  BoardIssueCard,
  CaseStatus,
  ProofCase,
  ProofIssue,
  ReleaseProof,
  TestExecutionSummary,
  TestRunInput,
  Today,
  TodayItem,
} from '../api/types'
import { SessionRecoveryContext } from '../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../components/ui'
import { NotificationsProvider } from '../notifications/NotificationsProvider'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aCase,
  aHomeActivity,
  aProject,
  aProjectWorkflow,
  aProofCase,
  aProofIssue,
  aProofTotals,
  aReleaseChanges,
  aReleaseProof,
  aRun,
  aStack,
  aStatusRef,
  aToday,
  aTodayItem,
  aUserRef,
  anAiShare,
  anAssistStatus,
  anExecution,
  anIssue,
  anIssueComment,
  anIssueTestCase,
  boardContents,
  projectSettings,
} from '../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../test/permissions'
import { createTestQueryClient } from '../test/queryClient'
import { TestProviders } from '../test/TestProviders'
import { ColorSchemeProvider } from './colorScheme'
import { AppRouter } from './router'

vi.setConfig({ testTimeout: 90_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

const ME = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const PROJECT = aProject({ id: 'p1', key: 'PRJ', name: 'Home market' })

const WEB = aStack({
  id: 'st1',
  name: 'Web',
  openRelease: { id: 'rel1', version: '2.4', targetDate: '2027-01-29', status: 'OPEN' },
})

const status = (id: string, name: string, kind: CaseStatus['kind']): CaseStatus => ({
  id,
  name,
  kind,
  color: '#000000',
  countsAsPass: kind === 'PASSED',
  isFinal: kind !== 'BLOCKED',
})

const STATUSES = [
  status('st-passed', 'Passed', 'PASSED'),
  status('st-failed', 'Failed', 'FAILED'),
  status('st-blocked', 'Blocked', 'BLOCKED'),
  status('st-skipped', 'Skipped', 'SKIPPED'),
]

const READY = aStatusRef({ id: 's-ready', name: 'Ready' })
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 1, role: 'DONE' })

const BOARD = aBoardConfig({
  columns: [
    { id: 'col-ready', name: 'Ready', position: 0, wipLimit: null, statuses: [READY], defaultStatusId: READY.id },
    { id: 'col-done', name: 'In release', position: 1, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
  ],
})

const CASES = {
  c1: { key: 'TC-1', title: 'A declined card names the reason' },
  c2: { key: 'TC-2', title: 'The basket is kept' },
  c3: { key: 'TC-3', title: 'A refund reaches the card' },
  c4: { key: 'TC-4', title: 'A wallet returns to payment' },
  c5: { key: 'TC-5', title: 'The second page follows' },
} as const

type CaseId = keyof typeof CASES

interface Story {
  key: string
  title: string
  built: boolean
  blocked?: boolean
  cases: CaseId[]
}

/** One of each obstacle: to test (built and not), blocked, no case, failing and not built. */
const STORIES: Story[] = [
  { key: 'PRJ-1', title: 'Declined card keeps the basket', built: true, cases: ['c1', 'c2'] },
  { key: 'PRJ-2', title: 'Refund an order', built: true, blocked: true, cases: ['c3'] },
  { key: 'PRJ-3', title: 'Print a receipt', built: true, cases: [] },
  { key: 'PRJ-4', title: 'Pay with a wallet', built: true, cases: ['c4'] },
  { key: 'PRJ-5', title: 'Page the order list', built: false, cases: ['c5'] },
]

interface Result {
  outcome: ProofCase['outcome']
  runId: string
  executionId: string
}

interface Run {
  id: string
  name: string
  rows: TestExecutionSummary[]
}

let results: Map<CaseId, Result>
let runs: Map<string, Run>
let posted: TestRunInput[]

const executionRow = (runId: string, caseId: CaseId, result?: CaseStatus): TestExecutionSummary => ({
  id: `${runId}-${caseId}`,
  caseId,
  caseKey: CASES[caseId].key,
  caseTitle: CASES[caseId].title,
  caseVersionNo: 1,
  status: result ?? null,
  assignee: null,
  executedBy: result ? ME : null,
  executedAt: result ? '2027-01-20T09:12:00Z' : null,
  durationMs: null,
  defects: [],
  quarantined: false,
})

/** The outcomes before anything is done: c3 passed, c4 failed (its run is still readable). */
function reset() {
  posted = []
  runs = new Map([
    [
      'r0',
      {
        id: 'r0',
        name: '2.4 · PRJ-4',
        rows: [executionRow('r0', 'c3', STATUSES[0]), executionRow('r0', 'c4', STATUSES[1])],
      },
    ],
  ])
  results = new Map([
    ['c3', { outcome: 'PASSED', runId: 'r0', executionId: 'r0-c3' }],
    ['c4', { outcome: 'FAILED', runId: 'r0', executionId: 'r0-c4' }],
  ])
}

/** As the server reads it: the newest unfinished run holding every case of the story still to run. */
function openRunOf(story: Story): Run | undefined {
  const toRun = story.cases.filter((caseId) => results.get(caseId)?.outcome !== 'PASSED')
  if (toRun.length === 0) return undefined
  return [...runs.values()].findLast(
    (run) =>
      run.rows.some((row) => !row.status) &&
      toRun.every((caseId) => run.rows.some((row) => row.caseId === caseId)),
  )
}

function proofCase(caseId: CaseId): ProofCase {
  const result = results.get(caseId)
  return aProofCase({
    caseId,
    caseKey: CASES[caseId].key,
    title: CASES[caseId].title,
    estimatedDurationSec: 300,
    ...(result && {
      outcome: result.outcome,
      runId: result.runId,
      runKey: 'TR-1',
      executionId: result.executionId,
      executedBy: ME,
      executedAt: '2027-01-20T09:12:00Z',
    }),
  })
}

function proofIssue(story: Story): ProofIssue {
  const cases = story.cases.map(proofCase)
  const failing = cases.some((linked) => linked.outcome === 'FAILED')
  const proven = story.built && cases.length > 0 && cases.every((linked) => linked.outcome === 'PASSED')
  const open = openRunOf(story)
  return aProofIssue({
    key: story.key,
    title: story.title,
    blocked: story.blocked ?? false,
    releaseState: story.built ? 'IN' : 'TARGETING',
    proof: cases.length === 0 ? 'NO_CASES' : failing ? 'FAILING' : proven ? 'PROVEN' : 'TO_TEST',
    cases,
    openRun: open ? { runId: open.id, runKey: 'TR-1' } : null,
  })
}

function proof(): ReleaseProof {
  const issues = STORIES.map(proofIssue)
  const count = (test: (issue: ProofIssue) => boolean) => issues.filter(test).length
  const cases = issues.flatMap((issue) => issue.cases)
  const outcomes = (outcome: ProofCase['outcome']) =>
    cases.filter((linked) => linked.outcome === outcome).length
  return aReleaseProof({
    version: '2.4',
    stackName: 'Web',
    targetDate: '2027-01-29',
    verdict: 'NOT_READY',
    totals: aProofTotals({
      issues: issues.length,
      built: count((issue) => issue.releaseState === 'IN'),
      proven: count((issue) => issue.proof === 'PROVEN'),
      failing: count((issue) => issue.proof === 'FAILING'),
      toTest: count((issue) => issue.proof === 'TO_TEST'),
      noCases: count((issue) => issue.proof === 'NO_CASES'),
      blocked: count((issue) => issue.blocked),
      cases: {
        total: cases.length,
        passed: outcomes('PASSED'),
        failed: outcomes('FAILED'),
        blockedOrSkipped: outcomes('BLOCKED_OR_SKIPPED'),
        notRun: outcomes('NOT_RUN'),
        stale: 0,
      },
    }),
    issues,
  })
}

const todayItem = (story: Story, overrides: Partial<TodayItem>) =>
  aTodayItem({
    projectId: 'p1',
    projectKey: 'PRJ',
    releaseId: 'rel1',
    releaseVersion: '2.4',
    stackName: 'Web',
    targetDate: '2027-01-29',
    issueKey: story.key,
    title: story.title,
    ...overrides,
  })

function today(): Today {
  const current = proof()
  const storyOf = (key: string) => STORIES.find((story) => story.key === key)!
  const toTest = current.issues
    .filter((issue) => issue.proof === 'TO_TEST' && issue.releaseState === 'IN')
    .map((issue) => {
      const left = issue.cases.filter((linked) => linked.outcome !== 'PASSED').length
      return todayItem(storyOf(issue.key), {
        kind: 'CASES_TO_RUN',
        tier: 1,
        count: left,
        casesToRun: left,
        estimatedSec: left * 300,
        testRunId: issue.openRun?.runId ?? null,
      })
    })
  const failed = current.issues
    .filter((issue) => issue.proof === 'FAILING')
    .map((issue) => todayItem(storyOf(issue.key), { kind: 'CASES_FAILED', tier: 2, count: 1 }))
  const all = [...toTest, ...failed]
  return aToday({ nextUp: all[0] ?? null, yours: all.slice(1), yoursTotal: all.length })
}

const card = (story: Story) =>
  aBoardIssueCard({
    key: story.key,
    title: story.title,
    columnId: story.built ? 'col-done' : 'col-ready',
    status: story.built ? DONE : READY,
    allowedTransitions: story.built ? [READY] : [DONE],
    stack: { id: WEB.id, name: WEB.name },
    releaseState: story.built ? 'IN' : 'TARGETING',
    releaseVersion: '2.4',
    blocked: story.blocked
      ? { reason: 'Waiting on the provider', since: '2026-12-20T09:00:00Z', by: null }
      : null,
  }) satisfies BoardIssueCard

function runOf(runId: string): Run {
  const run = runs.get(runId)
  if (!run) throw new Error(`unmocked run: ${runId}`)
  return run
}

function execution(runId: string, executionId: string) {
  const row = runOf(runId).rows.find((each) => each.id === executionId)
  if (!row) throw new Error(`unmocked execution: ${executionId}`)
  return anExecution({ ...row, steps: [], preconditions: [] })
}

function read(path: string): unknown {
  const bare = new URL(path, 'http://tcms.test').pathname

  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/home/today') return today()
  if (bare === '/home/activity') return aHomeActivity()
  if (bare === '/home/ai-share') return anAiShare()
  if (bare === '/me/permissions') {
    return heldPermissions(MEMBER_KEYS, {}, path.includes('projectId=') ? 'p1' : null)
  }
  if (bare === '/me/tracker-identities') return []
  if (bare === '/projects') return [PROJECT]
  if (bare === '/projects/p1') return PROJECT
  if (bare === '/boards/b1') return BOARD
  if (bare === '/boards/b1/cards') {
    return boardContents({
      openReleases: [{ stackId: 'st1', stackName: 'Web', releaseId: 'rel1', version: '2.4' }],
      lanes: [aBoardLane({ cards: STORIES.map(card) })],
    })
  }
  if (bare === '/releases/rel1/proof') return proof()
  if (bare === '/releases/rel1/changes') return aReleaseChanges()
  if (bare === '/projects/p1/stacks') return [WEB]
  if (bare === '/projects/p1/boards') return [aBoardSummary()]
  if (bare === '/projects/p1/members') return [ME]
  if (bare === '/projects/p1/workflow') return aProjectWorkflow({ statuses: [READY, DONE] })
  if (bare === '/projects/p1/settings') return projectSettings({ projectId: 'p1' })
  if (bare === '/projects/p1/statuses') return STATUSES
  if (/^\/projects\/p1\/(labels|releases|classification)$/.test(bare)) return []
  if (bare === '/projects/p1/ai-proposals') return { items: [], total: 0, page: 0, size: 50 }

  const run = /^\/projects\/p1\/runs\/([^/]+)$/.exec(bare)?.[1]
  if (run) {
    const { id, name, rows } = runOf(run)
    return { ...aRun({ id, name, status: 'IN_PROGRESS', releaseVersion: '2.4' }), executions: rows }
  }
  const at = /^\/projects\/p1\/runs\/([^/]+)\/executions\/([^/]+)$/.exec(bare)
  if (at) return execution(at[1], at[2])
  const testCase = /^\/projects\/p1\/cases\/([^/]+)$/.exec(bare)?.[1]
  if (testCase) return aCase({ id: testCase })

  const issue = /^\/issues\/([^/]+)$/.exec(bare)?.[1]
  if (issue) return anIssue({ key: issue })
  if (/^\/issues\/[^/]+\/comments$/.test(bare)) return [anIssueComment()]
  if (/^\/issues\/[^/]+\/test-cases$/.test(bare)) return [anIssueTestCase()]
  if (/^\/issues\/[^/]+\/case-suggestions$/.test(bare)) return []
  throw new Error(`unmocked read: ${path}`)
}

/** A run over the named cases, its results blank. */
function addRun(name: string, caseIds: CaseId[]): Run {
  const id = `r${runs.size}`
  const run = { id, name, rows: caseIds.map((caseId) => executionRow(id, caseId)) }
  runs.set(id, run)
  return run
}

function serve() {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  vi.spyOn(api, 'post').mockImplementation((async (path: string, body: TestRunInput) => {
    if (path !== '/projects/p1/runs') throw new Error(`unmocked write: ${path}`)
    posted.push(body)
    const { id, name } = addRun(body.name, body.caseIds as CaseId[])
    return aRun({ id, name, status: 'NOT_STARTED', releaseVersion: body.releaseVersion })
  }) as never)
  vi.spyOn(api, 'patch').mockImplementation((async (path: string, body: ExecutionResultInput) => {
    const at = /^\/projects\/p1\/runs\/([^/]+)\/executions\/([^/]+)$/.exec(path)
    if (!at) throw new Error(`unmocked write: ${path}`)
    const [, runId, executionId] = at
    const run = runOf(runId)
    const result = STATUSES.find((each) => each.id === body.statusId) ?? null
    run.rows = run.rows.map((row) =>
      row.id === executionId
        ? { ...row, status: result, executedBy: ME, executedAt: '2027-01-20T09:30:00Z' }
        : row,
    )
    const caseId = run.rows.find((row) => row.id === executionId)!.caseId as CaseId
    results.set(caseId, {
      outcome:
        result?.kind === 'PASSED' ? 'PASSED' : result?.kind === 'FAILED' ? 'FAILED' : 'BLOCKED_OR_SKIPPED',
      runId,
      executionId,
    })
    return execution(runId, executionId)
  }) as never)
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
  serve()
  const user = userEvent.setup()
  render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={ME.id}>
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
const arrivesAt = (to: string) => waitFor(() => expect(address()).toBe(to), ARRIVES)

const heading = (name: string) => screen.findByRole('heading', { level: 1, name }, ARRIVES)

/** Presses a control once its permission gate and its reads have let it be pressed. */
async function press(user: User, testId: string) {
  await waitFor(() => expect(screen.getByTestId(testId)).toBeEnabled(), ARRIVES)
  await user.click(screen.getByTestId(testId))
}

/** The runner on the named case, alone on the screen. */
async function runnerOn(caseId: CaseId) {
  await heading(CASES[caseId].title)
  expect(screen.queryByTestId('Nav.Launcher')).not.toBeInTheDocument()
  expect(screen.queryByTestId('Nav.ProjectTabs')).not.toBeInTheDocument()
  expect(screen.queryByTestId('Nav.BottomTabs')).not.toBeInTheDocument()
}

async function pass(user: User, caseId: CaseId) {
  await runnerOn(caseId)
  await press(user, 'Runner.Verdict.Passed')
}

const drawer = () => screen.findByRole('dialog', undefined, ARRIVES)

const cardsShown = () =>
  STORIES.map((story) => story.key).filter((key) =>
    screen.queryByTestId(new RegExp(`^ProjectBoard\\..*\\.Card\\.${key}$`)),
  )

beforeEach(() => {
  localStorage.clear()
  reset()
})

describe('J1: from Today to the runner and back', () => {
  it.each(['/', '/projects/p1/today'])(
    'starts testing from %s, records every case and returns there with the item gone',
    async (from) => {
      const user = open(from)
      await waitFor(
        () => expect(screen.getByTestId('Today.NextUp')).toHaveTextContent('PRJ-1'),
        ARRIVES,
      )

      await press(user, 'Today.NextUp.Action')
      await runnerOn('c1')
      expect(address()).toBe(`/projects/p1/runs/r1/executions/r1-c1?mode=focus&from=${encodeURIComponent(from)}`)
      expect(posted).toEqual([
        expect.objectContaining({ releaseVersion: '2.4', releaseStack: 'Web', caseIds: ['c1', 'c2'] }),
      ])
      await pass(user, 'c1')
      await pass(user, 'c2')

      await arrivesAt(from)
      await waitFor(
        () => expect(screen.getByTestId('Today.NextUp')).toHaveTextContent('PRJ-4'),
        ARRIVES,
      )
      expect(screen.getByTestId('Today.NextUp')).not.toHaveTextContent('PRJ-1')
      expect(screen.queryByTestId('Today.Row')).not.toBeInTheDocument()
    },
  )

  it('continues an unfinished run on its first case without a result', async () => {
    addRun('2.4 · PRJ-1', ['c1', 'c2']).rows[0] = executionRow('r1', 'c1', STATUSES[0])
    results.set('c1', { outcome: 'PASSED', runId: 'r1', executionId: 'r1-c1' })
    const user = open('/')

    await waitFor(
      () => expect(screen.getByTestId('Today.NextUp.Action')).toHaveTextContent('Continue testing'),
      ARRIVES,
    )
    await press(user, 'Today.NextUp.Action')
    await pass(user, 'c2')

    await arrivesAt('/')
    expect(posted).toEqual([])
  })

  it('"Open" on the next item shows that story in the Board drawer', async () => {
    const user = open('/')

    await user.click(await screen.findByTestId('Today.NextUp.Open', undefined, ARRIVES))

    await arrivesAt('/projects/p1/board?issue=PRJ-1')
    expect(await within(await drawer()).findByTestId('StoryDrawer.RunButton', undefined, ARRIVES))
      .toHaveTextContent('Run the 2 to test')
  })

  it('J4: "See what failed" shows the failing case in the Board drawer', async () => {
    const user = open('/')

    await user.click(
      await screen.findByRole('link', { name: 'See what failed: PRJ-4' }, ARRIVES),
    )

    await arrivesAt('/projects/p1/board?issue=PRJ-4')
    const panel = await drawer()
    await waitFor(
      () => expect(within(panel).getByTestId('StoryDrawer.Proof')).toHaveTextContent('Failing'),
      ARRIVES,
    )
    expect(within(panel).getByTestId('StoryDrawer.Case')).toHaveTextContent('TC-4')
  })

  it.each([
    ['Today.Pulse.BoardLink', '/projects/p1/board?stack=st1', 'Board'],
    ['Today.Pulse.ShipRoomLink', '/projects/p1/ship-room?stack=st1', 'Ship room'],
  ])('%s opens the other screen on the same stack', async (testId, to, title) => {
    const user = open('/projects/p1/today')

    await user.click(await screen.findByTestId(testId, undefined, ARRIVES))

    await arrivesAt(to)
    await heading(title)
  })
})

describe('J2: from the Board drawer to the runner and back', () => {
  const BOARD_AT = '/projects/p1/board?stack=st1'
  const STORY_AT = `${BOARD_AT}&issue=PRJ-1`

  async function openStory(user: User) {
    await user.click(
      await screen.findByRole('link', { name: 'Declined card keeps the basket' }, ARRIVES),
    )
    await arrivesAt(STORY_AT)
    return drawer()
  }

  it('runs the cases to test and returns to the same Board with the drawer on the story', async () => {
    const user = open(BOARD_AT)
    await openStory(user)

    await press(user, 'StoryDrawer.RunButton')
    await pass(user, 'c1')
    expect(new URLSearchParams(address()!.split('?')[1]).get('from')).toBe(STORY_AT)
    await pass(user, 'c2')

    await arrivesAt(STORY_AT)
    const panel = await drawer()
    await waitFor(
      () => expect(within(panel).getByTestId('StoryDrawer.Proof')).toHaveTextContent('Proven'),
      ARRIVES,
    )
    expect(within(panel).getAllByTestId('StoryDrawer.Case').map((row) => row.textContent)).toEqual([
      expect.stringContaining('Passed'),
      expect.stringContaining('Passed'),
    ])

    await user.click(within(panel).getByTestId('StoryDrawer.Close'))
    await arrivesAt(BOARD_AT)
  })

  it('comes back by the runner\'s own link, and "Continue" resumes the same run', async () => {
    const user = open(BOARD_AT)
    await openStory(user)

    await press(user, 'StoryDrawer.RunButton')
    await pass(user, 'c1')
    await runnerOn('c2')
    await user.click(screen.getByRole('link', { name: 'Back to Board' }))
    await arrivesAt(STORY_AT)

    await press(user, 'StoryDrawer.ContinueButton')
    await pass(user, 'c2')

    await arrivesAt(STORY_AT)
    expect(posted).toHaveLength(1)
  })

  it('"Run again" on one case runs that case alone and returns', async () => {
    const user = open(`${BOARD_AT}&issue=PRJ-4`)

    await press(user, 'StoryDrawer.RerunButton')
    await pass(user, 'c4')

    await arrivesAt(`${BOARD_AT}&issue=PRJ-4`)
    expect(posted.map((run) => run.caseIds)).toEqual([['c4']])
    await waitFor(
      () => expect(screen.getByTestId('StoryDrawer.Proof')).toHaveTextContent('Proven'),
      ARRIVES,
    )
  })
})

describe('J3: from the Ship room to the stories it counts', () => {
  const SHIP = '/projects/p1/ship-room?stack=st1'

  it.each([
    ['See the blocked stories', 'blocked', 'Board.Chip.Blocked', ['PRJ-2']],
    ['See what is to test', 'to-test', 'Board.Chip.ToTest', ['PRJ-1']],
    ['See stories with no case', 'no-case', 'Board.Chip.NoCase', ['PRJ-3']],
  ])('"%s" opens the Board with that filter on', async (action, show, chip, keys) => {
    const user = open(SHIP)

    await user.click(await screen.findByRole('link', { name: action }, ARRIVES))

    await arrivesAt(`/projects/p1/board?stack=st1&show=${show}`)
    await waitFor(
      () => expect(screen.getByTestId(chip)).toHaveAttribute('aria-pressed', 'true'),
      ARRIVES,
    )
    await waitFor(() => expect(cardsShown()).toEqual(keys), ARRIVES)
  })

  it('"See what is to test" also names the story it counts that is not built, and opens it', async () => {
    const user = open(SHIP)
    expect(await screen.findByText('2 stories are still to test', undefined, ARRIVES)).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'See what is to test' }))
    const note = await screen.findByTestId('Board.Chip.NotBuilt', undefined, ARRIVES)
    expect(note).toHaveTextContent('Also still to test, but not in the release yet:PRJ-5')
    await user.click(within(note).getByRole('link', { name: 'PRJ-5' }))

    await arrivesAt('/projects/p1/board?stack=st1&show=to-test&issue=PRJ-5')
    const panel = await drawer()
    await waitFor(
      () => expect(within(panel).getByTestId('StoryDrawer.Proof')).toHaveTextContent('To test'),
      ARRIVES,
    )
  })

  it('"See the failures" opens the proof map, and "Open the story" the Board drawer on it', async () => {
    const user = open(SHIP)

    await user.click(await screen.findByRole('link', { name: 'See the failures' }, ARRIVES))
    await arrivesAt('/projects/p1/ship-room/proof?stack=st1')
    await user.click(await screen.findByRole('button', { name: 'TC-4, Failed' }, ARRIVES))
    await user.click(screen.getByTestId('ProofMap.OpenStory'))

    await arrivesAt('/projects/p1/board?stack=st1&issue=PRJ-4')
    const panel = await drawer()
    await waitFor(
      () => expect(within(panel).getByTestId('StoryDrawer.Proof')).toHaveTextContent('Failing'),
      ARRIVES,
    )
  })

  it('"Run again" on the proof map returns to the map, on the same case, with the new result', async () => {
    const user = open('/projects/p1/ship-room/proof?stack=st1')

    await user.click(await screen.findByRole('button', { name: 'TC-4, Failed' }, ARRIVES))
    const picked = address()!
    await press(user, 'ProofMap.RerunButton')
    await runnerOn('c4')
    expect(screen.getByRole('link', { name: 'Back to Proof map' })).toHaveAttribute('href', picked)
    await pass(user, 'c4')

    await arrivesAt(picked)
    expect(await screen.findByRole('button', { name: 'TC-4, Passed' }, ARRIVES)).toBeInTheDocument()
  })
})

describe('J5 / AC24: the old addresses and the three tabs', () => {
  it("lands a project's own address on its Today", async () => {
    open('/projects/p1')

    await arrivesAt('/projects/p1/today')
    await heading('Today')
    expect(await screen.findByTestId('Today.Pulse', undefined, ARRIVES)).toBeInTheDocument()
  })

  it("lands the Work board view's address on the Board", async () => {
    open('/projects/p1/work?view=board')

    await arrivesAt('/projects/p1/board')
    await heading('Board')
    expect(await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)).toBeInTheDocument()
  })

  /* What the cut page's bar and the toasts offset themselves by; the runner draws none. */
  it('marks the bottom bar, for what else is fixed to the bottom of a phone', async () => {
    open('/projects/p1/today')

    expect(await screen.findByTestId('Nav.BottomTabs', undefined, ARRIVES))
      .toHaveAttribute('data-bottom-bar')
  })

  it('opens each of Today, Board and Ship room from its tab', async () => {
    const user = open('/projects/p1/today')
    const tabs = () => within(screen.getByTestId('Nav.ProjectTabs'))
    await screen.findByTestId('Today.Pulse', undefined, ARRIVES)

    await user.click(tabs().getByTestId('Nav.Link.Board'))
    await arrivesAt('/projects/p1/board')
    expect(await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)).toBeInTheDocument()

    await user.click(tabs().getByTestId('Nav.Link.Shiproom'))
    await arrivesAt('/projects/p1/ship-room')
    expect(await screen.findByTestId('ShipRoom.Verdict', undefined, ARRIVES)).toBeInTheDocument()

    await user.click(tabs().getByTestId('Nav.Link.Today'))
    await arrivesAt('/projects/p1/today')
    expect(await screen.findByTestId('Today.NextUp', undefined, ARRIVES)).toBeInTheDocument()
  })
})
