/**
 * Plan 051, task FE5: the focus runner (`docs/specs/2026-12-25-sprint-and-testing-workspace-design.md`
 * `## Experience` S5, J1, J2; AC14–AC16; AC26 for the runner), through the app's own router.
 *
 * Today and the Board are other tasks' screens. Where a journey returns to one, what this file asserts
 * is the address, and the destination's own reads are left pending (`leavingTheRunner`).
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  CaseStatus,
  PermissionKey,
  RunStatus,
  TestExecution,
  TestExecutionSummary,
} from '../../api/types'
import type { ExecutionResultInput } from '../../api/queries'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aCase,
  aProject,
  aRun,
  aStepResult,
  aToday,
  aUserRef,
  anAssistStatus,
  anExecution,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.setConfig({ testTimeout: 30_000 })

/** Longer than the first load of a lazy route. */
const ARRIVES = { timeout: 15_000 }

const ME = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })

const status = (id: string, name: string, kind: CaseStatus['kind']): CaseStatus => ({
  id,
  name,
  kind,
  color: '#000000',
  countsAsPass: kind === 'PASSED',
  isFinal: kind !== 'BLOCKED',
})

const STATUSES: CaseStatus[] = [
  status('st-passed', 'Passed', 'PASSED'),
  status('st-failed', 'Failed', 'FAILED'),
  status('st-blocked', 'Blocked', 'BLOCKED'),
  status('st-skipped', 'Skipped', 'SKIPPED'),
]

const EX_1 = '2c000000-0000-4000-8000-000000000011'
const EX_2 = '2c000000-0000-4000-8000-000000000012'
const EX_3 = '2c000000-0000-4000-8000-000000000013'

const RUN_PAGE = '/projects/p1/runs/r1'
const BOARD = '/projects/p1/board?stack=s1&issue=WEB-214'

const address = (executionId: string, from?: string, mode?: string) => {
  const params = new URLSearchParams()
  if (mode) params.set('mode', mode)
  if (from) params.set('from', from)
  const query = params.toString()
  return `${RUN_PAGE}/executions/${executionId}${query ? `?${query}` : ''}`
}

const row = (id: string, caseKey: string, caseTitle: string, result?: CaseStatus): TestExecutionSummary => ({
  id,
  caseId: `case-${caseKey}`,
  caseKey,
  caseTitle,
  caseVersionNo: 1,
  status: result ?? null,
  assignee: null,
  executedBy: result ? ME : null,
  executedAt: result ? '2027-01-20T09:12:00Z' : null,
  durationMs: null,
  defects: [],
  quarantined: false,
})

interface World {
  rows: TestExecutionSummary[]
  runStatus: RunStatus
  permissions: PermissionKey[]
  detail: Partial<TestExecution>
  objective: string | null
  /** Paths that answer with an error until the test removes them. */
  failing: RegExp[]
  /** Paths that never answer. */
  hanging: RegExp[]
  leaving: boolean
}

let world: World
let sent: { executionId: string; body: ExecutionResultInput }[]

const executionOf = (id: string): TestExecution => {
  /* A run listing no cases still answers the case the address names. */
  const summary = world.rows.length === 0
    ? row(id, 'TC-2', 'A declined card leaves the basket intact')
    : world.rows.find((each) => each.id === id)
  if (!summary) throw new ApiError(404, 'Not Found')
  return anExecution({ ...world.detail, ...summary })
}

function read(path: string): unknown {
  const bare = new URL(path, 'http://tcms.test').pathname
  if (world.failing.some((pattern) => pattern.test(bare))) throw new ApiError(500, 'The server failed.')
  if (world.hanging.some((pattern) => pattern.test(bare))) return new Promise(() => {})

  if (bare === '/me/permissions') return heldPermissions(world.permissions, {}, 'p1')
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/home/today') return aToday()
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/projects/p1/statuses') return STATUSES
  if (bare === '/projects/p1/members') return [ME]
  if (bare === '/me/tracker-identities') return []
  if (bare === RUN_PAGE) {
    return {
      ...aRun({ id: 'r1', name: 'Declined card keeps the basket', status: world.runStatus, buildNumber: '2.4.0-rc.3' }),
      executions: world.rows,
    }
  }
  const execution = /^\/projects\/p1\/runs\/r1\/executions\/([^/]+)$/.exec(bare)?.[1]
  if (execution) return executionOf(execution)
  const testCase = /^\/projects\/p1\/cases\/([^/]+)$/.exec(bare)?.[1]
  if (testCase) return aCase({ id: testCase, objective: world.objective, estimatedDurationSec: 360 })
  if (world.leaving) return new Promise(() => {})
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    rows: [
      row(EX_1, 'TC-1', 'A card declined for funds names the reason', STATUSES[0]),
      row(EX_2, 'TC-2', 'A declined card leaves the basket intact'),
      row(EX_3, 'TC-3', 'A declined wallet returns to payment'),
    ],
    runStatus: 'IN_PROGRESS',
    permissions: MEMBER_KEYS,
    detail: {},
    objective: 'A failed payment must not cost the shopper their basket.',
    failing: [],
    hanging: [],
    leaving: false,
    ...overrides,
  }
  sent = []
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  vi.spyOn(api, 'patch').mockImplementation((async (path: string, body: ExecutionResultInput) => {
    const id = /^\/projects\/p1\/runs\/r1\/executions\/([^/]+)$/.exec(path)?.[1]
    if (!id) throw new Error(`unmocked write: ${path}`)
    sent.push({ executionId: id, body })
    const result = STATUSES.find((each) => each.id === body.statusId) ?? null
    world.rows = world.rows.map((each) =>
      each.id === id ? { ...each, status: result, executedBy: ME, executedAt: '2027-01-20T09:30:00Z' } : each,
    )
    return executionOf(id)
  }) as never)
}

const leavingTheRunner = () => {
  world.leaving = true
}

const STEPS = [
  aStepResult({ stepId: 's1', position: 0, action: 'Reach the payment step' }),
  aStepResult({ stepId: 's2', position: 1, action: 'Pay with the declined card', expectedResult: 'It says why' }),
]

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

function open(route: string, client = createTestQueryClient()) {
  const user = userEvent.setup()
  render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={client} route={route} userId={ME.id}>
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

const here = () => screen.getByTestId('Address').textContent

const caseTitled = (name: string) => screen.findByRole('heading', { level: 1, name }, ARRIVES)

const verdict = (name: 'Passed' | 'Failed' | 'Blocked' | 'Skipped') => screen.getByTestId(`Runner.Verdict.${name}`)

/** Waits for the button to be usable: a permission gate draws it disabled first. */
async function ready(name: 'Passed' | 'Failed' | 'Blocked' | 'Skipped' = 'Passed') {
  await waitFor(() => expect(verdict(name)).toBeEnabled(), ARRIVES)
  return verdict(name)
}

const queueRows = () => within(screen.getByTestId('Runner.Queue')).getAllByTestId('Runner.Queue.Row')

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('Runner journeys', () => {
  it('AC14: the case is alone on the screen with its four results, no navigation bar and one way back', async () => {
    serve({ detail: { steps: STEPS } })
    open(address(EX_2, '/', 'focus'))

    await caseTitled('A declined card leaves the basket intact')
    await ready()

    expect(screen.queryByTestId('Nav.Launcher')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Nav.ProjectTabs')).not.toBeInTheDocument()
    expect(screen.getAllByTestId('Runner.Back')).toHaveLength(1)
    expect(screen.getByRole('link', { name: 'Back to Today' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('region', { name: 'Steps' })).toHaveTextContent('Pay with the declined card')
    expect(screen.getByRole('textbox', { name: 'What actually happened' })).toBeInTheDocument()
    const results = within(screen.getByRole('group', { name: 'Record the result' })).getAllByRole('button')
    expect(results.map((button) => button.textContent)).toEqual(['PassedP', 'FailedF', 'BlockedB', 'SkippedS'])
    expect(await screen.findByTestId('Runner.Why')).toHaveTextContent('must not cost the shopper')
    expect(screen.getByText(/2 steps · about 6 min/)).toBeInTheDocument()
    expect(screen.getByTestId('Execution.Evidence.Attach')).toBeInTheDocument()
    expect(screen.getByTestId('Execution.Defects.Add')).toBeInTheDocument()
  })

  it('AC14: focus is the mode an execution address opens in when it names none', async () => {
    serve()
    open(address(EX_2))

    await caseTitled('A declined card leaves the basket intact')

    expect(screen.getByTestId('Runner.ModeSwitch.focus')).toHaveAttribute('aria-pressed', 'true')
    expect(screen.queryByTestId('Nav.Launcher')).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to the run' })).toHaveAttribute('href', RUN_PAGE)
  })

  it('J1: each result opens the next case without one, and the last returns to where the run was started', async () => {
    serve()
    const user = open(address(EX_2, '/', 'focus'))
    await caseTitled('A declined card leaves the basket intact')

    await user.click(await ready())

    await caseTitled('A declined wallet returns to payment')
    expect(here()).toBe(address(EX_3, '/'))
    expect(screen.getByTestId('Runner.Position')).toHaveTextContent('Case 3 of 3')
    expect(screen.getByTestId('Runner.Next')).toHaveTextContent('Last one. Recording it takes you back to Today.')

    leavingTheRunner()
    await user.click(await ready())

    await waitFor(() => expect(here()).toBe('/'), ARRIVES)
    expect(sent.map((write) => [write.executionId, write.body.statusId])).toEqual([
      [EX_2, 'st-passed'],
      [EX_3, 'st-passed'],
    ])
  })

  it('J2: a run started on the Board returns to the same Board after the last case', async () => {
    serve({ rows: [row(EX_2, 'TC-2', 'A declined card leaves the basket intact')] })
    const user = open(address(EX_2, BOARD))
    await caseTitled('A declined card leaves the basket intact')
    expect(screen.getByRole('link', { name: 'Back to Board' })).toHaveAttribute('href', BOARD)

    leavingTheRunner()
    await user.click(await ready('Skipped'))

    await waitFor(() => expect(here()).toBe(BOARD), ARRIVES)
    expect(sent).toHaveLength(1)
  })

  it('AC15: after the last case in the list it goes back for an earlier one still without a result', async () => {
    serve()
    const user = open(address(EX_3, '/'))
    await caseTitled('A declined wallet returns to payment')

    await user.click(await ready())

    await caseTitled('A declined card leaves the basket intact')
    expect(here()).toBe(address(EX_2, '/'))
  })

  it('AC15: with no `from`, the last result returns to the run page, which shows the new results', async () => {
    serve({ rows: [row(EX_2, 'TC-2', 'A declined card leaves the basket intact')] })
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    leavingTheRunner()
    await user.click(await ready())

    await waitFor(() => expect(here()).toBe(RUN_PAGE), ARRIVES)
    const table = await screen.findByRole('table', {}, ARRIVES)
    expect(table).toHaveTextContent('Passed')
  })

  it('AC15: a recorded result makes what was already read read again where the tester returns', async () => {
    serve()
    const client = createTestQueryClient()
    client.setQueryData(['today'], { items: [] })
    const user = open(address(EX_2, '/'), client)
    await caseTitled('A declined card leaves the basket intact')

    await user.click(await ready())

    await waitFor(() => expect(client.getQueryState(['today'])?.isInvalidated).toBe(true), ARRIVES)
  })

  it('AC15: a `from` outside this app is not followed', async () => {
    serve({ rows: [row(EX_2, 'TC-2', 'A declined card leaves the basket intact')] })
    const user = open(address(EX_2, '//evil.example/steal'))
    await caseTitled('A declined card leaves the basket intact')
    expect(screen.getByRole('link', { name: 'Back to the run' })).toHaveAttribute('href', RUN_PAGE)

    leavingTheRunner()
    await user.click(await ready())

    await waitFor(() => expect(here()).toBe(RUN_PAGE), ARRIVES)
  })

  it('AC16: the position and This run list the run’s cases with their results', async () => {
    serve()
    open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    expect(await screen.findByTestId('Runner.Position')).toHaveTextContent('Case 2 of 3')
    expect(screen.getByRole('img', { name: 'Case 1 passed, case 2 in progress, case 3 not run' })).toBeInTheDocument()
    const rows = queueRows()
    expect(rows.map((each) => each.getAttribute('href'))).toEqual([address(EX_1), address(EX_2), address(EX_3)])
    expect(rows[0]).toHaveTextContent(/TC-1.*Passed 2027-01-20.*by you/)
    expect(rows[1]).toHaveTextContent('In progress')
    expect(rows[1]).toHaveAttribute('aria-current', 'page')
    expect(rows[2]).toHaveTextContent('Not run yet')
    expect(screen.getByTestId('Runner.Next')).toHaveTextContent('Next: TC-3 A declined wallet returns to payment')
  })

  it('AC16: This run is behind the position line on a phone, and the toggle says whether it is open', async () => {
    serve()
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    const toggle = screen.getByTestId('Runner.Queue.Toggle')
    expect(toggle).toHaveAttribute('aria-expanded', 'false')

    await user.click(toggle)

    expect(toggle).toHaveAttribute('aria-expanded', 'true')
    await user.click(toggle)
    expect(toggle).toHaveAttribute('aria-expanded', 'false')
  })

  it.each([
    ['p', 'st-passed'],
    ['s', 'st-skipped'],
  ])('AC16: `%s` records from the keyboard and opens the next case', async (key, statusId) => {
    serve()
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await ready()

    await user.keyboard(key)

    await caseTitled('A declined wallet returns to payment')
    expect(sent[0].body.statusId).toBe(statusId)
    await waitFor(() =>
      expect(screen.getByTestId('Announcer')).toHaveTextContent('for TC-2. Case 3 of 3.'),
    )
  })

  it('AC16: `j`, `k`, a step’s number key, `n` and `?` work as they did', async () => {
    serve({ detail: { steps: STEPS } })
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await ready()

    await user.keyboard('j')
    await caseTitled('A declined wallet returns to payment')
    await ready()
    await user.keyboard('k')
    await caseTitled('A declined card leaves the basket intact')
    await ready()

    await user.keyboard('n')
    expect(screen.getByTestId('Execution.CommentField')).toHaveFocus()
    await user.keyboard('{Escape}')
    await user.keyboard('1')
    expect(await screen.findByTestId('Execution.Step.1.Verdict')).toHaveTextContent('Passed')

    await user.keyboard('?')
    expect(await screen.findByTestId('Execution.Shortcuts.Overlay')).toBeInTheDocument()
  })

  it('AC14: a first Failed asks for a description where the caret lands, then records it and moves on', async () => {
    serve()
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    await user.click(await ready('Failed'))

    const description = screen.getByTestId('Execution.Failure.Description')
    expect(description).toHaveFocus()
    expect(verdict('Failed')).toBeDisabled()
    expect(sent).toHaveLength(0)

    await user.keyboard('The basket emptied.')
    await user.click(verdict('Failed'))

    await caseTitled('A declined wallet returns to payment')
    expect(sent[0].body).toMatchObject({ statusId: 'st-failed', comment: 'The basket emptied.' })
  })

  it('AC14: a failure with steps records the description on the step it happened at', async () => {
    serve({ detail: { steps: STEPS } })
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await ready()

    await user.keyboard('1')
    await user.keyboard('f')
    const description = screen.getByRole('textbox', { name: /what went wrong at step 2/i })
    expect(description).toHaveFocus()
    await user.keyboard('No reason shown')
    await user.keyboard('{Escape}')
    await user.keyboard('f')

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body.stepResults).toEqual([
      { stepId: 's1', statusId: 'st-passed', comment: null },
      { stepId: 's2', statusId: 'st-failed', comment: 'No reason shown' },
    ])
  })

  it('AC14: Blocked opens its checklist, and confirming it records the reason and moves on', async () => {
    serve({
      detail: {
        preconditions: [{ id: 'c1', position: 0, title: 'A signed-in shopper', body: [], inline: true, inherited: false, declineCount: 0 }],
      },
    })
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await user.click(screen.getByRole('checkbox', { name: 'A signed-in shopper' }))

    await user.click(await ready('Blocked'))
    const dialog = await screen.findByRole('dialog')
    expect(sent).toHaveLength(0)
    await user.click(within(dialog).getByTestId('Execution.BlockedDialog.Confirm'))

    await caseTitled('A declined wallet returns to payment')
    expect(sent[0].body).toMatchObject({ statusId: 'st-blocked' })
    expect(sent[0].body.comment).toContain('A signed-in shopper')
  })

  it('AC16: unsaved work refuses a move by key, by This run and by Next, and says why', async () => {
    serve()
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await ready()
    await user.type(screen.getByTestId('Execution.CommentField'), 'staging was down')
    await user.keyboard('{Escape}')

    await user.keyboard('j')
    expect(screen.getByTestId('Runner.MoveRefused')).toHaveTextContent('Record or clear this result first')
    await user.click(queueRows()[0])
    await user.click(within(screen.getByTestId('Runner.Next')).getByRole('link'))

    expect(here()).toBe(address(EX_2))
    expect(screen.getByTestId('Execution.CommentField')).toHaveValue('staging was down')
  })

  it('AC16: with nothing marked, a row of This run opens that case and keeps `from`', async () => {
    serve()
    const user = open(address(EX_2, BOARD))
    await caseTitled('A declined card leaves the basket intact')
    await screen.findByTestId('Runner.Queue')

    await user.click(queueRows()[0])

    await caseTitled('A card declined for funds names the reason')
    expect(here()).toBe(address(EX_1, BOARD))
    expect(screen.getByTestId('Execution.AlreadyRecorded')).toHaveTextContent('Passed')
  })

  it('AC16: split brings the bar back with the marks kept, and focus takes it away again', async () => {
    serve()
    const user = open(address(EX_2, BOARD))
    await caseTitled('A declined card leaves the basket intact')
    await user.type(screen.getByTestId('Execution.CommentField'), 'half written')

    await user.click(screen.getByTestId('Runner.ModeSwitch.split'))

    expect(await screen.findByTestId('Execution.Queue')).toBeInTheDocument()
    expect(screen.getByTestId('Nav.Launcher')).toBeInTheDocument()
    expect(screen.getByTestId('Execution.CommentField')).toHaveValue('half written')
    expect(here()).toBe(address(EX_2, BOARD, 'split').replace(/\?mode=split&(.*)$/, '?$1&mode=split'))

    await user.click(screen.getByTestId('Execution.Mode.focus'))

    expect(screen.queryByTestId('Nav.Launcher')).not.toBeInTheDocument()
    expect(screen.getByTestId('Execution.CommentField')).toHaveValue('half written')
  })

  it('AC16: grid stays on the mode switch and keeps `from` on its links', async () => {
    serve()
    const user = open(address(EX_2, BOARD))
    await caseTitled('A declined card leaves the basket intact')

    await user.click(screen.getByTestId('Runner.ModeSwitch.grid'))

    const links = await screen.findAllByTestId('Execution.Grid.Row.Link')
    expect(links[0]).toHaveAttribute('href', address(EX_1, BOARD, 'grid'))
    expect(screen.getByTestId('Nav.Launcher')).toBeInTheDocument()
  })

  it('AC26: every control of the runner is reached by keyboard alone, and Enter records', async () => {
    serve()
    const user = open(address(EX_2, '/'))
    await caseTitled('A declined card leaves the basket intact')
    await ready()
    await screen.findByTestId('Runner.Queue')
    const wanted = [
      screen.getByTestId('Runner.Back'),
      screen.getByTestId('Execution.CommentField'),
      verdict('Passed'),
      verdict('Failed'),
      verdict('Blocked'),
      verdict('Skipped'),
      within(screen.getByTestId('Runner.Next')).getByRole('link'),
      ...queueRows(),
    ]
    const reached = new Set<Element>()
    for (let step = 0; step < 40; step += 1) {
      await user.tab()
      if (document.activeElement) reached.add(document.activeElement)
    }
    expect(wanted.filter((control) => !reached.has(control))).toEqual([])

    verdict('Passed').focus()
    await user.keyboard('{Enter}')
    await caseTitled('A declined wallet returns to payment')
  })

  it('AC26: while the case and the run load, each region shows a skeleton and the way back is there', async () => {
    serve({ hanging: [/\/executions\//, /\/runs\/r1$/] })
    open(address(EX_2, '/'))

    expect(await screen.findByTestId('Execution.Content.Loading', {}, ARRIVES)).toBeInTheDocument()
    expect(screen.getByTestId('Runner.Queue.Loading')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to Today' })).toBeInTheDocument()
  })

  it('AC26: a case that fails to load says so with a retry, and This run still reads', async () => {
    drivingAFailedRead()
    serve({ failing: [/\/executions\//] })
    const user = open(address(EX_2, '/'))

    expect(await screen.findByTestId('Execution.Content.Error', {}, ARRIVES)).toBeInTheDocument()
    expect(await screen.findByTestId('Runner.Queue')).toBeInTheDocument()
    expect(screen.getByTestId('Runner.Back')).toBeInTheDocument()

    world.failing = []
    await user.click(screen.getByTestId('Execution.Content.Retry'))

    await caseTitled('A declined card leaves the basket intact')
  })

  it('AC26: a run that fails to load says so with a retry, and the case still reads', async () => {
    drivingAFailedRead()
    serve({ failing: [/\/runs\/r1$/] })
    const user = open(address(EX_2))

    await caseTitled('A declined card leaves the basket intact')
    expect(await screen.findByTestId('Runner.Queue.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('Runner.Position')).not.toBeInTheDocument()

    world.failing = []
    await user.click(screen.getByTestId('Runner.Queue.Retry'))

    expect(await screen.findByTestId('Runner.Position')).toHaveTextContent('Case 2 of 3')
  })

  it.each([
    ['the results', /\/statuses$/, 'Runner.Results'],
    ['why the case exists', /\/cases\//, 'Runner.Why'],
  ])('AC26: %s fails on its own, with a retry', async (_, failing, region) => {
    drivingAFailedRead()
    serve({ failing: [failing] })
    const user = open(address(EX_2))

    await caseTitled('A declined card leaves the basket intact')
    expect(await screen.findByTestId(`${region}.Error`)).toBeInTheDocument()

    world.failing = []
    await user.click(screen.getByTestId(`${region}.Retry`))

    await waitFor(() => expect(screen.queryByTestId(`${region}.Error`)).not.toBeInTheDocument())
  })

  it('AC26: a case with no steps and no stated reason says so and shows no empty line for why', async () => {
    serve({ objective: null })
    open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    expect(screen.getByTestId('Execution.Steps')).toHaveTextContent('has no steps')
    await waitFor(() => expect(screen.queryByTestId('Runner.Why.Loading')).not.toBeInTheDocument())
    expect(screen.queryByTestId('Runner.Why')).not.toBeInTheDocument()
  })

  it('AC26: a run with no cases says so in This run, with no position', async () => {
    serve({ rows: [] })
    open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    expect(await screen.findByTestId('Runner.Queue.Empty')).toHaveTextContent('No cases in this run')
    expect(screen.queryByTestId('Runner.Position')).not.toBeInTheDocument()
  })

  it('AC14: on a run that has ended the results are off and the reason is on screen', async () => {
    serve({ runStatus: 'COMPLETED' })
    open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    expect(await screen.findByTestId('Execution.RunClosed')).toBeInTheDocument()
    expect(verdict('Passed')).toBeDisabled()
  })

  it('AC14: a person who may not record results sees the four off', async () => {
    serve({ permissions: ['project:read'] })
    open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')

    await waitFor(() => expect(verdict('Passed')).toHaveAttribute('title'))
    expect(verdict('Passed')).toBeDisabled()
  })

  const DESCRIPTION = 'The basket emptied.'

  async function openTheSecondCase(steps?: typeof STEPS) {
    serve(steps ? { detail: { steps } } : {})
    const user = open(address(EX_2))
    await caseTitled('A declined card leaves the basket intact')
    await ready()
    return user
  }

  async function describeAFailure(user: ReturnType<typeof userEvent.setup>) {
    await user.click(verdict('Failed'))
    await user.type(screen.getByTestId('Execution.Failure.Description'), DESCRIPTION)
  }

  const passedStep = (stepId: string) => ({ stepId, statusId: 'st-passed', comment: null })

  it.each([
    ['Passed', 'st-passed'],
    ['Skipped', 'st-skipped'],
  ] as const)('%s after a described failure sends neither a failed step nor the description', async (name, statusId) => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('1')
    await describeAFailure(user)

    await user.click(verdict(name))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body).toMatchObject({ statusId, comment: null })
    expect(sent[0].body.stepResults).toEqual([passedStep('s1')])
  })

  it('Blocked after a described failure sends neither a failed step nor the description', async () => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('1')
    await describeAFailure(user)

    await user.click(verdict('Blocked'))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByRole('textbox', { name: 'What blocked this test' }), 'Staging is down')
    await user.click(within(dialog).getByTestId('Execution.BlockedDialog.Confirm'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body).toMatchObject({ statusId: 'st-blocked', comment: 'Staging is down' })
    expect(sent[0].body.stepResults).toEqual([passedStep('s1')])
  })

  it('a described failure then Failed sends the adopted step as Failed with its description', async () => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('1')
    await describeAFailure(user)

    await user.click(verdict('Failed'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body.statusId).toBe('st-failed')
    expect(sent[0].body.stepResults).toEqual([
      passedStep('s1'),
      { stepId: 's2', statusId: 'st-failed', comment: DESCRIPTION },
    ])
  })

  it('an adopted step the tester had already marked keeps that result, without the description', async () => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('11')
    await describeAFailure(user)

    await user.click(verdict('Passed'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body.stepResults).toEqual([passedStep('s1'), passedStep('s2')])
  })

  it('a step marked after the panel adopted it is not sent with the description typed there', async () => {
    const user = await openTheSecondCase(STEPS)
    await describeAFailure(user)
    await user.keyboard('{Escape}')
    await user.keyboard('1')

    await user.click(verdict('Passed'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body.stepResults).toEqual([passedStep('s1')])
  })

  it('another result needs no description of an abandoned failure, by key as by button', async () => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('f')
    await user.keyboard('{Escape}')
    expect(verdict('Passed')).toBeEnabled()

    await user.keyboard('p')

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body).toMatchObject({ statusId: 'st-passed', stepResults: [] })
  })

  it('a step the tester marked Failed stays Failed with its description under another result', async () => {
    const user = await openTheSecondCase(STEPS)
    await user.keyboard('2')
    expect(verdict('Passed')).toBeDisabled()
    await user.type(screen.getByTestId('Execution.Failure.Description'), DESCRIPTION)

    await user.click(verdict('Passed'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body.statusId).toBe('st-passed')
    expect(sent[0].body.stepResults).toEqual([{ stepId: 's1', statusId: 'st-failed', comment: DESCRIPTION }])
  })

  it('a case with no steps keeps the description as its own comment under another result', async () => {
    const user = await openTheSecondCase()
    await describeAFailure(user)

    await user.click(verdict('Passed'))

    await waitFor(() => expect(sent).toHaveLength(1), ARRIVES)
    expect(sent[0].body).toMatchObject({ statusId: 'st-passed', comment: DESCRIPTION, stepResults: [] })
  })

  it('a save refused after another result was chosen does not bring the failure panel back', async () => {
    drivingAFailedWrite()
    const user = await openTheSecondCase(STEPS)
    vi.mocked(api.patch).mockRejectedValueOnce(new ApiError(409, 'Somebody else recorded this case.'))
    await describeAFailure(user)

    await user.click(verdict('Passed'))

    expect(await screen.findByTestId('Execution.Conflict')).toHaveTextContent('Somebody else recorded')
    expect(screen.queryByTestId('Execution.Failure')).not.toBeInTheDocument()
  })

  it('the fixed result bar publishes its height for the toaster, and takes it back when it goes', async () => {
    const measures = new Map<Element, () => void>()
    vi.stubGlobal(
      'ResizeObserver',
      class Measured {
        changed: ResizeObserverCallback
        constructor(changed: ResizeObserverCallback) {
          this.changed = changed
        }
        observe(target: Element) {
          measures.set(target, () => this.changed([], this))
        }
        unobserve() {}
        disconnect() {}
      },
    )
    onTestFinished(() => void vi.unstubAllGlobals())
    const published = () => document.documentElement.style.getPropertyValue('--result-bar-height')
    const user = await openTheSecondCase()
    const bar = screen.getByTestId('Execution.Actions')
    expect(bar).toHaveAttribute('data-result-bar')
    Object.defineProperty(bar, 'offsetHeight', { value: 188 })

    measures.get(bar)?.()

    expect(published()).toBe('188px')
    await user.click(screen.getByTestId('Runner.ModeSwitch.split'))
    await waitFor(() => expect(published()).toBe(''))
  })
})
