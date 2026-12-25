/**
 * Plan 051, task FE2: the Board and the story drawer
 * (`docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`, S3, S4, J2, AC8–AC13 and AC26),
 * driven through the app's own router with `api` doubles that `contractDoubles` checks against the
 * contract.
 *
 * What jsdom cannot say is not asserted: nothing here measures the board at 390px.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type { BoardIssueCard, PermissionKey, ReleaseProof, Stack } from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aCardMoveResult,
  aProject,
  aProjectWorkflow,
  aProofCase,
  aProofIssue,
  aProofTotals,
  aReleaseProof,
  aRun,
  aStack,
  aStatusRef,
  aToday,
  aUserRef,
  anAssistStatus,
  anIssue,
  anIssueComment,
  anIssueTestCase,
  aLinkedCasesSummary,
  boardContents,
  projectSettings,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { runnerAddress } from '../runs/useStartTesting'

vi.setConfig({ testTimeout: 60_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

const ME = aUserRef({ id: 'u1', displayName: 'Nora' })
const BOARD_PATH = '/projects/p1/board'

const READY = aStatusRef({ id: 's-ready', name: 'Ready' })
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 1, role: 'DONE' })

const BOARD = aBoardConfig({
  columns: [
    { id: 'col-ready', name: 'Ready', position: 0, wipLimit: null, statuses: [READY], defaultStatusId: READY.id },
    { id: 'col-done', name: 'In release', position: 1, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
  ],
})

const WEB = aStack({
  id: 'st1',
  name: 'Web',
  openRelease: { id: 'rel1', version: '2.4', targetDate: '2027-01-15', status: 'OPEN' },
})
const API_STACK = aStack({
  id: 'st2',
  name: 'API',
  position: 1,
  openRelease: { id: 'rel2', version: '3.1', targetDate: null, status: 'OPEN' },
})

const built = (key: string, title: string, stack: Stack, overrides: Partial<BoardIssueCard> = {}) =>
  aBoardIssueCard({
    key,
    title,
    columnId: 'col-done',
    status: DONE,
    allowedTransitions: [READY],
    stack: { id: stack.id, name: stack.name },
    releaseState: 'IN',
    releaseVersion: stack.openRelease!.version,
    ...overrides,
  })

const unbuilt = (key: string, title: string, overrides: Partial<BoardIssueCard> = {}) =>
  aBoardIssueCard({
    key,
    title,
    columnId: 'col-ready',
    status: READY,
    allowedTransitions: [DONE],
    ...overrides,
  })

const CARDS = [
  built('PRJ-1', 'Pay with a saved card', WEB, { assignee: ME }),
  built('PRJ-2', 'Refund an order', WEB, {
    blocked: { reason: 'Waiting on the provider', since: '2026-12-20T09:00:00Z', by: null },
  }),
  built('PRJ-3', 'Print a receipt', WEB),
  built('PRJ-4', 'Rate limit sign-in', API_STACK, { assignee: ME }),
  unbuilt('PRJ-5', 'Page the order list', {
    stack: { id: 'st2', name: 'API' },
    releaseState: 'TARGETING',
    releaseVersion: '3.1',
  }),
  unbuilt('PRJ-9', 'Tidy the logs'),
]

/** The same cards, each served a summary that says something the release proof does not. */
const SERVED_ELSEWHERE = CARDS.map((row) => ({
  ...row,
  linkedCases: aLinkedCasesSummary({ total: 7, passing: 0, failing: 7, blocked: 0, notRun: 0 }),
}))

const caseRow = (n: number, title: string, overrides: Parameters<typeof aProofCase>[0] = {}) =>
  aProofCase({ caseId: `c${n}`, caseKey: `TC-${n}`, title, ...overrides })

const PRJ1_CASES = [
  caseRow(1, 'A saved card pays', {
    outcome: 'PASSED',
    runId: 'r0',
    runKey: 'TR-9',
    executionId: 'ex0',
    build: '812',
    executedBy: aUserRef({ id: 'u2', displayName: 'Milo' }),
    executedAt: '2026-12-22T09:00:00Z',
  }),
  caseRow(2, 'An expired card is refused'),
  caseRow(3, 'A declined card says why'),
]

const proofIssue = (
  key: string,
  overrides: Parameters<typeof aProofIssue>[0] = {},
) => aProofIssue({ key, releaseState: 'IN', ...overrides })

function webProof(prj1: Partial<ReturnType<typeof proofIssue>> = {}): ReleaseProof {
  return aReleaseProof({
    releaseId: 'rel1',
    stackId: 'st1',
    stackName: 'Web',
    version: '2.4',
    targetDate: '2027-01-15',
    totals: aProofTotals({
      cases: { total: 4, passed: 1, failed: 1, blockedOrSkipped: 0, notRun: 2, stale: 0 },
    }),
    issues: [
      proofIssue('PRJ-1', { proof: 'TO_TEST', cases: PRJ1_CASES, ...prj1 }),
      proofIssue('PRJ-2', {
        proof: 'FAILING',
        cases: [caseRow(4, 'A refund reaches the card', { outcome: 'FAILED' })],
      }),
      proofIssue('PRJ-3'),
    ],
  })
}

const API_PROOF = aReleaseProof({
  releaseId: 'rel2',
  stackId: 'st2',
  stackName: 'API',
  version: '3.1',
  totals: aProofTotals({
    cases: { total: 2, passed: 1, failed: 0, blockedOrSkipped: 0, notRun: 1, stale: 0 },
  }),
  issues: [
    proofIssue('PRJ-4', { proof: 'PROVEN', cases: [caseRow(5, 'The sixth try waits', { outcome: 'PASSED' })] }),
    proofIssue('PRJ-5', {
      proof: 'TO_TEST',
      releaseState: 'TARGETING',
      cases: [caseRow(6, 'The second page follows')],
    }),
  ],
})

const execution = (n: number, status: null | { kind: 'PASSED' } = null) => ({
  id: `ex${n}`,
  caseId: `c${n}`,
  caseKey: `TC-${n}`,
  caseTitle: `Case ${n}`,
  caseVersionNo: 1,
  status: status && { id: 'st-passed', name: 'Passed', kind: 'PASSED', color: '#2e7d32', countsAsPass: true, isFinal: true },
  assignee: null,
  executedBy: null,
  executedAt: null,
  durationMs: null,
  defects: [],
  quarantined: false,
})

interface World {
  keys: PermissionKey[]
  stacks: Stack[]
  cards: BoardIssueCard[]
  web: ReleaseProof
  /** Reads that answer with a server failure. */
  down: RegExp | null
  /** Reads that never answer. */
  hung: RegExp | null
}

let world: World

function read(path: string): unknown {
  const bare = path.replace(/\?.*$/, '')
  if (world.down?.test(bare)) throw new ApiError(500, 'The server failed.')
  if (world.hung?.test(bare)) return new Promise(() => {})

  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/home/today') return aToday()
  if (bare === '/me/permissions') {
    return heldPermissions(world.keys, {}, path.includes('projectId=') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/boards/b1' || bare === '/boards/b2') return BOARD
  if (bare === '/boards/b1/cards' || bare === '/boards/b2/cards') {
    return boardContents({
      boardId: bare.split('/')[2],
      openReleases: [
        { stackId: 'st1', stackName: 'Web', releaseId: 'rel1', version: '2.4' },
        { stackId: 'st2', stackName: 'API', releaseId: 'rel2', version: '3.1' },
      ],
      lanes: [aBoardLane({ cards: world.cards })],
    })
  }
  if (bare === '/releases/rel1/proof') return world.web
  if (bare === '/releases/rel2/proof') return API_PROOF
  if (bare === '/issues/PRJ-1') {
    return anIssue({
      key: 'PRJ-1',
      title: 'Pay with a saved card',
      description: 'A shopper pays with the card they kept.',
      acceptanceCriteria: [],
    })
  }
  if (bare === '/issues/PRJ-9') return anIssue({ key: 'PRJ-9', title: 'Tidy the logs' })
  if (bare === '/issues') return []
  if (/^\/issues\/[^/]+\/comments$/.test(bare)) {
    return [anIssueComment({ body: 'The provider sandbox is back.' })]
  }
  if (/^\/issues\/PRJ-9\/test-cases$/.test(bare)) {
    return [anIssueTestCase({ caseId: 'c7', caseKey: 'TC-7', title: 'Logs stay quiet' })]
  }
  if (/^\/issues\/[^/]+\/test-cases$/.test(bare)) return [anIssueTestCase()]
  if (/^\/issues\/[^/]+\/case-suggestions$/.test(bare)) return []
  if (bare === '/projects/p1/ai-proposals') return { items: [], total: 0, page: 0, size: 50 }
  if (bare === '/projects/p1/runs/r1') {
    return {
      ...aRun({ id: 'r1', status: 'IN_PROGRESS' }),
      executions: [execution(1, { kind: 'PASSED' }), execution(2), execution(3), execution(4)],
    }
  }
  /* The runner is another screen's: its own reads are left unanswered once the app has gone there. */
  if (bare === '/projects/p1/statuses' || bare.startsWith('/projects/p1/runs/r1/')) {
    return new Promise(() => {})
  }

  switch (/^\/projects\/p1\/(.+)$/.exec(bare)?.[1]) {
    case 'workflow':
      return aProjectWorkflow({ statuses: [READY, DONE] })
    case 'settings':
      return projectSettings({ projectId: 'p1' })
    case 'stacks':
      return world.stacks
    case 'boards':
      return [aBoardSummary(), aBoardSummary({ id: 'b2', name: 'Refinement', kind: 'REFINEMENT' })]
    case 'members':
    case 'releases':
    case 'classification':
    case 'labels':
      return []
  }
  throw new Error(`unmocked read: ${path}`)
}

let address = ''

function Address() {
  const { pathname, search } = useLocation()
  useEffect(() => {
    address = `${pathname}${search}`
  }, [pathname, search])
  return null
}

const queryOf = () => new URLSearchParams(address.split('?')[1] ?? '')

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(route: string = BOARD_PATH, overrides: Partial<World> = {}) {
  world = {
    keys: MEMBER_KEYS,
    stacks: [WEB, API_STACK],
    cards: CARDS,
    web: webProof(),
    down: null,
    hung: null,
    ...overrides,
  }
  address = route
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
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

function writes() {
  return vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/runs') return aRun({ id: 'r1' })
    if (path === '/boards/b1/cards/PRJ-9/move') return aCardMoveResult()
    if (path === '/issues/PRJ-9/block') return anIssue({ key: 'PRJ-9' })
    if (path === '/issues/PRJ-1/comments') return anIssueComment({ id: 'c2', body: 'Looks right.' })
    throw new Error(`unmocked write: ${path}`)
  }) as never)
}

const cellOf = (key: string) =>
  CARDS.find((row) => row.key === key)!.columnId === 'col-done' ? 'In release' : 'Ready'
const card = (key: string) => screen.getByTestId(`ProjectBoard.Lane.none.Cell.${cellOf(key)}.Card.${key}`)
const queryCard = (key: string) =>
  screen.queryByTestId(`ProjectBoard.Lane.none.Cell.${cellOf(key)}.Card.${key}`)
const shown = () => CARDS.filter((row) => queryCard(row.key)).map((row) => row.key)
const markOf = (key: string) => within(card(key)).queryByTestId('Board.Card.Proof')
const titleOf = (key: string) =>
  within(card(key)).getByRole('link', { name: CARDS.find((row) => row.key === key)!.title })

/** The board with its cards and both releases' results in. */
async function arrived() {
  await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)
  await waitFor(() => expect(markOf('PRJ-1')).not.toBeNull(), ARRIVES)
  await waitFor(() => expect(screen.getByTestId('Board.Chip.Failing')).toHaveTextContent('1'), ARRIVES)
}

async function chooseStack(user: ReturnType<typeof userEvent.setup>, name: string) {
  await user.selectOptions(screen.getByRole('combobox', { name: 'Stack' }), name)
}

const drawer = () => screen.findByRole('dialog', undefined, ARRIVES)

const figureOf = (column: 'Ready' | 'In release') => screen.queryByTestId(`ProjectBoard.Column.${column}.Health`)

beforeEach(() => {
  localStorage.clear()
})

describe('the sprint on the Board', () => {
  it('AC8: the building board shows its columns and cards, and the picker limits them to one stack with its release', async () => {
    const user = open()
    await arrived()

    expect(screen.getByRole('heading', { level: 1, name: 'Board' })).toBeInTheDocument()
    expect(shown()).toEqual(['PRJ-1', 'PRJ-2', 'PRJ-3', 'PRJ-4', 'PRJ-5', 'PRJ-9'])
    expect(screen.queryByTestId('Board.Sprint')).toBeNull()

    await chooseStack(user, 'Web')

    const sprint = await screen.findByTestId('Board.Sprint')
    expect(sprint).toHaveTextContent('Web 2.4')
    expect(sprint).toHaveTextContent('Target 2027-01-15')
    expect(sprint).toHaveTextContent('1 passed · 1 failed · 0 blocked or skipped · 2 not run')
    expect(queryCard('PRJ-4')).toBeNull()
    expect(queryCard('PRJ-9')).toBeNull()
    expect(card('PRJ-1')).toBeInTheDocument()
    expect(queryOf().get('stack')).toBe('st1')

    await chooseStack(user, 'API')

    await waitFor(() => expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('API 3.1'))
    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('No target date')
    expect(queryCard('PRJ-1')).toBeNull()
    expect(card('PRJ-5')).toBeInTheDocument()
  })

  it('AC8: a project with one stack is on it, with no picker', async () => {
    open(BOARD_PATH, { stacks: [WEB] })
    await screen.findByTestId('Board.Sprint', undefined, ARRIVES)

    expect(screen.queryByRole('combobox', { name: 'Stack' })).toBeNull()
    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('Web 2.4')
  })

  it('AC9: each story card says where its tests stand, and a card in no release says nothing', async () => {
    open()
    await arrived()
    await waitFor(() => expect(markOf('PRJ-4')).not.toBeNull())

    expect(markOf('PRJ-1')).toHaveTextContent('2 to test · Ready to test')
    expect(markOf('PRJ-2')).toHaveTextContent('1 failing')
    expect(markOf('PRJ-3')).toHaveTextContent('No test case')
    expect(markOf('PRJ-4')).toHaveTextContent('Proven')
    expect(markOf('PRJ-5')).toHaveTextContent(/^1 to test$/)
    expect(markOf('PRJ-9')).toBeNull()
  })

  it('AC10: the five chips count, narrow the board and are held in the address', async () => {
    const user = open()
    await arrived()

    expect(
      within(screen.getByRole('group', { name: 'Show cards' }))
        .getAllByRole('button')
        .map((button) => button.textContent),
    ).toEqual(['Mine 2', 'Ready to test 1', 'Failing 1', 'Blocked 1', 'No test case 1'])

    const narrowed = async (name: RegExp, show: string, keys: string[]) => {
      await user.click(screen.getByRole('button', { name }))
      expect(screen.getByRole('button', { name })).toHaveAttribute('aria-pressed', 'true')
      await waitFor(() => expect(queryOf().get('show')).toBe(show))
      expect(shown()).toEqual(keys)
    }
    await narrowed(/^Mine/, 'mine', ['PRJ-1', 'PRJ-4'])
    await narrowed(/^Ready to test/, 'to-test', ['PRJ-1'])
    await narrowed(/^Failing/, 'failing', ['PRJ-2'])
    await narrowed(/^Blocked/, 'blocked', ['PRJ-2'])
    await narrowed(/^No test case/, 'no-case', ['PRJ-3'])

    await user.click(screen.getByRole('button', { name: /^No test case/ }))
    await waitFor(() => expect(queryOf().has('show')).toBe(false))
    expect(card('PRJ-9')).toBeInTheDocument()
  })

  it('AC10: an address with a chip and a stack opens that way, and a chip nothing matches can be cleared', async () => {
    const user = open(`${BOARD_PATH}?stack=st2&show=failing`)
    const note = await screen.findByTestId('Board.Chip.Empty', undefined, ARRIVES)

    expect(note).toHaveTextContent('No card on this board matches “Failing”.')
    expect(screen.getByTestId('Board.Chip.Mine')).toHaveTextContent('1')
    expect(queryCard('PRJ-2')).toBeNull()

    await user.click(screen.getByRole('button', { name: 'Show every card' }))

    await waitFor(() => expect(card('PRJ-4')).toBeInTheDocument())
    expect(queryOf().get('stack')).toBe('st2')
    expect(queryOf().has('show')).toBe(false)
  })

  it('AC10: clearing the board’s own filters keeps the stack and the chip', async () => {
    const user = open(`${BOARD_PATH}?stack=st1&show=blocked&assigneeId=u1`)
    await screen.findByTestId('Board.Sprint', undefined, ARRIVES)

    await user.click(await screen.findByRole('button', { name: /^Clear/ }, ARRIVES))

    await waitFor(() => expect(queryOf().has('assigneeId')).toBe(false))
    expect(queryOf().get('stack')).toBe('st1')
    expect(queryOf().get('show')).toBe('blocked')
  })
})

describe('a column’s figure on the Board', () => {
  it('is what the release proof says of its stories, as the strip does, whatever the cards were served', async () => {
    open(`${BOARD_PATH}?stack=st1`, { cards: SERVED_ELSEWHERE })
    await arrived()

    const figure = figureOf('In release')!
    expect(figure).toHaveTextContent('1/4 passing')
    expect(figure).toHaveAttribute(
      'title',
      "Test cases of this column's stories, by their results for the open release. A case linked to two stories here is counted twice.",
    )
    const strip = screen.getByTestId('Board.Sprint')
    expect(strip).toHaveTextContent('1 passed · 1 failed · 0 blocked or skipped · 2 not run')
    expect(within(figure).getByRole('img')).toHaveAccessibleName('1 passed, 1 failed, 2 untested of 4')
    expect(within(strip).getByRole('img')).toHaveAccessibleName('1 passed, 1 failed, 2 untested of 4')
  })

  it('names a blocked or skipped case as the strip does', async () => {
    open(`${BOARD_PATH}?stack=st1`, {
      cards: SERVED_ELSEWHERE,
      web: webProof({
        cases: [
          caseRow(1, 'A saved card pays', { outcome: 'PASSED' }),
          caseRow(2, 'An expired card is refused', { outcome: 'BLOCKED_OR_SKIPPED' }),
        ],
      }),
    })
    await arrived()

    expect(figureOf('In release')).toHaveTextContent('1 blocked or skipped')
  })

  it('adds nothing for a card that is in no open release', async () => {
    open(BOARD_PATH, { cards: SERVED_ELSEWHERE })
    await arrived()

    await waitFor(() => expect(figureOf('In release')).toHaveTextContent('2/5 passing'))
    expect(figureOf('Ready')).toHaveTextContent('0/1 run')
  })

  it('is absent from a column none of whose cards is in an open release', async () => {
    open(BOARD_PATH, { stacks: [WEB], cards: SERVED_ELSEWHERE })
    await arrived()

    expect(figureOf('In release')).toHaveTextContent('1/4 passing')
    expect(figureOf('Ready')).toBeNull()
  })

  it('is absent everywhere when no release is open', async () => {
    open(BOARD_PATH, { stacks: [{ ...WEB, openRelease: null }], cards: SERVED_ELSEWHERE })
    await screen.findByText('Web has no open release.', undefined, ARRIVES)
    await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)

    expect(figureOf('In release')).toBeNull()
    expect(figureOf('Ready')).toBeNull()
  })

  it('is absent while the proof is being read, with no older figure in its place', async () => {
    open(`${BOARD_PATH}?stack=st1`, { cards: SERVED_ELSEWHERE, hung: /\/proof$/ })
    await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)

    expect(figureOf('In release')).toBeNull()
    expect(figureOf('Ready')).toBeNull()
  })

  it('is absent when one release’s proof did not read, rather than a sum of the others', async () => {
    drivingAFailedRead()
    open(BOARD_PATH, { cards: SERVED_ELSEWHERE, down: /\/releases\/rel1\/proof$/ })
    await screen.findByTestId('Board.Sprint.Region.Error', undefined, ARRIVES)
    await waitFor(() => expect(markOf('PRJ-4')).not.toBeNull(), ARRIVES)

    expect(figureOf('In release')).toBeNull()
    expect(figureOf('Ready')).toBeNull()
  })
})

describe('the story drawer', () => {
  it('AC11: opening a card shows its cases, details and activity without leaving the board, and closing returns to it', async () => {
    const post = writes()
    const user = open(`${BOARD_PATH}?stack=st1`)
    await arrived()

    await user.click(titleOf('PRJ-1'))

    const sheet = await drawer()
    expect(address.split('?')[0]).toBe(BOARD_PATH)
    expect(queryOf().get('issue')).toBe('PRJ-1')
    expect(queryOf().get('stack')).toBe('st1')
    expect(within(sheet).getByRole('heading', { name: /Pay with a saved card/ })).toBeInTheDocument()
    expect(sheet).toHaveTextContent('Done')
    expect(sheet).toHaveTextContent('Web 2.4 · Nora')

    const tests = await within(sheet).findByRole('tab', { name: 'Tests (3)' })
    expect(tests).toHaveAttribute('aria-selected', 'true')
    expect(within(sheet).getByTestId('StoryDrawer.Proof')).toHaveTextContent('To test')
    expect(within(sheet).getByTestId('StoryDrawer.Proof')).toHaveTextContent('1 of 3 cases passed on Web 2.4.')
    const rows = within(sheet).getAllByTestId('StoryDrawer.Case')
    expect(rows).toHaveLength(3)
    expect(rows[0]).toHaveTextContent('TC-1')
    expect(rows[0]).toHaveTextContent('A saved card pays')
    expect(rows[0]).toHaveTextContent('Passed · by Milo')
    expect(rows[0]).toHaveTextContent('build 812')
    expect(rows[1]).toHaveTextContent('Not run')
    expect(within(sheet).getByRole('link', { name: /Open the issue/ })).toHaveAttribute('href', '/issues/PRJ-1')

    await user.click(within(sheet).getByRole('tab', { name: 'Details' }))
    expect(await within(sheet).findByText('A shopper pays with the card they kept.', undefined, ARRIVES)).toBeVisible()
    expect(sheet).toHaveTextContent('No acceptance criteria.')

    await user.click(within(sheet).getByRole('tab', { name: 'Activity (1)' }))
    expect(await within(sheet).findByText('The provider sandbox is back.', undefined, ARRIVES)).toBeVisible()
    await user.type(within(sheet).getByRole('textbox', { name: 'Write a comment' }), 'Looks right.')
    await user.click(within(sheet).getByRole('button', { name: 'Comment' }))
    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/issues/PRJ-1/comments', expect.objectContaining({ body: 'Looks right.' }), expect.anything()),
    )

    await user.click(within(sheet).getByRole('button', { name: 'Close' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(address).toBe(`${BOARD_PATH}?stack=st1`)
    await waitFor(() => expect(titleOf('PRJ-1')).toHaveFocus())
  })

  it('AC11: the address restores the drawer, and Escape closes it', async () => {
    const user = open(`${BOARD_PATH}?show=mine&issue=PRJ-1`)

    const sheet = await drawer()
    await within(sheet).findByRole('tab', { name: 'Tests (3)' })
    await user.keyboard('{Escape}')

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(address).toBe(`${BOARD_PATH}?show=mine`)
  })

  it('AC11: a story that is not on the board says so and offers the issue page', async () => {
    open(`${BOARD_PATH}?issue=PRJ-404`)

    const sheet = await drawer()

    expect(await within(sheet).findByTestId('StoryDrawer.NotHere', undefined, ARRIVES)).toHaveTextContent(
      'PRJ-404 is not on this board.',
    )
    expect(within(sheet).getByRole('link', { name: /Open the issue/ })).toHaveAttribute('href', '/issues/PRJ-404')
  })

  it('AC11: a card in no release lists its linked cases and offers no run', async () => {
    const user = open()
    await arrived()

    await user.click(titleOf('PRJ-9'))
    const sheet = await drawer()

    expect(await within(sheet).findByText('Logs stay quiet', undefined, ARRIVES)).toBeInTheDocument()
    expect(within(sheet).getByTestId('StoryDrawer.Proof')).toHaveTextContent('No open release counts this issue')
    expect(within(sheet).queryByTestId('StoryDrawer.RunButton')).toBeNull()
    expect(sheet).toHaveTextContent('No release · Unassigned')
  })
})

describe('running tests from the drawer', () => {
  const backTo = `${BOARD_PATH}?issue=PRJ-1`

  it('J2 AC12: open a card, run the cases to test, and come back to the drawer', async () => {
    const post = writes()
    const user = open()
    await arrived()

    await user.click(titleOf('PRJ-1'))
    const sheet = await drawer()
    await user.click(await within(sheet).findByRole('button', { name: 'Run the 2 to test' }, ARRIVES))

    await waitFor(() =>
      expect(address).toBe(runnerAddress({ projectId: 'p1', runId: 'r1', executionId: 'ex2', from: backTo })),
    )
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      { name: '2.4 · PRJ-1', releaseVersion: '2.4', releaseStack: 'Web', caseIds: ['c2', 'c3'] },
      expect.anything(),
    )
    expect(new URLSearchParams(address.split('?')[1]).get('from')).toBe(backTo)
  })

  it('J2 AC12: an unfinished run is continued, with no new one made', async () => {
    const post = writes()
    const user = open(backTo, { web: webProof({ openRun: { runId: 'r1', runKey: 'TR-1' } }) })

    const sheet = await drawer()
    await user.click(await within(sheet).findByRole('button', { name: 'Continue' }, ARRIVES))

    await waitFor(() =>
      expect(address).toBe(runnerAddress({ projectId: 'p1', runId: 'r1', executionId: 'ex2', from: backTo })),
    )
    expect(post).not.toHaveBeenCalled()
  })

  it('J2 AC12: one case is run again on its own', async () => {
    const post = writes()
    const user = open(backTo)

    const sheet = await drawer()
    await user.click(await within(sheet).findByRole('button', { name: 'Run again: TC-1' }, ARRIVES))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/projects/p1/runs', expect.objectContaining({ caseIds: ['c1'] }), expect.anything()),
    )
  })

  it('AC12: a run the approval gate refuses says why and can be run anyway', async () => {
    drivingAFailedWrite()
    const post = vi
      .spyOn(api, 'post')
      .mockRejectedValueOnce(new ApiError(409, 'TC-2 is not approved.'))
      .mockResolvedValue(aRun({ id: 'r1' }) as never)
    const user = open(backTo)

    const sheet = await drawer()
    await user.click(await within(sheet).findByRole('button', { name: 'Run the 2 to test' }, ARRIVES))
    const refused = await within(sheet).findByTestId('StoryDrawer.RunRefused')
    expect(refused).toHaveTextContent(/approved/)
    await user.click(within(refused).getByRole('button', { name: 'Run anyway' }))

    await waitFor(() =>
      expect(post).toHaveBeenLastCalledWith(
        '/projects/p1/runs',
        expect.objectContaining({ overrideApprovalGate: true }),
        expect.anything(),
      ),
    )
    await waitFor(() => expect(address).toContain('/runs/r1/executions/ex2'))
  })

  it('J2 AC12: a reader who may not run tests sees the button disabled and why', async () => {
    open(backTo, { keys: MEMBER_KEYS.filter((key) => key !== 'result:submit') })

    const sheet = await drawer()
    const run = await within(sheet).findByRole('button', { name: 'Run the 2 to test' }, ARRIVES)
    const reason = await within(sheet).findByTestId('StoryDrawer.RunReason')

    expect(run).toBeDisabled()
    expect(reason.textContent).not.toBe('')
    expect(run).toHaveAttribute('title', reason.textContent)
    expect(within(sheet).getByRole('button', { name: 'Run again: TC-1' })).toBeDisabled()
  })
})

describe('the board keeps working as it did', () => {
  it('AC13: a card is moved and blocked from its menu', async () => {
    const post = writes()
    const user = open()
    await arrived()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-9' }))
    await user.click(await screen.findByRole('menuitem', { name: /In release — Web 2\.4/ }))
    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/boards/b1/cards/PRJ-9/move',
        { toColumnId: 'col-done', stackId: 'st1' },
        expect.anything(),
      ),
    )

    await waitFor(() => expect(screen.queryByRole('menu')).toBeNull())
    await user.click(screen.getByRole('button', { name: 'Move PRJ-9' }))
    await user.click(await screen.findByRole('menuitem', { name: 'Block…' }))
    await user.type(await screen.findByTestId('BlockDialog.ReasonInput'), 'No log access')
    await user.click(screen.getByTestId('BlockDialog.ConfirmButton'))
    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/issues/PRJ-9/block', { reason: 'No log access' }, expect.anything()),
    )
  })

  it('AC13: the refinement board has no sprint, mark or drawer, and its cards open the issue page', async () => {
    open(`${BOARD_PATH}?board=b2&issue=PRJ-1`)
    await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)

    await waitFor(() => expect(screen.queryByTestId('Board.Chip.Mine')).toBeNull())
    expect(screen.queryByTestId('Board.Sprint')).toBeNull()
    expect(screen.queryByTestId('Board.Card.Proof')).toBeNull()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(titleOf('PRJ-1')).toHaveAttribute('href', '/issues/PRJ-1')
  })

  it('AC13: an older address for the board lands here with its board and filters', async () => {
    open('/projects/p1/work?view=board&board=b1&assigneeId=u1')
    await screen.findByRole('heading', { level: 1, name: 'Board' }, ARRIVES)

    await waitFor(() => expect(address).toBe(`${BOARD_PATH}?board=b1&assigneeId=u1`))
  })
})

describe('each region on its own', () => {
  it('AC26: results that are still coming leave the board in place, with no mark and no count', async () => {
    open(`${BOARD_PATH}?stack=st1`, { hung: /\/proof$/ })
    await screen.findByTestId('ProjectBoard.Count', undefined, ARRIVES)

    expect(screen.getByTestId('Board.Sprint.Region.Loading')).toBeInTheDocument()
    expect(markOf('PRJ-1')).toBeNull()
    expect(screen.getByTestId('Board.Chip.Failing')).toHaveTextContent(/^Failing\s*$/)
    expect(screen.getByTestId('Board.Chip.Blocked')).toHaveTextContent('1')
  })

  it('AC26: results that fail are said to have failed, never read as nothing to test, and can be retried', async () => {
    drivingAFailedRead()
    const user = open(`${BOARD_PATH}?show=failing`, { down: /\/releases\/rel1\/proof$/ })
    const failed = await screen.findByTestId('Board.Sprint.Region.Error', undefined, ARRIVES)

    expect(markOf('PRJ-1')).toBeNull()
    expect(screen.getByTestId('Board.Chip.Waiting')).toHaveTextContent('“Failing” is not applied')
    expect(card('PRJ-1')).toBeInTheDocument()

    world.down = null
    await user.click(within(failed).getByRole('button', { name: 'Try again' }))

    await waitFor(() => expect(queryCard('PRJ-1')).toBeNull(), ARRIVES)
    expect(card('PRJ-2')).toBeInTheDocument()
  })

  it('AC26: cards that fail leave the sprint strip standing', async () => {
    drivingAFailedRead()
    open(`${BOARD_PATH}?stack=st1`, { down: /\/boards\/b1\/cards$/ })

    expect(await screen.findByTestId('Board.Sprint', undefined, ARRIVES)).toHaveTextContent('Web 2.4')
    expect(await screen.findByTestId('ProjectBoard.Content.Error', undefined, ARRIVES)).toBeInTheDocument()
    expect(screen.getByTestId('Board.Chip.Mine')).toHaveTextContent(/^Mine\s*$/)
  })

  it('AC26: a project with no stack is offered one in place of the sprint', async () => {
    open(BOARD_PATH, { stacks: [] })

    const hint = await screen.findByTestId('Board.Sprint.AddStack', undefined, ARRIVES)

    expect(hint).toBeInTheDocument()
    expect(screen.queryByTestId('Board.Sprint')).toBeNull()
  })

  it('AC26: the drawer’s results fail on their own and linking still works from what was read', async () => {
    drivingAFailedRead()
    const user = open(`${BOARD_PATH}?issue=PRJ-1`, { down: /\/releases\/rel1\/proof$/ })
    const sheet = await drawer()

    const failed = await within(sheet).findByTestId('StoryDrawer.Tests.Error', undefined, ARRIVES)
    expect(within(sheet).queryByText('No test case yet', { exact: false })).toBeNull()
    world.down = null
    await user.click(within(failed).getByRole('button', { name: 'Try again' }))

    expect(await within(sheet).findByRole('tab', { name: 'Tests (3)' }, ARRIVES)).toBeInTheDocument()
  })

  it('AC26: a linked-case read that fails says so and keeps linking off', async () => {
    drivingAFailedRead()
    open(`${BOARD_PATH}?issue=PRJ-1`, { down: /\/issues\/PRJ-1\/test-cases$/ })
    const sheet = await drawer()

    expect(await within(sheet).findByTestId('StoryDrawer.LinkFailed', undefined, ARRIVES)).toBeInTheDocument()
    expect(within(sheet).getByRole('button', { name: 'Link test cases' })).toBeDisabled()
  })

  it('AC26: a chip, a card, the tabs and close are all reached by keyboard', async () => {
    const user = open()
    await arrived()

    screen.getByTestId('Board.Chip.Mine').focus()
    await user.keyboard('{Enter}')
    await waitFor(() => expect(queryOf().get('show')).toBe('mine'))

    titleOf('PRJ-1').focus()
    await user.keyboard('{Enter}')
    const sheet = await drawer()
    expect(sheet).toContainElement(document.activeElement as HTMLElement)

    within(sheet).getByRole('tab', { name: /^Tests/ }).focus()
    await user.keyboard('{ArrowRight}')
    await waitFor(() =>
      expect(within(sheet).getByRole('tab', { name: 'Details' })).toHaveAttribute('aria-selected', 'true'),
    )

    within(sheet).getByRole('button', { name: 'Close' }).focus()
    await user.keyboard('{Enter}')
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    await waitFor(() => expect(titleOf('PRJ-1')).toHaveFocus())
  })
})
