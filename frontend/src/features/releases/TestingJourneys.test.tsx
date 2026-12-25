/**
 * Plan 043, task Q4: the web journeys J1–J4 and the screens' halves of AC5, AC7–AC12 and AC20
 * (`docs/specs/2026-12-20-test-and-close-a-release-design.md` `## Experience`; test plan
 * `docs/test-plans/043-test-and-close-a-release.md`, TP-001–010). The page criteria stage the cases'
 * data and assert their worked figures (`docs/test-cases/043-test-and-close-a-release.md`, W-2–W-6,
 * TC-CLOSE-019 and TC-CLOSE-031).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * The doubles stand in for the server, so every state they serve is staged, never decided here.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * - the verdict drawer, the smoke test drawer and the step dialog are dialogs; the drawer's results
 *   and surfaces are radios named Passed, Failed, Not tested, Screen checked and API only, and its
 *   note is its one textbox; Clear acts at once; Undo production may ask first;
 * - a count reads as its number beside its words ("2 passed" or "Passed 2"); the words are "to test",
 *   "passed", "failed", "ready to re-test", "not tested" and, for a person and on the release list,
 *   "left", which counts what is neither passed nor failed;
 * - on the release list the counts take the place of `Releases.Row.Readiness`;
 * - an audience's heading and an area group's header carry the counts of the issues under them;
 * - each person in By person is a button named by the person, alone in its table row or list item;
 * - the area state, result and owner filters are native selects whose "all" option has the value "",
 *   the result filter's options being the five test states; the must-test filter is a checkbox;
 * - the dialog's unpassed list has one list item per issue;
 * - a release's page says "In production" in `Release.State`, then "by <person>", and "Closed by
 *   <person>" once closed;
 * - adding the other release to a step survives the dialog reloading.
 */
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  BoardIssueCard,
  CheckedSurface,
  Issue,
  IssueStatusRef,
  IssueTestState,
  PermissionKey,
  ReleaseArea,
  ReleaseAreaInput,
  ReleaseContents,
  ReleaseIssue,
  ReleaseStepInput,
  ReleaseSummary,
  ReleaseTesting,
  SmokeTest,
  SmokeTestInput,
  Stack,
  TestVerdict,
  TestVerdictInput,
  TestVerdictResult,
  TestVerdictSummary,
  UserRef,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import { aFile, holdUploads, pasteFiles } from '../../test/files'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aCarriedIssue,
  aFailedIn,
  anAssistStatus,
  anAttachment,
  anIssue,
  anIssueType,
  aNeedLink,
  aProject,
  aProjectWorkflow,
  aRelease,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aReleaseProof,
  aReleaseReadiness,
  aReleaseStepResult,
  aReleaseSummary,
  aReleaseTesting,
  aSmokeTest,
  aStack,
  aStatusRef,
  aTestVerdict,
  aTestVerdictSummary,
  aUserRef,
  boardContents,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.setConfig({ testTimeout: 60_000 })

const RELEASES_ROUTE = '/projects/p1/releases'
const RELEASE_ROUTE = `${RELEASES_ROUTE}/rel1`
const BOARD_ROUTE = '/projects/p1/board'
const AT = '2026-12-22T09:00:00Z'
const WHEN = /2026-12-22|22 Dec|Dec 22|ago|today|yesterday|just now/i

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })
const MARA = aUserRef({ id: 'u3', displayName: 'Mara', email: 'mara@acme.test' })

const CHECKOUT = { id: 'a-chk', name: 'Checkout' }
const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const SEARCH = { id: 'a-sea', name: 'Search' }
const ACCOUNTS = { id: 'a-acc', name: 'Accounts' }
const SHOPPERS = { id: 'u-sho', name: 'Shoppers' }
const CUSTOMER = { id: 'u-cus', name: 'Customer' }
const STAFF = { id: 'u-sta', name: 'Staff' }

const BACKEND = { id: 'st1', name: 'Backend' }
const FRONTEND = { id: 'st-web', name: 'Frontend' }

const READY = aStatusRef({ id: 's-ready', name: 'Ready' })
const WORKING = aStatusRef({ id: 's-working', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' })
const IN_REVIEW = aStatusRef({ id: 's-review', name: 'In review', kind: 'IN_PROGRESS', position: 2, role: 'IN_REVIEW' })
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })

// ── staged records ──────────────────────────────────────────────────────────

function verdict(id: string, result: TestVerdictResult, overrides: Partial<TestVerdict> = {}): TestVerdict {
  const tried = result === 'PASS' || result === 'FAIL'
  return aTestVerdict({
    id,
    releaseId: 'rel1',
    stackName: BACKEND.name,
    version: '2.4.0',
    result,
    checked: tried ? 'SCREEN' : null,
    note: result === 'FAIL' || result === 'NOT_TESTED' ? 'It does not work.' : null,
    recordedBy: NORA,
    recordedAt: AT,
    ...overrides,
  })
}

function summaryOf({ attachments, ...rest }: TestVerdict): TestVerdictSummary {
  return aTestVerdictSummary({ ...rest, fileCount: attachments.length })
}

/** What a row in each state was served with: the state is staged beside the status and the check. */
const STAGED: Record<IssueTestState, { status: IssueStatusRef; result: TestVerdictResult | null }> = {
  TO_TEST: { status: DONE, result: null },
  PASSED: { status: DONE, result: 'PASS' },
  FAILED: { status: WORKING, result: 'FAIL' },
  RETEST: { status: DONE, result: 'FAIL' },
  NOT_TESTED: { status: DONE, result: 'NOT_TESTED' },
}

function inState(
  key: string,
  testState: IssueTestState,
  overrides: Parameters<typeof aReleaseIssue>[0] = {},
  by: UserRef = NORA,
): ReleaseIssue {
  const { status, result } = STAGED[testState]
  return aReleaseIssue({
    key,
    title: `Card ${key}`,
    testState,
    status,
    verdict: result && summaryOf(verdict(`ck-${key}`, result, { recordedBy: by })),
    ...overrides,
  })
}

const inNumberOrder = (keys: readonly string[]) =>
  [...keys].sort((a, b) => a.localeCompare(b, 'en', { numeric: true }))

/** The server's counts over what it serves; every figure a test asserts is written out in the test. */
function testingOf(issues: readonly ReleaseIssue[]): ReleaseTesting {
  const count = (state: IssueTestState) => issues.filter((issue) => issue.testState === state).length
  return aReleaseTesting({
    toTest: count('TO_TEST'),
    passed: count('PASSED'),
    failed: count('FAILED'),
    retest: count('RETEST'),
    notTested: count('NOT_TESTED'),
    mustTestBlocking: inNumberOrder(
      issues
        .filter((issue) => issue.mustTest || issue.tasks.some((task) => task.mustTest))
        .filter((issue) => issue.testState !== 'PASSED')
        .map((issue) => issue.key),
    ),
  })
}

const cut = (
  overrides: Partial<ReleaseContents> & Pick<ReleaseContents, 'issues' | 'releaseAreas'>,
): ReleaseContents =>
  aReleaseContents({
    releaseId: 'rel1',
    stackId: BACKEND.id,
    stackName: BACKEND.name,
    version: '2.4.0',
    status: 'CUT',
    cutAt: AT,
    cutBy: MARA,
    audiences: [SHOPPERS, STAFF],
    areas: [CHECKOUT, PAYMENTS, SEARCH],
    testing: testingOf(overrides.issues),
    ...overrides,
  })

const area = (
  of: { id: string } | null,
  testState: ReleaseArea['testState'],
  owner: UserRef | null = null,
) => aReleaseArea({ areaId: of?.id ?? null, testState, owner })

/**
 * The cases' release: STK-1–5 and 8–10 in Payments (Nora's), Accounts (Milo's) and No area, STK-6 and
 * STK-7 tasks of STK-5, must-test on STK-2 and STK-7. `states` is what each issue reads.
 */
function stk(
  states: Record<number, IssueTestState>,
  areas: [payments: ReleaseArea, accounts: ReleaseArea, none: ReleaseArea],
): ReleaseContents {
  const payments = { areaId: PAYMENTS.id }
  const accounts = { areaId: ACCOUNTS.id }
  const customer = { audienceId: CUSTOMER.id }
  const staff = { audienceId: STAFF.id }
  const issue = (n: number, overrides: Parameters<typeof aReleaseIssue>[0]) =>
    inState(`STK-${n}`, states[n] ?? 'TO_TEST', overrides)
  const task = (n: number, mustTest: boolean) => ({
    key: `STK-${n}`,
    title: `Card STK-${n}`,
    type: { id: 'ty-task', name: 'Sub-task', level: 'TASK' as const, countsTowardCompletion: false },
    mustTest,
  })
  return cut({
    audiences: [CUSTOMER, STAFF],
    areas: [PAYMENTS, ACCOUNTS],
    releaseAreas: areas,
    issues: [
      issue(1, { ...payments, ...customer }),
      issue(2, { ...payments, ...customer, mustTest: true }),
      issue(3, { ...payments, ...staff }),
      issue(4, { ...accounts, ...customer }),
      issue(5, { ...accounts, ...customer, tasks: [task(6, false), task(7, true)] }),
      issue(9, { ...accounts, ...staff }),
      issue(10, { ...accounts, ...staff }),
      issue(8, {}),
    ],
  })
}

const STK_KEYS = ['STK-1', 'STK-2', 'STK-3', 'STK-4', 'STK-5', 'STK-8', 'STK-9', 'STK-10']

const V_STATES: Record<number, IssueTestState> = {
  1: 'PASSED',
  2: 'FAILED',
  3: 'PASSED',
  4: 'RETEST',
  5: 'NOT_TESTED',
  8: 'PASSED',
}

const V_PLAIN: Record<number, IssueTestState> = {
  1: 'PASSED',
  2: 'FAILED',
  3: 'PASSED',
  4: 'PASSED',
  5: 'PASSED',
  8: 'PASSED',
}

/** Under both sets of results: Payments is tested, Accounts is in test and No area is tested. */
const owned = (): [ReleaseArea, ReleaseArea, ReleaseArea] => [
  area(PAYMENTS, 'TESTED', NORA),
  area(ACCOUNTS, 'IN_TEST', MILO),
  area(null, 'TESTED'),
]

const vStates = () => stk(V_STATES, owned())

// ── the server double ───────────────────────────────────────────────────────

interface World {
  keys: PermissionKey[]
  contents: Record<string, ReleaseContents>
  stacks: Stack[]
  summaries: ReleaseSummary[]
  history: Record<string, TestVerdict[]>
  smokeTests: SmokeTest[]
  issues: Record<string, Issue>
  cards: BoardIssueCard[]
}

let world: World

const openStack = (stack: { id: string; name: string }, id: string, version: string) =>
  aStack({ ...stack, openRelease: { id, version, targetDate: null, status: 'OPEN' } })

const BOARD = aBoardConfig({
  columns: [
    { id: 'col-working', name: 'Working', position: 0, wipLimit: null, statuses: [WORKING], defaultStatusId: WORKING.id },
    { id: 'col-done', name: 'In release', position: 1, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
  ],
})

function contentsOf(releaseId: string): ReleaseContents {
  const found = world.contents[releaseId]
  if (!found) throw new Error(`no release ${releaseId} in this test`)
  return found
}

function releaseOf(releaseId: string) {
  const { stackId, stackName, version, status, cutAt, cutBy, closedAt, closedBy, productionAt, productionBy, testing } =
    contentsOf(releaseId)
  return aRelease({
    id: releaseId,
    stackId,
    stackName,
    version,
    status,
    cutAt,
    cutBy,
    closedAt,
    closedBy,
    productionAt,
    productionBy,
    testing,
  })
}

const issueIn = (releaseId: string, key: string): ReleaseIssue => {
  const found = contentsOf(releaseId).issues.find((issue) => issue.key === key)
  if (!found) throw new Error(`no issue ${key} in ${releaseId}`)
  return found
}

function change(releaseId: string, key: string, to: Partial<ReleaseIssue>) {
  const contents = contentsOf(releaseId)
  const issues = contents.issues.map((issue) => (issue.key === key ? { ...issue, ...to } : issue))
  world.contents[releaseId] = { ...contents, issues, testing: testingOf(issues) }
}

function changeArea(releaseId: string, areaId: string | null, to: Partial<ReleaseArea>) {
  const contents = contentsOf(releaseId)
  world.contents[releaseId] = {
    ...contents,
    releaseAreas: contents.releaseAreas.map((entry) => (entry.areaId === areaId ? { ...entry, ...to } : entry)),
  }
}

function read(path: string): unknown {
  const bare = path.replace(/\?.*$/, '')
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(world.keys, {}, path.includes('projectId=') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/boards/b1') return BOARD
  if (bare === '/boards/b1/cards') return boardContents({ lanes: [aBoardLane({ cards: world.cards })] })
  if (bare === '/issues') return []
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases)$/.test(bare)) return []
  const issueKey = /^\/issues\/([^/]+)$/.exec(bare)?.[1]
  if (issueKey && world.issues[issueKey]) return world.issues[issueKey]

  const [, releaseId, rest] = /^\/releases\/(rel\d)(\/.*)?$/.exec(bare) ?? []
  if (releaseId) {
    if (rest === undefined) return releaseOf(releaseId)
    if (rest === '/contents') return contentsOf(releaseId)
    if (rest === '/readiness') {
      return aReleaseReadiness({ releaseId, status: contentsOf(releaseId).status })
    }
    if (rest === '/smoke-tests') return world.smokeTests
    if (rest === '/proof') return aReleaseProof({ releaseId })
    const checked = /^\/issues\/([^/]+)\/verdicts$/.exec(rest)?.[1]
    if (checked) return world.history[checked] ?? []
    if (/^\/issues\/[^/]+\/cases$/.test(rest)) return aReleaseIssueCases()
  }

  switch (/^\/projects\/p1\/(.+)$/.exec(bare)?.[1]) {
    case 'workflow':
      return aProjectWorkflow({ statuses: [READY, WORKING, IN_REVIEW, DONE] })
    case 'settings':
      return projectSettings({ projectId: 'p1', trackTime: false })
    case 'stacks':
      return world.stacks
    case 'members':
      return [MARA, MILO, NORA]
    case 'boards':
      return [aBoardSummary()]
    case 'releases':
      return path.includes('status=OPEN')
        ? world.summaries.filter((release) => release.status === 'OPEN')
        : world.summaries
    case 'classification':
    case 'labels':
    case 'case-verifications':
      return []
  }
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    keys: MEMBER_KEYS,
    contents: { rel1: vStates() },
    stacks: [openStack(BACKEND, 'rel2', '2.5.0')],
    summaries: [],
    history: {},
    smokeTests: [],
    issues: {},
    cards: [],
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    patch: vi.spyOn(api, 'patch').mockImplementation(refuse as never),
    del: vi.spyOn(api, 'del').mockImplementation(refuse as never),
  }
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

const keysIn = (element: HTMLElement) => [...new Set(element.textContent?.match(/(STK|SHP|WEB|API)-\d+/g))]

/** A row's own key is the first one in it: a story's tasks come after. */
const keyOf = (row: HTMLElement) => keysIn(row)[0] ?? ''

const shown = (keys: string[]) =>
  waitFor(() =>
    expect(inNumberOrder(screen.queryAllByTestId('ReleaseContents.IssueRow').map(keyOf))).toEqual(keys),
  )

function rowOf(key: string): HTMLElement {
  const found = screen.getAllByTestId('ReleaseContents.IssueRow').find((row) => keyOf(row) === key)
  if (!found) throw new Error(`no row for ${key}`)
  return found
}

const chipOf = (key: string) => within(rowOf(key)).getByTestId('ReleaseContents.ResultChip')

/** `hidden`, so a region is still found while the drawer is open over it. */
const audience = (name: string) =>
  screen.getByRole('region', { name: new RegExp(`^${name}`), hidden: true })

function groupOf(audienceName: string, areaName: string): HTMLElement {
  const found = within(audience(audienceName))
    .getAllByTestId('ReleaseContents.AreaGroup')
    .find((group) => group.textContent?.includes(areaName))
  if (!found) throw new Error(`no ${areaName} group under ${audienceName}`)
  return found
}

/** The text under a node, spaced element from element, leaving out the parts named. */
function textUnder(node: Node, leftOut: ReadonlySet<Node>): string {
  if (leftOut.has(node)) return ''
  if (node.nodeType === Node.TEXT_NODE) return node.textContent ?? ''
  return [...node.childNodes].map((child) => textUnder(child, leftOut)).join(' ')
}

const words = (element: HTMLElement, leftOut: HTMLElement[] = []) =>
  textUnder(element, new Set(leftOut)).replace(/\s+/g, ' ')

const audienceHeading = (name: string) =>
  words(audience(name), within(audience(name)).queryAllByTestId('ReleaseContents.AreaGroup'))

function groupHeading(audienceName: string, areaName: string) {
  const group = groupOf(audienceName, areaName)
  return words(group, within(group).queryAllByTestId('ReleaseContents.IssueRow'))
}

/** `n` beside its words, in either order, and never as part of a key, a version or a longer number. */
const counted = (n: number, label: string) =>
  new RegExp(`(?<![-\\d.])${n}\\s*${label}|${label}\\s*[:·]?\\s*${n}(?![\\d.])`, 'i')

const textOf = (testId: string) => screen.queryByTestId(testId)?.textContent ?? ''

async function ready(testId: string): Promise<HTMLElement> {
  const control = await screen.findByTestId(testId)
  await waitFor(() => expect(control).toBeEnabled())
  return control
}

async function choose(user: User, testId: string, option: RegExp) {
  const select = screen.getByTestId(testId)
  await user.selectOptions(select, within(select).getByRole('option', { name: option }))
}

// ── the drawer and the dialog ───────────────────────────────────────────────

async function closeDialog(user: User) {
  if (screen.queryByRole('dialog')) await user.keyboard('{Escape}')
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
}

async function record(user: User, key: string) {
  await closeDialog(user)
  await user.click(await waitFor(() => within(rowOf(key)).getByTestId('ReleaseContents.RecordButton')))
  await screen.findByTestId('Verdict.SaveButton')
}

const radio = (name: RegExp) => within(screen.getByRole('dialog')).getByRole('radio', { name })

const note = () => within(screen.getByRole('dialog')).getByRole('textbox')

const save = async (user: User) => user.click(await ready('Verdict.SaveButton'))

async function step(user: User, button: string) {
  await closeDialog(user)
  await user.click(await ready(button))
  await screen.findByTestId('ReleaseStep.ConfirmButton')
}

const confirm = () => screen.getByTestId('ReleaseStep.ConfirmButton')

const confirmStep = async (user: User) => {
  await waitFor(() => expect(confirm()).toBeEnabled())
  await user.click(confirm())
}

function unpassedLine(key: string): HTMLElement {
  const found = within(screen.getByTestId('ReleaseStep.UnpassedList'))
    .getAllByRole('listitem')
    .find((item) => keysIn(item).join() === key)
  if (!found) throw new Error(`the unpassed list has no line for ${key}`)
  return found
}

const withoutNeeds = () => screen.getByTestId('ReleaseStep.WithoutNeedsCheckbox')

const byKey = (pairs: ReleaseStepInput['acknowledgedNeeds'] = []) =>
  [...pairs].sort((a, b) => a.key.localeCompare(b.key, 'en', { numeric: true }))

beforeEach(() => {
  vi.restoreAllMocks()
  address = ''
})

describe('Testing and closing a release (plan 043)', () => {
  it('J1 TP-001 AC1 AC2 AC3 AC10: a tester records a verdict with a note and evidence, clears it, and meets check-changed', async () => {
    drivingAFailedWrite()
    const passed = verdict('ck-SHP-4', 'PASS')
    const { put, del } = serve({
      contents: {
        rel1: cut({
          releaseAreas: [area(CHECKOUT, 'TO_DO', NORA), area(PAYMENTS, 'TESTED', NORA), area(SEARCH, 'TO_DO', MILO)],
          issues: [
            inState('SHP-1', 'TO_TEST', { areaId: CHECKOUT.id }),
            inState('SHP-4', 'PASSED', { areaId: PAYMENTS.id }),
            inState('SHP-5', 'TO_TEST', { areaId: SEARCH.id }),
          ],
        }),
      },
      history: { 'SHP-4': [passed] },
    })
    const uploads = holdUploads()
    const saved = (key: string, check: TestVerdict, testState: IssueTestState, status: IssueStatusRef) => {
      world.history[key] = [check, ...(world.history[key] ?? [])]
      change('rel1', key, { testState, status, verdict: summaryOf(check) })
      return issueIn('rel1', key)
    }
    put.mockImplementation((async (path: string, body: TestVerdictInput) => {
      const key = /^\/releases\/rel1\/issues\/(SHP-\d+)\/verdict$/.exec(path)?.[1]
      if (!key) throw new Error(`unmocked write: ${path}`)
      const check = verdict(key === 'SHP-1' ? 'ck11' : 'ck21', 'FAIL', {
        checked: body.checked ?? null,
        note: body.note ?? null,
        attachments:
          key === 'SHP-1'
            ? [anAttachment({ id: 'att1', filename: 'shot.png', contentType: 'application/octet-stream' })]
            : [],
      })
      if (key === 'SHP-1') changeArea('rel1', CHECKOUT.id, { testState: 'TESTED' })
      return saved(key, check, 'FAILED', WORKING)
    }) as never)
    del.mockImplementation((async (path: string) => {
      if (path !== '/releases/rel1/issues/SHP-1/verdict?replaces=ck11') {
        throw new Error(`unmocked write: ${path}`)
      }
      changeArea('rel1', CHECKOUT.id, { testState: 'TO_DO' })
      return saved('SHP-1', verdict('ck12', 'CLEARED', { note: null }), 'TO_TEST', DONE)
    }) as never)
    const { user } = open(RELEASE_ROUTE)
    await shown(['SHP-1', 'SHP-4', 'SHP-5'])

    await choose(user, 'ReleaseContents.OwnerFilter', /^Mine/)
    await shown(['SHP-1', 'SHP-4'])
    await record(user, 'SHP-1')

    expect(radio(/^screen checked/i)).not.toBeChecked()
    expect(radio(/^api only/i)).not.toBeChecked()
    await user.click(radio(/^failed/i))
    await user.click(radio(/^screen checked/i))
    await user.type(note(), 'Card is not saved')
    await pasteFiles(note(), [aFile('shot.png')])
    await waitFor(() => expect(uploads).toHaveLength(1))
    expect(uploads[0].path).toBe('/projects/p1/uploads')
    expect(screen.getByTestId('Verdict.SaveButton')).toBeDisabled()
    await act(async () => uploads[0].stored(anAttachment({ id: 'att1', filename: 'shot.png', url: '' })))
    await waitFor(() => expect(note()).toHaveDisplayValue(/attachment:att1/))
    await save(user)

    await waitFor(() => expect(chipOf('SHP-1')).toHaveTextContent(/failed/i))
    expect(rowOf('SHP-1')).toHaveTextContent(/screen/i)
    expect(rowOf('SHP-1')).toHaveTextContent('Nora')
    expect(rowOf('SHP-1')).toHaveTextContent(WHEN)
    const checkoutChip = () =>
      within(groupOf('No audience', 'Checkout')).getByTestId('ReleaseContents.AreaStateChip')
    expect(checkoutChip()).toHaveTextContent('Tested')
    const totals = () => words(screen.getByTestId('ReleaseContents.Counts'))
    expect(totals()).toMatch(counted(1, 'failed'))
    expect(totals()).toMatch(counted(1, 'to test'))
    expect(put.mock.calls[0][0]).toBe('/releases/rel1/issues/SHP-1/verdict')
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        result: 'FAIL',
        checked: 'SCREEN' satisfies CheckedSurface,
        note: expect.stringMatching(/Card is not saved[\s\S]*attachment:att1/),
      }),
    )
    expect((put.mock.calls[0][1] as TestVerdictInput).replaces ?? null).toBeNull()

    await record(user, 'SHP-1')
    await waitFor(() => expect(screen.getByTestId('Verdict.History')).toHaveTextContent('Card is not saved'))
    await user.click(await ready('Verdict.ClearButton'))

    await waitFor(() => expect(checkoutChip()).toHaveTextContent('To do'))
    expect(rowOf('SHP-1')).not.toHaveTextContent(/failed/i)
    expect(totals()).toMatch(counted(2, 'to test'))
    await record(user, 'SHP-1')
    await waitFor(() => expect(screen.getByTestId('Verdict.History')).toHaveTextContent(/cleared/i))
    expect(screen.getByTestId('Verdict.History')).toHaveTextContent('Card is not saved')

    await record(user, 'SHP-4')
    await user.click(radio(/^failed/i))
    await user.click(radio(/^api only/i))
    await user.clear(note())
    await user.type(note(), 'Total is wrong on refunds')
    put.mockImplementationOnce((async () => {
      const theirs = verdict('ck20', 'FAIL', { recordedBy: MILO, note: 'Broke on Safari' })
      saved('SHP-4', theirs, 'FAILED', WORKING)
      throw refusal(409, 'Somebody else recorded a verdict.', 'check-changed')
    }) as never)
    await save(user)

    await waitFor(() => expect(screen.getByRole('dialog')).toHaveTextContent('Broke on Safari'))
    expect(screen.getByRole('dialog')).toHaveTextContent('Milo')
    expect(note()).toHaveValue('Total is wrong on refunds')
    expect(radio(/^failed/i)).toBeChecked()
    expect(radio(/^api only/i)).toBeChecked()

    await save(user)

    await waitFor(() => expect(put.mock.calls).toHaveLength(3))
    expect((put.mock.calls[1][1] as TestVerdictInput).replaces).toBe('ck-SHP-4')
    expect((put.mock.calls[2][1] as TestVerdictInput).replaces).toBe('ck20')
    expect(del.mock.calls).toHaveLength(1)
  })

  it('J2 row TP-002 AC5 AC6: a failed issue reads Failed, its merged fix reads Ready to re-test, a pass reads Passed', async () => {
    const { put } = serve({
      contents: {
        rel1: cut({
          releaseAreas: [area(CHECKOUT, 'IN_TEST', NORA)],
          issues: [
            inState('SHP-1', 'FAILED', { areaId: CHECKOUT.id }),
            inState('SHP-4', 'RETEST', { areaId: CHECKOUT.id }),
            inState('SHP-5', 'FAILED', {
              areaId: CHECKOUT.id,
              status: IN_REVIEW,
              mergeWaiting: 'NEEDS_SECOND_PERSON',
            }),
            inState('SHP-6', 'FAILED', { areaId: CHECKOUT.id, status: DONE }),
          ],
        }),
      },
      history: { 'SHP-4': [verdict('ck-SHP-4', 'FAIL')] },
    })
    put.mockImplementation((async (path: string) => {
      if (path !== '/releases/rel1/issues/SHP-4/verdict') throw new Error(`unmocked write: ${path}`)
      const check = verdict('ck30', 'PASS')
      world.history['SHP-4'] = [check, ...world.history['SHP-4']]
      change('rel1', 'SHP-4', { testState: 'PASSED', verdict: summaryOf(check) })
      return issueIn('rel1', 'SHP-4')
    }) as never)
    const { user } = open(RELEASE_ROUTE)
    await shown(['SHP-1', 'SHP-4', 'SHP-5', 'SHP-6'])

    expect(chipOf('SHP-1')).toHaveTextContent(/failed/i)
    expect(rowOf('SHP-1')).not.toHaveTextContent(/ready to re-test|still marked done|second person/i)
    expect(rowOf('SHP-4')).toHaveTextContent(/fix merged, ready to re-test/i)
    expect(rowOf('SHP-5')).toHaveTextContent(/waiting for a second person/i)
    expect(rowOf('SHP-6')).toHaveTextContent(/still marked done/i)

    await record(user, 'SHP-4')
    await user.click(radio(/^passed/i))
    await user.click(radio(/^screen checked/i))
    await save(user)

    await waitFor(() => expect(chipOf('SHP-4')).toHaveTextContent(/passed/i))
    expect(rowOf('SHP-4')).not.toHaveTextContent(/ready to re-test/i)
    expect(put.mock.calls).toHaveLength(1)
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({ result: 'PASS', checked: 'SCREEN', replaces: 'ck-SHP-4' }),
    )
  })

  it('J2 card and issue TP-003 AC5 AC7 AC12: the board card says Failed in the release, the issue page shows its verdicts and the must-test switch', async () => {
    const card = (key: string, overrides: Partial<BoardIssueCard> = {}) =>
      aBoardIssueCard({
        key,
        title: `Card ${key}`,
        columnId: 'col-working',
        status: WORKING,
        stack: BACKEND,
        releaseState: 'IN',
        releaseVersion: '2.4.0',
        ...overrides,
      })
    const story = anIssue({
      key: 'SHP-1',
      title: 'Card SHP-1',
      type: anIssueType({ level: 'TASK', name: 'Task' }),
      status: WORKING,
      stackId: BACKEND.id,
      stack: BACKEND,
      mustTest: false,
      verdicts: [
        verdict('ck3', 'FAIL', {
          recordedBy: MILO,
          note: 'Card is not saved [trace.zip](attachment:att1)',
          attachments: [anAttachment({ id: 'att1', filename: 'trace.zip', contentType: 'application/zip' })],
        }),
        verdict('ck2', 'PASS', { recordedBy: MILO, note: 'Fine on the first build' }),
        verdict('ck1', 'FAIL', { releaseId: 'rel0', version: '2.3.0', note: 'Old crash on save' }),
      ],
    })
    const { patch } = serve({
      cards: [
        card('SHP-1', { failedIn: aFailedIn({ releaseId: 'rel1', stackName: 'Backend', version: '2.4.0' }) }),
        card('SHP-4'),
      ],
      issues: { 'SHP-1': story },
    })
    patch.mockImplementation((async (path: string, body: { mustTest: boolean }) => {
      if (path !== '/issues/SHP-1') throw new Error(`unmocked write: ${path}`)
      world.issues['SHP-1'] = { ...world.issues['SHP-1'], mustTest: body.mustTest }
      return world.issues['SHP-1']
    }) as never)
    const board = open(BOARD_ROUTE)

    expect(await screen.findByTestId('ProjectBoard.Card.SHP-1.Failed')).toHaveTextContent(
      'Failed in Backend 2.4.0',
    )
    expect(screen.getByText('Card SHP-4')).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectBoard.Card.SHP-4.Failed')).not.toBeInTheDocument()
    board.unmount()

    const { user } = open('/issues/SHP-1')
    const section = await screen.findByTestId('IssueDetail.TestingSection')
    for (const history of within(section).queryAllByRole('button', { name: /history/i })) {
      await user.click(history)
    }

    expect(section).toHaveTextContent(/2\.4\.0[\s\S]*2\.3\.0/)
    expect(section).toHaveTextContent(/failed/i)
    expect(section).toHaveTextContent('Card is not saved')
    expect(section).toHaveTextContent('trace.zip')
    expect(section).toHaveTextContent('Fine on the first build')
    expect(section).toHaveTextContent('Old crash on save')
    expect(section).toHaveTextContent('Milo')

    const mustTest = () => screen.getByTestId('IssueDetail.MustTestSwitch')
    await waitFor(() => expect(mustTest()).toBeEnabled())
    expect(mustTest()).not.toBeChecked()
    await user.click(mustTest())
    await waitFor(() => expect(mustTest()).toBeChecked())
    await waitFor(() => expect(mustTest()).toBeEnabled())
    await user.click(mustTest())
    await waitFor(() => expect(mustTest()).not.toBeChecked())
    expect(patch.mock.calls.map(([path, body]) => [path, body])).toEqual([
      ['/issues/SHP-1', { mustTest: true }],
      ['/issues/SHP-1', { mustTest: false }],
    ])
  })

  it('J3 TP-004 AC13 AC14 AC15 AC16 AC17 AC18: mark in production, record the smoke test, close with the unpassed list', async () => {
    drivingAFailedWrite()
    const mine = { areaId: CHECKOUT.id, audienceId: SHOPPERS.id }
    const issues = [
      inState('SHP-1', 'PASSED', mine, MILO),
      inState('SHP-4', 'TO_TEST', mine, MILO),
      inState('SHP-5', 'FAILED', mine, MILO),
      inState('SHP-6', 'RETEST', mine, MILO),
      inState('SHP-7', 'NOT_TESTED', { ...mine, mustTest: true }, MILO),
    ]
    const { put, post, patch, del } = serve({
      contents: { rel1: cut({ releaseAreas: [area(CHECKOUT, 'IN_TEST', MILO)], issues }) },
    })
    put.mockImplementation((async (path: string) => {
      if (path !== '/releases/rel1/production') throw new Error(`unmocked write: ${path}`)
      world.contents.rel1 = { ...contentsOf('rel1'), productionAt: AT, productionBy: NORA }
      return aReleaseStepResult({ releases: [contentsOf('rel1')] })
    }) as never)
    del.mockImplementation((async (path: string) => {
      if (path !== '/releases/rel1/production') throw new Error(`unmocked write: ${path}`)
      world.contents.rel1 = { ...contentsOf('rel1'), productionAt: null, productionBy: null, smokeTest: null }
      return contentsOf('rel1')
    }) as never)
    patch.mockImplementation((async (path: string, body: { mustTest: boolean }) => {
      if (path !== '/issues/SHP-7') throw new Error(`unmocked write: ${path}`)
      change('rel1', 'SHP-7', { mustTest: body.mustTest })
      return anIssue({ key: 'SHP-7', title: 'Card SHP-7', mustTest: body.mustTest })
    }) as never)
    const close = async () => {
      const left = contentsOf('rel1').issues.filter((issue) => !['SHP-5', 'SHP-6'].includes(issue.key))
      world.contents.rel1 = {
        ...contentsOf('rel1'),
        status: 'CLOSED',
        closedAt: AT,
        closedBy: NORA,
        issues: left,
        testing: testingOf(left),
        carried: ['SHP-5', 'SHP-6'].map((key) =>
          aCarriedIssue({
            key,
            title: `Card ${key}`,
            releaseId: 'rel2',
            version: '2.5.0',
            verdict: summaryOf(verdict(`ck-${key}`, 'FAIL', { recordedBy: MILO })),
          }),
        ),
      }
      return aReleaseStepResult({ releases: [contentsOf('rel1')] })
    }
    post.mockImplementation((async (path: string, body: SmokeTestInput) => {
      if (path === '/releases/rel1/close') return close()
      if (path !== '/releases/rel1/smoke-tests') throw new Error(`unmocked write: ${path}`)
      const smoke = aSmokeTest({ result: body.result, note: body.note ?? null, recordedBy: NORA, recordedAt: AT })
      world.smokeTests = [smoke]
      world.contents.rel1 = { ...contentsOf('rel1'), smokeTest: smoke }
      return smoke
    }) as never)
    const callsTo = (path: string) =>
      post.mock.calls.filter(([to]) => to === path).map(([, body]) => body)
    const { user } = open(RELEASE_ROUTE)
    await shown(['SHP-1', 'SHP-4', 'SHP-5', 'SHP-6', 'SHP-7'])

    await step(user, 'ReleaseContents.ProductionButton')
    const unpassed = screen.getByTestId('ReleaseStep.UnpassedList')
    for (const key of ['SHP-4', 'SHP-5', 'SHP-6', 'SHP-7']) expect(unpassed).toHaveTextContent(key)
    expect(unpassed).not.toHaveTextContent(/SHP-1(?!\d)/)
    await confirmStep(user)

    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('In production'))
    expect(document.body).toHaveTextContent(/by Nora/i)
    const marked = put.mock.calls[0][1] as ReleaseStepInput
    expect(inNumberOrder(marked.unpassedKeys)).toEqual(['SHP-4', 'SHP-5', 'SHP-6', 'SHP-7'])

    await closeDialog(user)
    await user.click(await ready('ReleaseContents.UndoProductionButton'))
    await waitFor(() => expect(del.mock.calls.length > 0 || screen.queryByRole('dialog') !== null).toBe(true))
    if (del.mock.calls.length === 0) {
      await user.click(
        within(screen.getByRole('dialog')).getByRole('button', { name: /undo|remove|confirm/i }),
      )
    }
    await waitFor(() => expect(screen.getByTestId('Release.State')).not.toHaveTextContent('In production'))
    expect(screen.queryByTestId('ReleaseContents.SmokeTestButton')).not.toBeInTheDocument()

    await step(user, 'ReleaseContents.ProductionButton')
    await confirmStep(user)
    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('In production'))

    await closeDialog(user)
    await user.click(await ready('ReleaseContents.SmokeTestButton'))
    await screen.findByTestId('Verdict.SaveButton')
    const drawer = within(screen.getByRole('dialog'))
    expect(drawer.queryByRole('radio', { name: /not tested|screen checked|api only/i })).not.toBeInTheDocument()
    await user.click(radio(/^passed/i))
    await user.type(note(), 'Login and checkout work')
    await save(user)

    await waitFor(() => expect(callsTo('/releases/rel1/smoke-tests')).toHaveLength(1))
    const smoke = callsTo('/releases/rel1/smoke-tests')[0] as SmokeTestInput
    expect(smoke).toEqual(expect.objectContaining({ result: 'PASS', note: 'Login and checkout work' }))
    expect(smoke.replaces ?? null).toBeNull()

    await step(user, 'ReleaseContents.CloseButton')
    expect(screen.getByTestId('ReleaseStep.Blockers')).toHaveTextContent('SHP-7')
    expect(confirm()).toBeDisabled()
    await closeDialog(user)

    await user.click(
      await waitFor(() => within(rowOf('SHP-7')).getByTestId('ReleaseContents.MustTestToggle')),
    )
    await waitFor(() => expect(patch.mock.calls).toHaveLength(1))
    expect(patch.mock.calls[0][1]).toEqual({ mustTest: false })

    await step(user, 'ReleaseContents.CloseButton')
    await waitFor(() => expect(textOf('ReleaseStep.Blockers')).not.toContain('SHP-7'))
    expect(unpassedLine('SHP-4')).toHaveTextContent(/stays, unverified/i)
    expect(unpassedLine('SHP-5')).toHaveTextContent(/moves to Backend 2\.5\.0/i)
    expect(unpassedLine('SHP-6')).toHaveTextContent(/moves to Backend 2\.5\.0/i)
    expect(unpassedLine('SHP-7')).toHaveTextContent(/stays, unverified/i)
    post.mockImplementationOnce((async () => {
      throw refusal(422, 'The smoke test has not passed.', 'release-smoke-not-passed')
    }) as never)
    await confirmStep(user)

    await waitFor(() => expect(screen.getByRole('dialog')).toHaveTextContent(/smoke test has not passed/i))
    expect(screen.getByTestId('Release.State')).not.toHaveTextContent('Closed')

    await confirmStep(user)

    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('Closed'))
    expect(document.body).toHaveTextContent(/closed by Nora/i)
    const carried = await screen.findByTestId('ReleaseContents.CarriedList')
    expect(carried).toHaveTextContent(/carried to the next release/i)
    expect(carried).toHaveTextContent('SHP-5')
    expect(carried).toHaveTextContent('SHP-6')
    expect(carried).toHaveTextContent(/failed/i)
    expect(carried).not.toHaveTextContent(/SHP-4(?!\d)/)
    for (const action of [
      'RecordButton',
      'MustTestToggle',
      'StartTestingButton',
      'ProductionButton',
      'SmokeTestButton',
      'CloseButton',
      'UndoProductionButton',
    ]) {
      expect(screen.queryByTestId(`ReleaseContents.${action}`)).not.toBeInTheDocument()
    }
    const closed = callsTo('/releases/rel1/close')[1] as ReleaseStepInput
    expect(inNumberOrder(closed.unpassedKeys)).toEqual(['SHP-4', 'SHP-5', 'SHP-6', 'SHP-7'])
    expect(closed.acknowledgedNeeds ?? []).toEqual([])
    expect(closed.also ?? []).toEqual([])
  })

  it('J4 TP-005 AC19: a need left behind, the joint step, and release-changed and release-needs-unmet reloading the dialog', async () => {
    drivingAFailedWrite()
    const refunds = aNeedLink({
      key: 'API-7',
      title: 'Card API-7',
      stack: BACKEND,
      status: DONE,
      stage: 'PRODUCTION',
      releaseId: 'rel2',
      version: '2.5.0',
    })
    const loose = (key: string) =>
      aNeedLink({
        key,
        title: `Card ${key}`,
        stack: BACKEND,
        status: READY,
        stage: 'NOT_IN_RELEASE',
        releaseId: null,
        version: null,
        behind: true,
      })
    const inProduction = (overrides: Parameters<typeof cut>[0]) =>
      cut({
        audiences: [],
        areas: [],
        productionAt: AT,
        productionBy: MARA,
        smokeTest: aSmokeTest({ recordedBy: MARA }),
        ...overrides,
      })
    const { post } = serve({
      contents: {
        rel1: inProduction({
          stackId: FRONTEND.id,
          stackName: FRONTEND.name,
          version: '3.1.0',
          releaseAreas: [area(null, 'IN_TEST')],
          issues: [
            inState('WEB-12', 'PASSED', { needs: [refunds] }),
            inState('WEB-13', 'PASSED'),
            inState('WEB-14', 'PASSED', { needs: [loose('API-9')] }),
            inState('WEB-15', 'PASSED'),
            inState('WEB-16', 'TO_TEST'),
          ],
        }),
        rel2: inProduction({
          releaseId: 'rel2',
          version: '2.5.0',
          releaseAreas: [area(null, 'IN_TEST')],
          issues: [inState('API-7', 'PASSED'), inState('API-8', 'TO_TEST')],
        }),
      },
      stacks: [openStack(FRONTEND, 'rel3', '3.2.0'), openStack(BACKEND, 'rel4', '2.6.0')],
      summaries: [
        aReleaseSummary({
          id: 'rel1',
          stackId: FRONTEND.id,
          stackName: FRONTEND.name,
          version: '3.1.0',
          status: 'CUT',
          cutAt: AT,
          cutBy: MARA,
          productionAt: AT,
          productionBy: MARA,
        }),
        aReleaseSummary({
          id: 'rel2',
          stackId: BACKEND.id,
          stackName: BACKEND.name,
          version: '2.5.0',
          status: 'CUT',
          cutAt: AT,
          cutBy: MARA,
          productionAt: AT,
          productionBy: MARA,
        }),
      ],
    })
    post.mockImplementation((async (path: string) => {
      if (path !== '/releases/rel1/close') throw new Error(`unmocked write: ${path}`)
      for (const id of ['rel1', 'rel2']) {
        world.contents[id] = { ...contentsOf(id), status: 'CLOSED', closedAt: AT, closedBy: NORA }
      }
      return aReleaseStepResult({ releases: [contentsOf('rel1'), contentsOf('rel2')] })
    }) as never)
    post.mockImplementationOnce((async () => {
      change('rel1', 'WEB-15', {
        testState: 'FAILED',
        status: WORKING,
        verdict: summaryOf(verdict('ck-WEB-15', 'FAIL', { recordedBy: MILO })),
      })
      throw refusal(409, 'The list changed.', 'release-changed')
    }) as never)
    post.mockImplementationOnce((async () => {
      change('rel1', 'WEB-13', { needs: [loose('API-11')] })
      throw refusal(409, 'WEB-13 needs API-11.', 'release-needs-unmet')
    }) as never)
    const { user } = open(RELEASE_ROUTE)
    await shown(['WEB-12', 'WEB-13', 'WEB-14', 'WEB-15', 'WEB-16'])

    await step(user, 'ReleaseContents.CloseButton')

    const needs = () => screen.getByTestId('ReleaseStep.NeedsList')
    await waitFor(() => expect(needs()).toHaveTextContent('API-7'))
    expect(needs()).toHaveTextContent('WEB-12')
    expect(needs()).toHaveTextContent('WEB-14')
    expect(needs()).toHaveTextContent('API-9')
    expect(confirm()).toBeDisabled()

    const also = await ready('ReleaseStep.AlsoButton')
    expect(also).toHaveTextContent(/close backend 2\.5\.0 too/i)
    await user.click(also)

    await waitFor(() => expect(textOf('ReleaseStep.UnpassedList')).toContain('API-8'))
    expect(needs()).not.toHaveTextContent('API-7')
    expect(needs()).toHaveTextContent('API-9')
    await user.click(withoutNeeds())
    await confirmStep(user)

    await waitFor(() => expect(textOf('ReleaseStep.UnpassedList')).toContain('WEB-15'))
    expect(withoutNeeds()).not.toBeChecked()
    expect(confirm()).toBeDisabled()
    await user.click(withoutNeeds())
    await confirmStep(user)

    await waitFor(() => expect(textOf('ReleaseStep.NeedsList')).toContain('API-11'))
    expect(withoutNeeds()).not.toBeChecked()
    expect(confirm()).toBeDisabled()
    await user.click(withoutNeeds())
    await confirmStep(user)

    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('Closed'))
    const bodies = post.mock.calls.map(([, body]) => body as ReleaseStepInput)
    expect(bodies).toHaveLength(3)
    expect(bodies[0].unpassedKeys).toEqual(['WEB-16'])
    expect(byKey(bodies[0].acknowledgedNeeds)).toEqual([{ key: 'WEB-14', needsKey: 'API-9' }])
    expect(bodies[0].also).toEqual([{ releaseId: 'rel2', unpassedKeys: ['API-8'] }])
    expect(inNumberOrder(bodies[2].unpassedKeys)).toEqual(['WEB-15', 'WEB-16'])
    expect(byKey(bodies[2].acknowledgedNeeds)).toEqual([
      { key: 'WEB-13', needsKey: 'API-11' },
      { key: 'WEB-14', needsKey: 'API-9' },
    ])
    expect(bodies[2].also).toEqual([{ releaseId: 'rel2', unpassedKeys: ['API-8'] }])
  })

  it('AC8 TP-006: counts in total and per audience and area, areas tested, and the by-person summary', async () => {
    serve()
    const states = open(RELEASE_ROUTE)
    await shown(STK_KEYS)

    const totals = words(screen.getByTestId('ReleaseContents.Counts'))
    expect(totals).toMatch(counted(3, 'passed'))
    expect(totals).toMatch(counted(1, 'failed'))
    expect(totals).toMatch(counted(1, 'ready to re-test'))
    expect(totals).toMatch(counted(1, 'not tested'))
    expect(totals).toMatch(counted(2, 'to test'))
    expect(document.body).toHaveTextContent(/(?<!\d)2 of 3(?!\d)/)

    expect(audienceHeading('Customer')).toMatch(counted(1, 'passed'))
    expect(audienceHeading('Customer')).toMatch(counted(1, 'failed'))
    expect(audienceHeading('Customer')).toMatch(counted(1, 'ready to re-test'))
    expect(audienceHeading('Customer')).toMatch(counted(1, 'not tested'))
    expect(audienceHeading('Staff')).toMatch(counted(1, 'passed'))
    expect(audienceHeading('Staff')).toMatch(counted(2, 'to test'))
    expect(groupHeading('Customer', 'Payments')).toMatch(counted(1, 'passed'))
    expect(groupHeading('Customer', 'Payments')).toMatch(counted(1, 'failed'))
    expect(groupHeading('Staff', 'Accounts')).toMatch(counted(2, 'to test'))
    states.unmount()

    world.contents.rel1 = stk(V_PLAIN, owned())
    const { user } = open(RELEASE_ROUTE)
    await shown(STK_KEYS)
    const byPerson = screen.getByTestId('ReleaseContents.ByPerson')
    const person = (name: RegExp) => within(byPerson).getByRole('button', { name })
    const rowFor = (name: RegExp) => person(name).closest<HTMLElement>('tr, li') ?? person(name)

    expect(rowFor(/Nora/)).toHaveTextContent(/Payments|tested/i)
    expect(words(rowFor(/Nora/))).toMatch(counted(2, 'passed'))
    expect(words(rowFor(/Nora/))).toMatch(counted(1, 'failed'))
    expect(words(rowFor(/Nora/))).toMatch(counted(0, 'left'))
    expect(rowFor(/Milo/)).toHaveTextContent(/Accounts|in test/i)
    expect(words(rowFor(/Milo/))).toMatch(counted(2, 'passed'))
    expect(words(rowFor(/Milo/))).toMatch(counted(2, 'left'))

    await user.click(person(/Nora/))

    await shown(['STK-1', 'STK-2', 'STK-3'])
  })

  it('AC9 TP-007: filters by owner, area state, result and must-test, all kept in the address', async () => {
    serve()
    const { user, unmount } = open(RELEASE_ROUTE)
    await shown(STK_KEYS)
    const clear = (testId: string) => user.selectOptions(screen.getByTestId(testId), '')

    await choose(user, 'ReleaseContents.OwnerFilter', /^Mine/)
    await shown(['STK-1', 'STK-2', 'STK-3'])
    await choose(user, 'ReleaseContents.OwnerFilter', /^Nobody/)
    await shown(['STK-8'])
    await choose(user, 'ReleaseContents.OwnerFilter', /^Milo/)
    await shown(['STK-4', 'STK-5', 'STK-9', 'STK-10'])
    await clear('ReleaseContents.OwnerFilter')

    await choose(user, 'ReleaseContents.StateFilter', /^Tested/)
    await shown(['STK-1', 'STK-2', 'STK-3', 'STK-8'])
    await choose(user, 'ReleaseContents.StateFilter', /^In test/)
    await shown(['STK-4', 'STK-5', 'STK-9', 'STK-10'])
    await choose(user, 'ReleaseContents.StateFilter', /^To do/)
    await shown([])
    expect(screen.getByTestId('ReleaseContents.NoMatch')).toBeInTheDocument()
    await clear('ReleaseContents.StateFilter')

    await choose(user, 'ReleaseContents.ResultFilter', /^Failed/)
    await shown(['STK-2'])
    await choose(user, 'ReleaseContents.ResultFilter', /^Ready to re-test/)
    await shown(['STK-4'])
    await choose(user, 'ReleaseContents.ResultFilter', /^Not tested/)
    await shown(['STK-5'])
    await choose(user, 'ReleaseContents.ResultFilter', /^To test/)
    await shown(['STK-9', 'STK-10'])
    await choose(user, 'ReleaseContents.ResultFilter', /^Passed/)
    await shown(['STK-1', 'STK-3', 'STK-8'])

    await choose(user, 'ReleaseContents.OwnerFilter', /^Mine/)
    await choose(user, 'ReleaseContents.AudienceFilter', /^Customer/)
    await shown(['STK-1'])
    await waitFor(() => expect(address).toContain('?'))
    const passedAddress = address
    await clear('ReleaseContents.ResultFilter')
    await clear('ReleaseContents.AudienceFilter')
    await clear('ReleaseContents.OwnerFilter')

    await user.click(screen.getByTestId('ReleaseContents.MustTestFilter'))
    await shown(['STK-2', 'STK-5'])
    await choose(user, 'ReleaseContents.OwnerFilter', /^Mine/)
    await shown(['STK-2'])
    await waitFor(() => expect(address).not.toBe(passedAddress))
    const mustTestAddress = address
    unmount()

    const byResult = open(passedAddress)
    await shown(['STK-1'])
    expect(screen.getByTestId('ReleaseContents.OwnerFilter')).toHaveDisplayValue(/^Mine/)
    expect(screen.getByTestId('ReleaseContents.ResultFilter')).toHaveDisplayValue(/^Passed/)
    expect(screen.getByTestId('ReleaseContents.AudienceFilter')).toHaveDisplayValue(/^Customer/)
    byResult.unmount()

    open(mustTestAddress)
    await shown(['STK-2'])
    expect(screen.getByTestId('ReleaseContents.MustTestFilter')).toBeChecked()
    expect(screen.getByTestId('ReleaseContents.OwnerFilter')).toHaveDisplayValue(/^Mine/)
  })

  it('AC10 TP-008: area states read To do, In test and Tested, and Start testing makes the person the owner', async () => {
    const { put } = serve({
      contents: {
        rel1: stk({ 1: 'PASSED', 2: 'FAILED', 3: 'NOT_TESTED', 8: 'FAILED' }, [
          area(PAYMENTS, 'TESTED', NORA),
          area(ACCOUNTS, 'TO_DO'),
          area(null, 'TESTED'),
        ]),
      },
    })
    put.mockImplementation((async (path: string, body: ReleaseAreaInput) => {
      if (path !== '/releases/rel1/areas') throw new Error(`unmocked write: ${path}`)
      changeArea('rel1', body.areaId, { owner: NORA, startedAt: AT, testState: 'IN_TEST' })
      return aReleaseArea({ areaId: body.areaId, owner: NORA, startedAt: AT, testState: 'IN_TEST' })
    }) as never)
    const { user } = open(RELEASE_ROUTE)
    await shown(STK_KEYS)
    const chip = (audienceName: string, areaName: string) =>
      within(groupOf(audienceName, areaName)).getByTestId('ReleaseContents.AreaStateChip')

    expect(chip('Customer', 'Payments')).toHaveTextContent('Tested')
    expect(chip('No audience', 'No area')).toHaveTextContent('Tested')
    expect(chip('Customer', 'Accounts')).toHaveTextContent('To do')
    expect(chip('Staff', 'Accounts')).toHaveTextContent('To do')
    expect(screen.getAllByTestId('ReleaseContents.StartTestingButton')).toHaveLength(2)

    const start = () =>
      within(groupOf('Customer', 'Accounts')).getByTestId('ReleaseContents.StartTestingButton')
    await waitFor(() => expect(start()).toBeEnabled())
    await user.click(start())

    await waitFor(() => expect(chip('Customer', 'Accounts')).toHaveTextContent('In test'))
    expect(chip('Staff', 'Accounts')).toHaveTextContent('In test')
    expect(
      within(groupOf('Customer', 'Accounts')).getByTestId('ReleaseContents.OwnerSelect'),
    ).toHaveDisplayValue(/^(Me\b|Nora)/)
    expect(screen.queryByTestId('ReleaseContents.StartTestingButton')).not.toBeInTheDocument()
    expect(put.mock.calls).toHaveLength(1)
    const sent = put.mock.calls[0][1] as ReleaseAreaInput
    expect(sent).toEqual(expect.objectContaining({ areaId: ACCOUNTS.id, part: 1, name: null, started: true }))
    expect([null, NORA.id]).toContain(sent.ownerId)
  })

  it('AC11 TP-009: one press copies the passed keys, another the failed and ready-to-re-test ones, filtered or not', async () => {
    serve({ contents: { rel1: stk({ ...V_STATES, 9: 'PASSED', 10: 'PASSED' }, owned()) } })
    const { user } = open(RELEASE_ROUTE)
    await shown(STK_KEYS)
    await choose(user, 'ReleaseContents.ResultFilter', /^Not tested/)
    await shown(['STK-5'])
    const copied = async () => (await navigator.clipboard.readText()).split(/\s*,\s*/)

    await user.click(screen.getByTestId('ReleaseContents.CopyPassedButton'))

    await waitFor(async () =>
      expect(await copied()).toEqual(['STK-1', 'STK-3', 'STK-8', 'STK-9', 'STK-10']),
    )

    await user.click(screen.getByTestId('ReleaseContents.CopyFailedButton'))

    await waitFor(async () => expect(await copied()).toEqual(['STK-2', 'STK-4']))
  })

  it('AC20 TP-010: the list shows In production, and passed, failed and left in place of readiness', async () => {
    const row = (
      id: string,
      stack: { id: string; name: string },
      version: string,
      overrides: Partial<ReleaseSummary> = {},
    ) => aReleaseSummary({ id, stackId: stack.id, stackName: stack.name, version, ...overrides })
    const cutAt = { status: 'CUT', cutAt: AT, cutBy: MARA } as const
    serve({
      stacks: [openStack(BACKEND, 'rel2', '2.5.0'), openStack(FRONTEND, 'rel3', '3.2.0')],
      summaries: [
        row('rel2', BACKEND, '2.5.0'),
        row('rel1', BACKEND, '2.4.0', {
          ...cutAt,
          productionAt: AT,
          productionBy: NORA,
          testing: aReleaseTesting({ passed: 5, failed: 1, toTest: 2 }),
        }),
        row('rel0', BACKEND, '2.3.0', {
          status: 'CLOSED',
          cutAt: AT,
          cutBy: MARA,
          closedAt: AT,
          closedBy: NORA,
          testing: aReleaseTesting({ passed: 5, failed: 0, toTest: 2 }),
        }),
        row('rel3', FRONTEND, '3.2.0'),
        row('rel4', FRONTEND, '3.1.0', { ...cutAt, testing: aReleaseTesting({ toTest: 2 }) }),
      ],
    })
    open(RELEASES_ROUTE)
    await screen.findAllByTestId('Releases.Row')
    const rowNamed = (version: string) => {
      const found = screen
        .getAllByTestId('Releases.Row')
        .find((each) => within(each).getByTestId('Releases.Row.Version').textContent === version)
      if (!found) throw new Error(`no row for ${version}`)
      return within(found)
    }
    const countsIn = (version: string) => words(rowNamed(version).getByTestId('Releases.TestingCounts'))

    expect(rowNamed('2.4.0').getByTestId('Releases.Row.State')).toHaveTextContent('In production')
    expect(countsIn('2.4.0')).toMatch(counted(5, 'passed'))
    expect(countsIn('2.4.0')).toMatch(counted(1, 'failed'))
    expect(countsIn('2.4.0')).toMatch(counted(2, 'left'))
    expect(rowNamed('2.4.0').queryByTestId('Releases.Row.Readiness')).not.toBeInTheDocument()

    expect(rowNamed('2.3.0').getByTestId('Releases.Row.State')).toHaveTextContent('Closed')
    expect(countsIn('2.3.0')).toMatch(counted(5, 'passed'))
    expect(countsIn('2.3.0')).toMatch(counted(0, 'failed'))
    expect(countsIn('2.3.0')).toMatch(counted(2, 'left'))
    expect(rowNamed('2.3.0').queryByTestId('Releases.Row.Readiness')).not.toBeInTheDocument()

    expect(rowNamed('3.1.0').getByTestId('Releases.Row.State')).toHaveTextContent('Cut')
    expect(countsIn('3.1.0')).toMatch(counted(2, 'left'))

    expect(rowNamed('2.5.0').getByTestId('Releases.Row.Readiness')).toBeInTheDocument()
    expect(rowNamed('2.5.0').queryByTestId('Releases.TestingCounts')).not.toBeInTheDocument()
  })
})
