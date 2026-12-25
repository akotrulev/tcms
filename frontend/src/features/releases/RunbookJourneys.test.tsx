/**
 * Plan 045, task Q5: the web journeys J1–J4 and the page half of AC14
 * (`docs/specs/2026-12-20-runbooks-and-runs-design.md` `## Experience`; test plan
 * `docs/test-plans/045-runbooks-and-runs.md`, TP-001–005). The staged release, book and run are the
 * cases' CUT, BOOK and W-RUN1 (`docs/test-cases/045-runbooks-and-runs.md`, TC-RB-001–006 and 037).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * The doubles stand in for the server, so every state they serve is staged, never decided here.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * - the result filter's new options are named "Waiting for my check" and "Waiting", and the chosen one
 *   is in the address's `result` parameter;
 * - a row's waiting mark holds its reason, and the reasons say "must-test" (or "must test") and "fail";
 * - the run panel is in the verdict drawer's dialog;
 * - a check's run link on the pack is a link whose name holds "Run 1";
 * - on the pack each check, and on the run page each issue, result and assumption, is a list item or a
 *   table row, and an assumption nobody has confirmed says "unconfirmed" or "not confirmed";
 * - "Correct" opens a textbox for the ruling, beside the assumption or in a dialog, and a button whose
 *   name starts with "Save";
 * - a runbook test's Edit is a button whose name starts with "Edit", shown with the test or after its
 *   title is pressed; its Save closes the editor;
 * - the issue page shows a failed verdict's run evidence without a press.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  Issue,
  ReleaseContents,
  ReleaseIssue,
  ReleasePack,
  RunAssumption,
  RunAssumptionInput,
  RunbookRun,
  Runbook,
  RunbookTest,
  RunbookTestInput,
  RunResult,
  RunSummary,
  TestVerdict,
  TestVerdictInput,
  UserRef,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { formatDateTime } from '../../lib/format'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aCarriedCheck,
  aPackCheck,
  aPackCheckTest,
  aPackEntry,
  aPackIssue,
  aPackPrompt,
  aProject,
  aProjectWorkflow,
  aRefinement,
  aRelease,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aReleasePack,
  aReleaseReadiness,
  aReleaseTesting,
  aRunAssumption,
  aRunbook,
  aRunbookNotes,
  aRunbookRun,
  aRunbookTest,
  aRunDeviation,
  aRunEvidence,
  aRunIssue,
  aRunMark,
  aRunResult,
  aRunSummary,
  aServerAgent,
  aStack,
  aStatusRef,
  aTestVerdict,
  aTestVerdictSummary,
  aUserRef,
  anAiJobPage,
  anAssistStatus,
  anAttachment,
  anIssue,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.setConfig({ testTimeout: 60_000 })

const RELEASE_ROUTE = '/projects/p1/releases/rel1'
const PAYMENTS_PACK_ROUTE = `${RELEASE_ROUTE}/pack?area=a-pay&part=1`
const RUN_ROUTE = `${RELEASE_ROUTE}/runs/rr1`
const RUNBOOK_ROUTE = '/projects/p1/runbooks/a-pay'

const STARTED = '2026-12-22T09:00:00Z'
const FINISHED = '2026-12-22T09:47:00Z'
const CONFIRMED = '2026-12-22T10:15:00Z'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })
const MARA = aUserRef({ id: 'u3', displayName: 'Mara', email: 'mara@acme.test' })

const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const ACCOUNTS = { id: 'a-acc', name: 'Accounts' }

const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })
const WORKING = aStatusRef({ id: 's-working', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' })

// ── the sheet's check lines (W-CL) ──────────────────────────────────────────

const K1 = { id: 'fd8f3dcd8c2aaf51', text: 'A refund above 500.00 EUR needs a second approver.' }
const K2 = { id: '747a16eb455f62c6', text: 'A refund is refused 31 days after payment.' }
const K3 = { id: '83bc71c8037ea507', text: 'The receipt is sent to the email address of the payer.' }
const K6 = { id: 'f415c4daacdf764e', text: 'No receipt is sent for a declined payment.' }
const K8 = { id: '540df89b08348017', text: 'Staff see the refunds of the last 30 days.' }
const K11 = { id: '9e415589a20b546b', text: 'The CSV holds one row per payment.' }
const K12 = { id: '6842e1bbc39c495c', text: 'The amount column uses two decimals.' }

type Check = typeof K1

const carried = (issueKey: string, check: Check) =>
  aCarriedCheck({ issueKey, checkId: check.id, checkText: check.text })

// ── run 1 of Payments (W-RUN1) ──────────────────────────────────────────────

const CSV_FILE = anAttachment({
  id: 'att-csv',
  filename: 'csv.png',
  contentType: 'application/octet-stream',
  url: '/api/v1/releases/rel1/runbook-runs/rr1/attachments/att-csv/content',
})

const ran = (number: number, title: string, overrides: Partial<RunResult>): RunResult =>
  aRunResult({ testId: `rt${number}`, key: `T${number}`, title, recordedAt: STARTED, carries: [], ...overrides })

const CSV_RESULT = ran(7, 'CSV export', {
  outcome: 'FAILED',
  checked: 'SCREEN',
  observed: 'Amount column shows 812.5',
  attachments: [CSV_FILE],
  carries: [carried('DPT-5', K11), carried('DPT-5', K12)],
})

const RESULTS: RunResult[] = [
  ran(1, 'Refund above the limit', {
    observed: 'Second approver asked at 512.00 EUR',
    carries: [carried('DPT-1', K1)],
  }),
  ran(2, 'Late refund', {
    checked: 'API_ONLY',
    observed: 'Day 31 refund answered 422',
    carries: [carried('DPT-1', K2)],
  }),
  ran(3, 'Receipt is sent', {
    observed: 'Receipt arrived at ana@test.example',
    carries: [carried('DPT-2', K3)],
  }),
  ran(4, 'Receipt edge cases', {
    outcome: 'NOT_RUN',
    checked: null,
    observed: 'No declined test card',
    carries: [carried('DPT-2', K6)],
  }),
  ran(5, 'Refund list', { observed: '30 days listed', carries: [carried('DPT-3', K8)] }),
  CSV_RESULT,
  ran(8, 'Fee report', { checked: 'API_ONLY', observed: 'Fee total 4.20' }),
]

const RUN_SUMMARY: RunSummary = aRunSummary({
  id: 'rr1',
  number: 1,
  areaId: PAYMENTS.id,
  part: 1,
  status: 'FINISHED',
  startedBy: NORA,
  assistant: 'Claude Code',
  build: '2.4.0+318',
  environment: 'staging',
  startedAt: STARTED,
  finishedAt: FINISHED,
})

const ASSUMPTIONS: RunAssumption[] = [
  aRunAssumption({
    id: 'as1',
    issueKey: 'DPT-1',
    question: 'Is a refund of exactly 500.00 EUR approved by one person?',
    assumed: 'Yes, one approver is enough.',
    answer: 'Yes',
  }),
  aRunAssumption({ id: 'as2', question: 'Which browser is used?', assumed: 'Chrome' }),
]

const run1 = (): RunbookRun =>
  aRunbookRun({
    ...RUN_SUMMARY,
    releaseId: 'rel1',
    results: RESULTS,
    issues: [
      aRunIssue({ key: 'DPT-1', title: 'Refund a card payment' }),
      aRunIssue({
        key: 'DPT-2',
        title: 'Email the receipt',
        result: 'NOT_TESTED',
        checked: null,
        notRun: [K6.text, 'T4'],
      }),
      aRunIssue({
        key: 'DPT-3',
        title: 'Staff refund list',
        waiting: 'MUST_TEST_SCREEN',
        recorded: false,
      }),
      aRunIssue({
        key: 'DPT-4',
        title: 'Cache the build in CI',
        checked: 'EVIDENCE',
        note: 'CI run 4812 on main passed',
      }),
      aRunIssue({
        key: 'DPT-5',
        title: 'Export payments as CSV',
        result: 'FAIL',
        waiting: 'FAILED',
        recorded: false,
      }),
      aRunIssue({
        key: 'DPT-8',
        title: 'Refund fee report',
        result: 'NOT_TESTED',
        checked: null,
        note: 'no sheet',
      }),
    ],
    assumptions: ASSUMPTIONS,
    deviations: [aRunDeviation({ what: 'T4 not run', why: 'no declined card' })],
    leftBehind: 'Two test refunds in the sandbox shop',
  })

// ── the release ─────────────────────────────────────────────────────────────

function verdict(id: string, overrides: Partial<TestVerdict> = {}): TestVerdict {
  return aTestVerdict({
    id,
    releaseId: 'rel1',
    stackName: 'Backend',
    version: '2.4.0',
    result: 'PASS',
    checked: 'SCREEN',
    note: null,
    recordedBy: NORA,
    recordedAt: FINISHED,
    ...overrides,
  })
}

function summaryOf({ attachments, ...rest }: TestVerdict) {
  return aTestVerdictSummary({ ...rest, fileCount: attachments.length })
}

const released = (key: string, title: string, areaId: string, overrides: Partial<ReleaseIssue> = {}) =>
  aReleaseIssue({ key, title, areaId, status: DONE, testState: 'TO_TEST', ...overrides })

const refundCard = () =>
  released('DPT-1', 'Refund a card payment', PAYMENTS.id, {
    testState: 'PASSED',
    verdict: summaryOf(verdict('ck1', { runId: 'rr1', runNumber: 1, byRun: true })),
    run: aRunMark({ runId: 'rr1', number: 1 }),
  })

const staffList = () =>
  released('DPT-3', 'Staff refund list', PAYMENTS.id, {
    mustTest: true,
    run: aRunMark({ runId: 'rr1', number: 1, waiting: 'MUST_TEST_SCREEN' }),
  })

const csvExport = () =>
  released('DPT-5', 'Export payments as CSV', PAYMENTS.id, {
    run: aRunMark({ runId: 'rr1', number: 1, result: 'FAIL', waiting: 'FAILED' }),
  })

const resetPassword = (run: ReleaseIssue['run'] = null) =>
  released('DPT-6', 'Reset a password by email', ACCOUNTS.id, { run })

function contentsOf(issues: ReleaseIssue[]): ReleaseContents {
  const held = (of: { id: string }, owner: UserRef) =>
    aReleaseArea({
      areaId: of.id,
      owner,
      testState: 'IN_TEST',
      runCount: issues.some((issue) => issue.areaId === of.id && issue.run) ? 1 : 0,
    })
  const areas = [PAYMENTS, ACCOUNTS].filter((of) => issues.some((issue) => issue.areaId === of.id))
  return aReleaseContents({
    releaseId: 'rel1',
    stackName: 'Backend',
    version: '2.4.0',
    status: 'CUT',
    cutAt: STARTED,
    cutBy: MARA,
    areas,
    releaseAreas: areas.map((of) => held(of, of === PAYMENTS ? NORA : MILO)),
    issues,
    testing: aReleaseTesting({
      toTest: issues.filter((issue) => issue.testState === 'TO_TEST').length,
      passed: issues.filter((issue) => issue.testState === 'PASSED').length,
    }),
    waitingCount: issues.filter((issue) => issue.run?.waiting).length,
  })
}

// ── the server double ───────────────────────────────────────────────────────

interface World {
  contents: ReleaseContents
  run: RunbookRun
  pack: ReleasePack
  runbook: Runbook
  history: Record<string, TestVerdict[]>
  issues: Record<string, Issue>
}

let world: World

function releaseRead(rest: string | undefined): unknown {
  const { status, version, cutAt, cutBy, testing } = world.contents
  if (rest === undefined) return aRelease({ id: 'rel1', status, version, cutAt, cutBy, testing })
  if (rest === '/contents') return world.contents
  if (rest === '/readiness') return aReleaseReadiness({ releaseId: 'rel1', status })
  if (rest === '/smoke-tests') return []
  if (rest === '/pack') return world.pack
  if (rest === '/pack/prompt') return aPackPrompt()
  if (rest === '/runbook-runs') return [RUN_SUMMARY]
  if (rest === '/runbook-runs/rr1') return world.run
  const checked = /^\/issues\/([^/]+)\/verdicts$/.exec(rest)?.[1]
  if (checked) return world.history[checked] ?? []
  if (/^\/issues\/[^/]+\/cases$/.test(rest)) return aReleaseIssueCases()
  return undefined
}

function projectRead(rest: string): unknown {
  switch (rest) {
    case '/workflow':
      return aProjectWorkflow({ statuses: [WORKING, DONE] })
    case '/settings':
      return projectSettings({ projectId: 'p1', trackTime: false })
    case '/stacks':
      return [aStack({ openRelease: { id: 'rel2', version: '2.5.0', targetDate: null, status: 'OPEN' } })]
    case '/members':
      return [MARA, MILO, NORA]
    case '/runbook':
      return world.runbook
    case '/runbooks':
      return [{ areaId: PAYMENTS.id, areaName: PAYMENTS.name, testCount: 1, lastRunAt: FINISHED }]
    case '/ai-jobs':
      return anAiJobPage({ items: [], total: 0 })
    case '/server-agent':
      return aServerAgent()
    case '/runbook/revisions':
    case '/releases':
    case '/boards':
    case '/labels':
    case '/classification':
    case '/case-verifications':
      return []
    default:
      return undefined
  }
}

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const bare = url.pathname
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(MEMBER_KEYS, {}, url.searchParams.has('projectId') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/issues') return []
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases|case-suggestions)$/.test(bare)) return []
  if (/^\/issues\/[^/]+\/refinement$/.test(bare)) return aRefinement()
  if (bare === '/projects/p1/ai-proposals') return { items: [], page: 0, size: 20, total: 0 }
  const issueKey = /^\/issues\/([^/]+)$/.exec(bare)?.[1]
  if (issueKey && world.issues[issueKey]) return world.issues[issueKey]

  const release = /^\/releases\/rel1(\/.*)?$/.exec(bare)
  const project = /^\/projects\/p1(\/.+)$/.exec(bare)
  const body = release ? releaseRead(release[1]) : project ? projectRead(project[1]) : undefined
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

function serve(overrides: Partial<World> = {}) {
  world = {
    contents: contentsOf([refundCard(), staffList(), csvExport(), resetPassword()]),
    run: run1(),
    pack: aReleasePack({ version: '2.4.0', areaId: PAYMENTS.id, areaName: PAYMENTS.name, issues: [] }),
    runbook: aRunbook({ areaId: PAYMENTS.id, areaName: PAYMENTS.name }),
    history: {},
    issues: {},
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
  }
}

/** A person's verdict lands: the row reads it and, being newer than the run, ends its wait. */
function answered(key: string, check: TestVerdict): ReleaseIssue {
  world.history[key] = [check, ...(world.history[key] ?? [])]
  const issues = world.contents.issues.map((issue) =>
    issue.key === key
      ? {
          ...issue,
          testState: check.result === 'FAIL' ? ('FAILED' as const) : ('PASSED' as const),
          status: check.result === 'FAIL' ? WORKING : DONE,
          verdict: summaryOf(check),
          run: issue.run && { ...issue.run, waiting: null },
        }
      : issue,
  )
  world.contents = contentsOf(issues)
  const changed = issues.find((issue) => issue.key === key)
  if (!changed) throw new Error(`no issue ${key} in the release`)
  return changed
}

const refusal = (status: number, detail: string, problemType: string) =>
  new ApiError(status, detail, null, null, null, null, null, null, null, problemType)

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

function open(route: string, person: UserRef = NORA) {
  const view = render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={person.id}>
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

/** The text under a node, spaced element from element. */
function words(node: Node): string {
  const text =
    node.nodeType === Node.TEXT_NODE ? (node.textContent ?? '') : [...node.childNodes].map(words).join(' ')
  return text.replace(/\s+/g, ' ')
}

/** The first list item or table row under `container` that reads `naming`. */
function itemOf(container: HTMLElement, naming: RegExp): HTMLElement {
  const items = [...within(container).queryAllByRole('listitem'), ...within(container).queryAllByRole('row')]
  const found = items.find((item) => naming.test(words(item)))
  if (!found) throw new Error(`no list item or row reads ${naming}`)
  return found
}

/** A row's own key is the first one in it. */
const keyOf = (row: HTMLElement) => row.textContent?.match(/DPT-\d+/)?.[0] ?? ''

const shown = (keys: string[]) =>
  waitFor(() =>
    expect(
      screen
        .queryAllByTestId('ReleaseContents.IssueRow')
        .map(keyOf)
        .sort((a, b) => a.localeCompare(b, 'en', { numeric: true })),
    ).toEqual(keys),
  )

function rowOf(key: string): HTMLElement {
  const found = screen.getAllByTestId('ReleaseContents.IssueRow').find((row) => keyOf(row) === key)
  if (!found) throw new Error(`no row for ${key}`)
  return found
}

const waitingMark = (key: string) => within(rowOf(key)).queryByTestId('ReleaseContents.WaitingMark')

const waitingCount = () => screen.getByTestId('ReleaseContents.WaitingCount')

async function filterResult(user: User, option: RegExp) {
  const select = screen.getByTestId('ReleaseContents.ResultFilter')
  await user.selectOptions(select, within(select).getByRole('option', { name: option }))
}

// ── the drawer ──────────────────────────────────────────────────────────────

async function record(user: User, key: string) {
  await user.click(await waitFor(() => within(rowOf(key)).getByTestId('ReleaseContents.RecordButton')))
  return screen.findByTestId('Verdict.RunPanel')
}

const radio = (name: RegExp) => within(screen.getByRole('dialog')).getByRole('radio', { name })

const note = () => within(screen.getByRole('dialog')).getByRole<HTMLTextAreaElement>('textbox')

const saveButton = () => screen.getByTestId('Verdict.SaveButton')

function expectNoSurfaceChosen() {
  expect(radio(/^screen checked/i)).not.toBeChecked()
  expect(radio(/^api only/i)).not.toBeChecked()
  expect(radio(/^evidence/i)).not.toBeChecked()
}

beforeEach(() => {
  vi.restoreAllMocks()
  address = ''
})

describe('Runbooks and run results (plan 045)', () => {
  it('J1 TP-001 AC11 AC14: a tester filters to what waits for her, records from the run’s result and meets check-changed', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockImplementation((async (path: string, body: TestVerdictInput) => {
      if (path !== '/releases/rel1/issues/DPT-5/verdict') throw new Error(`unmocked write: ${path}`)
      return answered(
        'DPT-5',
        verdict('ck50', {
          result: body.result,
          checked: body.checked ?? null,
          note: body.note ?? null,
          recordedAt: CONFIRMED,
          runId: body.runId ?? null,
          runNumber: 1,
        }),
      )
    }) as never)
    const { user } = open(RELEASE_ROUTE)
    await shown(['DPT-1', 'DPT-3', 'DPT-5', 'DPT-6'])
    expect(waitingCount()).toHaveTextContent('2 waiting for your check')

    await filterResult(user, /^waiting for my check$/i)
    await shown(['DPT-3', 'DPT-5'])
    const panel = await record(user, 'DPT-5')

    await waitFor(() => expect(panel).toHaveTextContent('Amount column shows 812.5'))
    expect(panel).toHaveTextContent(/run 1/i)
    expect(panel).toHaveTextContent(/fail/i)
    expect(panel).toHaveTextContent(K12.text)
    expect(panel).toHaveTextContent('csv.png')

    await user.click(screen.getByTestId('Verdict.UseRunButton'))

    await waitFor(() => expect(radio(/^failed/i)).toBeChecked())
    expect(note().value).not.toBe('')
    expectNoSurfaceChosen()
    expect(saveButton()).toBeDisabled()

    await user.click(radio(/^screen checked/i))
    await waitFor(() => expect(saveButton()).toBeEnabled())
    await user.click(saveButton())

    await shown(['DPT-3'])
    expect(waitingCount()).toHaveTextContent('1 waiting for your check')
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        result: 'FAIL',
        checked: 'SCREEN',
        runId: 'rr1',
        note: expect.stringMatching(/\S/),
      }),
    )
    expect((put.mock.calls[0][1] as TestVerdictInput).replaces ?? null).toBeNull()

    await user.selectOptions(screen.getByTestId('ReleaseContents.ResultFilter'), '')
    await shown(['DPT-1', 'DPT-3', 'DPT-5', 'DPT-6'])
    expect(waitingMark('DPT-5')).not.toBeInTheDocument()
    expect(within(rowOf('DPT-5')).getByTestId('ReleaseContents.ResultChip')).toHaveTextContent(/failed/i)

    await record(user, 'DPT-3')
    await user.click(await screen.findByTestId('Verdict.UseRunButton'))
    await waitFor(() => expect(radio(/^passed/i)).toBeChecked())
    expectNoSurfaceChosen()
    await user.click(radio(/^screen checked/i))
    await user.type(note(), ' my own words')
    const typed = note().value
    put.mockImplementationOnce((async () => {
      answered(
        'DPT-3',
        verdict('ck30', {
          result: 'FAIL',
          note: 'The row does not open',
          recordedBy: MILO,
          recordedAt: CONFIRMED,
        }),
      )
      throw refusal(409, 'Somebody else recorded a verdict.', 'check-changed')
    }) as never)
    await waitFor(() => expect(saveButton()).toBeEnabled())
    await user.click(saveButton())

    await waitFor(() => expect(screen.getByRole('dialog')).toHaveTextContent('The row does not open'))
    expect(screen.getByRole('dialog')).toHaveTextContent('Milo')
    expect(note()).toHaveValue(typed)
    expect(typed).toContain('my own words')
    expect(radio(/^passed/i)).toBeChecked()
    expect(radio(/^screen checked/i)).toBeChecked()
  })

  it('J2 TP-002 AC6 AC7 AC8 AC21: a tester follows a condition to its test, its run, its evidence and the issue', async () => {
    const passing = (testId: string, key: string, title: string) =>
      aPackCheckTest({ testId, key, title, outcome: 'PASSED', runId: 'rr1', runNumber: 1 })
    const csv = aPackCheckTest({
      testId: 'rt7',
      key: 'T7',
      title: 'CSV export',
      outcome: 'FAILED',
      runId: 'rr1',
      runNumber: 1,
    })
    const onThePack = (key: string, title: string, checks: [Check, ReturnType<typeof aPackCheckTest>[]][]) =>
      aPackIssue({
        key,
        title,
        entry: aPackEntry({ body: `**Check**\n${checks.map(([check]) => `- ${check.text}`).join('\n')}` }),
        checks: checks.map(([check, tests]) => aPackCheck({ checkId: check.id, text: check.text, tests })),
      })
    const failed = verdict('ck50', {
      result: 'FAIL',
      note: 'The CSV total is wrong.',
      runId: 'rr1',
      runNumber: 1,
      runEvidence: aRunEvidence({ runId: 'rr1', number: 1, results: [CSV_RESULT] }),
    })
    serve({
      pack: aReleasePack({
        version: '2.4.0',
        areaId: PAYMENTS.id,
        areaName: PAYMENTS.name,
        issues: [
          onThePack('DPT-1', 'Refund a card payment', [
            [K1, [passing('rt1', 'T1', 'Refund above the limit')]],
            [K2, [passing('rt2', 'T2', 'Late refund')]],
          ]),
          onThePack('DPT-2', 'Email the receipt', [
            [K3, [passing('rt3', 'T3', 'Receipt is sent')]],
            [K6, []],
          ]),
          onThePack('DPT-5', 'Export payments as CSV', [
            [K11, [csv]],
            [K12, [csv]],
          ]),
        ],
      }),
      issues: {
        'DPT-5': anIssue({
          key: 'DPT-5',
          title: 'Export payments as CSV',
          status: WORKING,
          verdicts: [failed],
        }),
      },
    })
    const pack = open(PAYMENTS_PACK_ROUTE)
    const checksOf = (key: string) => {
      const entry = screen.getAllByTestId('Pack.Entry').find((found) => keyOf(found) === key)
      if (!entry) throw new Error(`no entry for ${key}`)
      return within(entry).getByTestId('Pack.CheckList')
    }

    await waitFor(() => expect(checksOf('DPT-5')).toHaveTextContent(K12.text))
    expect(checksOf('DPT-5')).toHaveTextContent(K11.text)
    expect(checksOf('DPT-5')).toHaveTextContent('T7')
    expect(checksOf('DPT-5')).toHaveTextContent(/failed/i)
    expect(itemOf(checksOf('DPT-1'), /500\.00 EUR/)).toHaveTextContent('T1')
    expect(itemOf(checksOf('DPT-1'), /500\.00 EUR/)).toHaveTextContent(/passed/i)
    expect(itemOf(checksOf('DPT-1'), /31 days/)).toHaveTextContent('T2')
    expect(itemOf(checksOf('DPT-1'), /31 days/)).toHaveTextContent(/passed/i)
    expect(itemOf(checksOf('DPT-2'), /declined payment/)).toHaveTextContent(/no test/i)

    await pack.user.click(within(checksOf('DPT-5')).getAllByRole('link', { name: /run 1/i })[0])

    const issues = await screen.findByTestId('Run.Issues')
    await waitFor(() => expect(address).toMatch(/^\/projects\/p1\/releases\/rel1\/runs\/rr1/))
    const page = screen.getByRole('main')
    await waitFor(() => expect(page).toHaveTextContent('Payments'))
    expect(page).toHaveTextContent(/run 1/i)
    expect(page).toHaveTextContent(/finished/i)
    expect(page).toHaveTextContent('Nora')
    expect(page).toHaveTextContent('Claude Code')
    expect(page).toHaveTextContent('2.4.0+318')
    expect(page).toHaveTextContent('staging')
    expect(page).toHaveTextContent(formatDateTime(STARTED))
    expect(page).toHaveTextContent(formatDateTime(FINISHED))
    expect([...new Set(words(issues).match(/DPT-\d+/g))].sort()).toEqual([
      'DPT-1',
      'DPT-2',
      'DPT-3',
      'DPT-4',
      'DPT-5',
      'DPT-8',
    ])
    expect(itemOf(issues, /DPT-1(?!\d)/)).toHaveTextContent(/passed/i)
    expect(itemOf(issues, /DPT-1(?!\d)/)).toHaveTextContent(/recorded/i)
    expect(itemOf(issues, /DPT-5(?!\d)/)).toHaveTextContent(/failed/i)
    expect(itemOf(issues, /DPT-5(?!\d)/)).toHaveTextContent(/waiting/i)

    const results = screen.getByTestId('Run.Results')
    const csvResult = itemOf(results, /CSV export/)
    expect(csvResult).toHaveTextContent(/failed/i)
    expect(csvResult).toHaveTextContent(/screen/i)
    expect(csvResult).toHaveTextContent('Amount column shows 812.5')
    expect(within(csvResult).getByTestId('Run.Attachment')).toHaveTextContent('csv.png')
    expect(itemOf(results, /Late refund/)).toHaveTextContent(/API only/i)
    expect(itemOf(results, /Receipt edge cases/)).toHaveTextContent(/not run/i)
    expect(itemOf(results, /Receipt edge cases/)).toHaveTextContent('No declined test card')

    const assumptions = screen.getByTestId('Run.Assumptions')
    expect(assumptions).toHaveTextContent('Is a refund of exactly 500.00 EUR approved by one person?')
    expect(assumptions).toHaveTextContent('Yes, one approver is enough.')
    expect(assumptions).toHaveTextContent('Which browser is used?')
    expect(assumptions).toHaveTextContent('Chrome')
    expect(page).toHaveTextContent('no declined card')
    expect(page).toHaveTextContent('Two test refunds in the sandbox shop')

    pack.unmount()
    open('/issues/DPT-5')
    const testing = await screen.findByTestId('IssueDetail.TestingSection')

    await waitFor(() => expect(testing).toHaveTextContent('Amount column shows 812.5'))
    expect(testing).toHaveTextContent('The CSV total is wrong.')
    expect(testing).toHaveTextContent(/run 1/i)
    expect(testing).toHaveTextContent('CSV export')
    expect(testing).toHaveTextContent('csv.png')
  })

  it('J3 TP-003 AC1 AC2 AC3: a Member corrects a runbook test and keeps what she typed when somebody saved first', async () => {
    drivingAFailedWrite()
    const old = 'Refund 500.00 EUR: one approver.'
    const corrected = 'Refund 500.01 EUR: two approvers.'
    const theirs = 'Refund 600.00 EUR: ask the shift lead.'
    const mine = 'Refund 700.00 EUR: two approvers and a note.'
    const test = aRunbookTest({
      id: 'rt1',
      key: 'T1',
      revisionId: 'rv1',
      title: 'Refund above the limit',
      body: old,
      carries: [carried('DPT-1', K1)],
      caseKeys: ['TC-12'],
      stackId: 'st1',
      everyRun: true,
      writtenBy: MARA,
      writtenAt: STARTED,
    })
    const { put } = serve({
      contents: contentsOf([refundCard(), staffList(), csvExport()]),
      runbook: aRunbook({
        areaId: PAYMENTS.id,
        areaName: PAYMENTS.name,
        notes: aRunbookNotes({ writtenBy: MARA, writtenAt: STARTED }),
        tests: [test],
      }),
    })
    const written = (change: Partial<RunbookTest>): RunbookTest => {
      const next = { ...world.runbook.tests[0], ...change }
      world.runbook = { ...world.runbook, tests: [next] }
      return next
    }
    put.mockImplementation((async (path: string, body: RunbookTestInput) => {
      if (path !== '/runbook-tests/rt1') throw new Error(`unmocked write: ${path}`)
      return written({
        revisionId: 'rv2',
        body: body.body,
        title: body.title,
        writtenBy: NORA,
        byAssistant: false,
      })
    }) as never)
    const { user } = open(RELEASE_ROUTE)

    await user.click(await screen.findByTestId('ReleaseContents.RunbookLink'))
    await waitFor(() => expect(address).toMatch(new RegExp(`^${RUNBOOK_ROUTE}`)))

    const testEditButtons = () =>
      screen
        .queryAllByRole('button', { name: /^edit\b/i })
        .filter((button) => button.getAttribute('data-testid') !== 'Runbook.EditNotesButton')
    const editTest = async () => {
      const list = await screen.findByTestId('Runbook.TestList')
      const title = await within(list).findByText(/Refund above the limit/)
      if (testEditButtons().length === 0) await user.click(title)
      await waitFor(() => expect(testEditButtons()).toHaveLength(1))
      await user.click(testEditButtons()[0])
      await screen.findByTestId('Runbook.TestEditor')
    }

    await editTest()
    const body = screen.getByDisplayValue(old)
    await user.clear(body)
    await user.type(body, corrected)
    await user.click(screen.getByTestId('Runbook.SaveButton'))

    await waitFor(() => expect(screen.queryByTestId('Runbook.TestEditor')).not.toBeInTheDocument())
    await waitFor(() => expect(document.body).toHaveTextContent(corrected))
    expect(put.mock.calls[0][0]).toBe('/runbook-tests/rt1')
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        title: 'Refund above the limit',
        body: corrected,
        replaces: 'rv1',
        carries: [expect.objectContaining({ issueKey: 'DPT-1', checkId: K1.id })],
        caseKeys: ['TC-12'],
        stackId: 'st1',
        everyRun: true,
      }),
    )

    await editTest()
    const again = screen.getByDisplayValue(corrected)
    await user.clear(again)
    await user.type(again, mine)
    put.mockImplementationOnce((async () => {
      written({ revisionId: 'rv3', body: theirs, writtenBy: MILO })
      throw refusal(409, 'Somebody else saved this test.', 'runbook-changed')
    }) as never)
    await user.click(screen.getByTestId('Runbook.SaveButton'))

    await waitFor(() => expect(document.body).toHaveTextContent(theirs))
    expect(screen.getByDisplayValue(mine)).toBeInTheDocument()
    expect(put.mock.calls).toHaveLength(2)
    expect((put.mock.calls[1][1] as RunbookTestInput).replaces).toBe('rv2')
  })

  it('J4 TP-004 AC16: a tester confirms one assumption and corrects another, and each says who did it', async () => {
    const ruling = 'Firefox is the browser the team supports.'
    const { put } = serve()
    put.mockImplementation((async (path: string, body: RunAssumptionInput | undefined) => {
      const id = /^\/releases\/rel1\/runbook-runs\/rr1\/assumptions\/(as\d)$/.exec(path)?.[1]
      if (!id) throw new Error(`unmocked write: ${path}`)
      const assumptions = world.run.assumptions.map((assumption) =>
        assumption.id === id
          ? {
              ...assumption,
              confirmedBy: NORA,
              confirmedAt: CONFIRMED,
              correction: body?.correction ?? null,
            }
          : assumption,
      )
      world.run = { ...world.run, assumptions }
      return assumptions.find((assumption) => assumption.id === id)
    }) as never)
    const { user } = open(RUN_ROUTE)
    await screen.findByTestId('Run.Assumptions')
    const assumption = (naming: RegExp) => itemOf(screen.getByTestId('Run.Assumptions'), naming)
    const limit = () => assumption(/exactly 500\.00 EUR/)
    const browser = () => assumption(/Which browser/)

    expect(limit()).toHaveTextContent(/unconfirmed|not confirmed/i)
    expect(browser()).toHaveTextContent(/unconfirmed|not confirmed/i)
    expect(limit()).not.toHaveTextContent('Nora')

    await user.click(within(limit()).getByTestId('Run.ConfirmButton'))

    await waitFor(() => expect(limit()).toHaveTextContent('Nora'))
    expect(limit()).not.toHaveTextContent(/unconfirmed|not confirmed/i)
    expect(browser()).toHaveTextContent(/unconfirmed|not confirmed/i)
    expect(put.mock.calls[0][0]).toBe('/releases/rel1/runbook-runs/rr1/assumptions/as1')
    expect((put.mock.calls[0][1] as RunAssumptionInput | undefined)?.correction ?? null).toBeNull()

    await user.click(within(browser()).getByTestId('Run.CorrectButton'))
    const form = () => screen.queryByRole('dialog') ?? browser()
    await user.type(await waitFor(() => within(form()).getByRole('textbox')), ruling)
    await user.click(within(form()).getByRole('button', { name: /^save/i }))

    await waitFor(() => expect(browser()).toHaveTextContent('Nora'))
    expect(browser()).toHaveTextContent('Chrome')
    expect(browser()).toHaveTextContent(ruling)
    expect(browser()).not.toHaveTextContent(/unconfirmed|not confirmed/i)
    expect(put.mock.calls[1][0]).toBe('/releases/rel1/runbook-runs/rr1/assumptions/as2')
    expect(put.mock.calls[1][1]).toEqual(expect.objectContaining({ correction: ruling }))
    expect(put.mock.calls).toHaveLength(2)
  })

  it('AC14 TP-005: the page counts what waits, filters mine from everybody’s in the address, and the drawer names the run', async () => {
    const accountsRun = aRunMark({ runId: 'rr2', number: 1, result: 'FAIL', waiting: 'FAILED' })
    serve({
      contents: contentsOf([
        refundCard(),
        staffList(),
        csvExport(),
        resetPassword(accountsRun),
        released('DPT-13', 'Change the reset link lifetime', ACCOUNTS.id),
      ]),
    })
    const all = ['DPT-1', 'DPT-3', 'DPT-5', 'DPT-6', 'DPT-13']
    const nora = open(RELEASE_ROUTE)
    await shown(all)

    expect(waitingCount()).toHaveTextContent('3 waiting for your check')
    expect(within(rowOf('DPT-5')).getByTestId('ReleaseContents.RunChip')).toHaveTextContent(/run 1.*failed/i)
    expect(waitingMark('DPT-5')).toHaveTextContent(/waiting for your check/i)
    expect(waitingMark('DPT-5')).toHaveTextContent(/fail/i)
    expect(waitingMark('DPT-3')).toHaveTextContent(/must.test/i)
    expect(waitingMark('DPT-1')).not.toBeInTheDocument()
    expect(waitingMark('DPT-13')).not.toBeInTheDocument()

    await filterResult(nora.user, /^waiting for my check$/i)
    await shown(['DPT-3', 'DPT-5'])
    const mine = address
    expect(new URL(mine, 'http://tcms.test').searchParams.get('result')).toBeTruthy()

    await filterResult(nora.user, /^waiting$/i)
    await shown(['DPT-3', 'DPT-5', 'DPT-6'])
    const everybodys = address
    expect(everybodys).not.toBe(mine)
    nora.unmount()

    const reloaded = open(everybodys)
    await shown(['DPT-3', 'DPT-5', 'DPT-6'])
    const panel = await record(reloaded.user, 'DPT-5')
    await waitFor(() => expect(panel).toHaveTextContent(/run 1/i))
    reloaded.unmount()

    open(mine, MILO)
    await shown(['DPT-6'])
  })
})
