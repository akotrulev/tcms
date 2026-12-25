/**
 * Plan 044, task Q4: the web journeys J1–J5 and the screens' half of AC3
 * (`docs/specs/2026-12-20-area-packs-design.md` `## Experience`; test plan
 * `docs/test-plans/044-area-packs.md`, TP-001–006).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract
 * (and, for J3, the gateway's run by a `fetch` double). The doubles stand in for the server, so every
 * state they serve is staged, never decided here. Read-only to FE1 and FE2, which repair wiring only
 * (a label, a role or a control they chose differently from the spec).
 *
 * J2 and J4 start on the pack view's own route: the release page's "What to check" button is another
 * task's than the pack view. AC3 presses that button and checks where it leads.
 *
 * Where the spec names no control, these tests assume:
 * - `ReleaseContents.SheetStatus`, `.OpenSheetButton`, `.CopyPromptButton` and `.WriteSheetButton` are
 *   inside their area's `ReleaseContents.AreaGroup`;
 * - with no model key, "Write all on my key" is still there to press, and the prompt for a key holds a
 *   link named "Add your key" to `/account/ai`; a dialog closes on Escape;
 * - one `Pack.Entry` per issue, holding its key, its own controls and, while edited, its editor and a
 *   button named Save; the body's editor is a textbox holding the body;
 * - `Pack.OpenQuestions` has a list item per question or per issue;
 * - a redraft of a held entry asks in a dialog with Cancel and a button that says redraft or replace;
 * - the verdict drawer's third surface is a radio named "Evidence only";
 * - `StackSettings.ProcedureEditor` is the textbox or wraps it, is on the page without opening
 *   anything and is empty while the stack has no procedure; "Use the default" acts at once.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  PackEntry,
  PackEntryInput,
  PackIssue,
  PackWriteInput,
  PermissionKey,
  ReleaseContents,
  ReleaseIssue,
  ReleasePack,
  Stack,
  StackUpdate,
  TestVerdictInput,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aPackEntry,
  aPackIssue,
  aPackPrompt,
  aPackQuestion,
  aPackWriteResult,
  aProject,
  aProjectWorkflow,
  aRelease,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aReleasePack,
  aReleaseReadiness,
  aReleaseTesting,
  aServerAgent,
  aStack,
  aStatusRef,
  aTestVerdictSummary,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'

vi.setConfig({ testTimeout: 60_000 })

const RELEASE_ROUTE = '/projects/p1/releases/rel1'
const PACK_ROUTE = `${RELEASE_ROUTE}/pack`
const PAYMENTS_PACK_ROUTE = `${PACK_ROUTE}?area=a-pay&part=1`
const STACKS_ROUTE = '/projects/p1/settings/stacks'
const AT = '2026-12-22T09:00:00Z'
/** Longer than one poll of the AI work list, so a screen that waits for the poll is not too late. */
const AFTER_A_POLL = { timeout: 20_000 }
const MODEL_KEY = 'sk-ant-test-0000'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })

const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const CHECKOUT = { id: 'a-chk', name: 'Checkout' }

const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })

const PROMPTS: Record<string, string> = {
  'a-pay:1': '# Backend 2.4.0 — Payments, part 1\n\nRead the sheet with tcms_read_pack.',
  'a-pay:2': '# Backend 2.4.0 — Payments, part 2 of 2\n\nRead the sheet with tcms_read_pack.',
  'a-chk:1': '# Backend 2.4.0 — Checkout\n\nRead the sheet with tcms_read_pack.',
}

/** The spec's default procedure, its first and last steps. */
const DEFAULT_FIRST_STEP =
  'Read every entry of the sheet and each issue it names, comments included; write any missing entry.'
const DEFAULT_LAST_STEP =
  'Finish: evidence-only issues, assumptions with the tester\'s answers, deviations, what stays changed.'

// ── staged records ──────────────────────────────────────────────────────────

const released = (key: string, areaId: string, part = 1): ReleaseIssue =>
  aReleaseIssue({ key, title: `Card ${key}`, areaId, part, status: DONE, testState: 'TO_TEST' })

const share = (of: { id: string }, part: number, sheetWritten: number, sheetTotal: number) =>
  aReleaseArea({ areaId: of.id, part, sheetWritten, sheetTotal })

const cut = (issues: ReleaseIssue[], releaseAreas: ReleaseContents['releaseAreas']): ReleaseContents =>
  aReleaseContents({
    version: '2.4.0',
    status: 'CUT',
    cutAt: AT,
    cutBy: MILO,
    areas: [PAYMENTS, CHECKOUT],
    releaseAreas,
    issues,
    testing: aReleaseTesting({ toTest: issues.length }),
  })

/** Payments has two issues and Checkout one; none has a sheet. */
const unwritten = (): ReleaseContents =>
  cut(
    [released('PAY-1', PAYMENTS.id), released('PAY-2', PAYMENTS.id), released('CHK-1', CHECKOUT.id)],
    [share(PAYMENTS, 1, 0, 2), share(CHECKOUT, 1, 0, 1)],
  )

const sheet = (was: string) =>
  `**Was**\n${was}\n\n**Now**\nIt is put right.\n\n**Example**\nana@acme.test pays 10.50.\n\n`
  + '**Check**\n- The total is right (criterion 1).\n\n**Where to see it**\n1. Open the basket.'

const onThePack = (key: string, entry: PackEntry | null): PackIssue =>
  aPackIssue({ key, title: `Card ${key}`, entry })

const heldByMilo = (body: string, overrides: Partial<PackEntry> = {}) =>
  aPackEntry({ body, held: true, writtenBy: MILO, editedBy: MILO, ...overrides })

const paymentsPack = (issues: PackIssue[]): ReleasePack =>
  aReleasePack({ version: '2.4.0', areaId: PAYMENTS.id, areaName: PAYMENTS.name, issues })

const writingJob = (id: string, areaName: string, subjectKey: string): AiJob =>
  anAiJob({ id, kind: 'pack.write', title: `Write what to check: ${areaName}`, subjectId: 'rel1', subjectKey })

// ── the server double ───────────────────────────────────────────────────────

interface World {
  ai: boolean
  keys: PermissionKey[]
  contents: ReleaseContents
  /** By `<areaId>:<part>`. */
  packs: Record<string, ReleasePack>
  stacks: Stack[]
  jobs: AiJob[]
}

let world: World

const urlOf = (path: string) => new URL(path, 'http://tcms.test')

const partAsked = (url: URL) =>
  `${url.searchParams.get('areaId') ?? 'none'}:${url.searchParams.get('part')}`

function releaseRead(rest: string | undefined, url: URL): unknown {
  const { status, version, cutAt, cutBy, testing } = world.contents
  if (rest === undefined) return aRelease({ status, version, cutAt, cutBy, testing })
  if (rest === '/contents') return world.contents
  if (rest === '/readiness') return aReleaseReadiness({ releaseId: 'rel1', status })
  if (rest === '/pack') return world.packs[partAsked(url)]
  if (rest === '/pack/prompt') return aPackPrompt({ text: PROMPTS[partAsked(url)] })
  if (/^\/issues\/[^/]+\/verdicts$/.test(rest)) return []
  if (/^\/issues\/[^/]+\/cases$/.test(rest)) return aReleaseIssueCases()
  return undefined
}

function projectRead(rest: string, url: URL): unknown {
  if (rest === '/ai-jobs') {
    const state = url.searchParams.get('state')
    const items = world.jobs.filter((job) => state === null || job.state === state)
    return anAiJobPage({ items, total: items.length })
  }
  if (rest.startsWith('/ai-jobs/')) return world.jobs.find((job) => `/ai-jobs/${job.id}` === rest)
  if (rest === '/server-agent') return aServerAgent()
  if (rest === '/workflow') return aProjectWorkflow()
  if (rest === '/settings') return projectSettings({ projectId: 'p1', trackTime: false })
  if (rest === '/stacks') return world.stacks
  if (rest === '/members') return [MILO, NORA]
  if (rest === '/releases' || rest === '/labels' || rest === '/classification') return []
  return undefined
}

function read(path: string): unknown {
  const url = urlOf(path)
  const bare = url.pathname
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return world.ai ? anAssistStatus() : anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(world.keys, {}, url.searchParams.has('projectId') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })

  const release = /^\/releases\/rel1(\/.*)?$/.exec(bare)
  const project = /^\/projects\/p1(\/.+)$/.exec(bare)
  const body = release ? releaseRead(release[1], url) : project ? projectRead(project[1], url) : undefined
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

function serve(overrides: Partial<World> = {}) {
  world = {
    ai: true,
    keys: MEMBER_KEYS,
    contents: unwritten(),
    packs: {},
    stacks: [aStack({ openRelease: { id: 'rel2', version: '2.5.0', targetDate: null, status: 'OPEN' } })],
    jobs: [],
    ...overrides,
  }
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    get: vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never),
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    patch: vi.spyOn(api, 'patch').mockImplementation(refuse as never),
  }
}

/** What the server answers a person who asks for writing: the parts with an entry missing or marked. */
const acceptsWriting = (post: ReturnType<typeof serve>['post'], areaIds: string[]) =>
  post.mockImplementation((async (path: string) => {
    if (path !== '/releases/rel1/pack/write') throw new Error(`unmocked write: ${path}`)
    return aPackWriteResult({ parts: areaIds.map((areaId) => ({ areaId, part: 1 })) })
  }) as never)

function putOnThePack(key: string, change: Partial<PackIssue>): PackIssue {
  const pack = world.packs['a-pay:1']
  const issues = pack.issues.map((issue) => (issue.key === key ? { ...issue, ...change } : issue))
  world.packs['a-pay:1'] = { ...pack, issues }
  const changed = issues.find((issue) => issue.key === key)
  if (!changed) throw new Error(`no issue ${key} on the pack`)
  return changed
}

const moveJob = (jobId: string, to: Partial<AiJob>) => {
  world.jobs = world.jobs.map((job) => (job.id === jobId ? { ...job, ...to } : job))
}

const writeAllSheetsOf = (areaId: string) => {
  const releaseAreas = world.contents.releaseAreas.map((entry) =>
    entry.areaId === areaId ? { ...entry, sheetWritten: entry.sheetTotal } : entry,
  )
  world.contents = { ...world.contents, releaseAreas }
}

const JOBS = {
  'aj-pay': { areaId: PAYMENTS.id, areaName: PAYMENTS.name, total: 2 },
  'aj-chk': { areaId: CHECKOUT.id, areaName: CHECKOUT.name, total: 1 },
} as const

const isJob = (id: string): id is keyof typeof JOBS => Object.hasOwn(JOBS, id)

/**
 * The gateway's run of a waiting job. The first job run has finished by the next read, a later one is
 * still writing.
 */
function gatewayRuns() {
  const sent: SentRequest[] = []
  const jobs: (keyof typeof JOBS)[] = []
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const id = /^\/api\/assist\/jobs\/([^/]+)\/run$/.exec(String(input))?.[1]
    if (!id || !isJob(id)) throw new Error(`unmocked fetch: ${String(input)}`)
    sent.push(recording(input, init))
    jobs.push(id)
    const ran = { waitingReason: null, payer: 'PERSON', paidBy: NORA, startedAt: AT } as const
    if (jobs.length === 1) {
      moveJob(id, { ...ran, state: 'DONE', finishedAt: AT })
      writeAllSheetsOf(JOBS[id].areaId)
    } else {
      moveJob(id, { ...ran, state: 'RUNNING' })
    }
    return new Response(null, { status: 202 })
  })
  return { sent, jobs }
}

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

function open(route: string) {
  const view = render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={NORA.id}>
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

/** Waits for the control to be there and usable: a permission gate draws a new node as it opens. */
async function press(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled())
  await user.click(control())
}

function areaGroup(areaName: string, part?: number): HTMLElement {
  const found = screen.getAllByTestId('ReleaseContents.AreaGroup').find(
    (group) =>
      within(group).queryByRole('heading', { name: new RegExp(`^${areaName} ·`) }) !== null
      && (part === undefined || group.textContent?.includes(`part ${part} of`)),
  )
  if (!found) throw new Error(`no group for ${areaName}`)
  return found
}

const inArea = (areaName: string, testId: string, part?: number) =>
  within(areaGroup(areaName, part)).getByTestId(testId)

function releaseRow(key: string): HTMLElement {
  const found = screen
    .getAllByTestId('ReleaseContents.IssueRow')
    .find((row) => row.textContent?.includes(key))
  if (!found) throw new Error(`no row for ${key}`)
  return found
}

function packEntry(key: string): HTMLElement {
  const found = screen.getAllByTestId('Pack.Entry').find((entry) => entry.textContent?.includes(key))
  if (!found) throw new Error(`no entry for ${key}`)
  return found
}

function editorHolding(text: string): HTMLElement {
  const found = screen
    .getAllByRole('textbox')
    .find((box) => box instanceof HTMLTextAreaElement && box.value.includes(text))
  if (!found) throw new Error(`no editor holds “${text}”`)
  return found
}

function procedureEditor(): HTMLElement {
  const at = screen.getByTestId('StackSettings.ProcedureEditor')
  if (at instanceof HTMLTextAreaElement) return at
  const box = within(at)
    .getAllByRole('textbox')
    .find((each) => !each.hasAttribute('readonly'))
  if (!box) throw new Error('the procedure has no editor')
  return box
}

/** The page's words, what stands in its textboxes included. */
const onScreen = () =>
  [
    document.body.textContent,
    ...screen.queryAllByRole('textbox').map((box) => (box instanceof HTMLTextAreaElement ? box.value : '')),
  ]
    .join(' ')
    .replace(/\s+/g, ' ')

const copied = (text: string) =>
  waitFor(async () => expect(await navigator.clipboard.readText()).toBe(text))

beforeEach(() => {
  vi.restoreAllMocks()
  address = ''
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('Area packs (plan 044)', () => {
  it('J1 TP-001 AC11: a tester copies an area’s prompt from the release page', async () => {
    const { get, post, put, patch } = serve({
      contents: cut(
        [released('PAY-1', PAYMENTS.id, 1), released('PAY-2', PAYMENTS.id, 2), released('CHK-1', CHECKOUT.id)],
        [share(PAYMENTS, 1, 1, 1), share(PAYMENTS, 2, 1, 1), share(CHECKOUT, 1, 1, 1)],
      ),
    })
    const { user } = open(RELEASE_ROUTE)
    await waitFor(() =>
      expect(inArea('Payments', 'ReleaseContents.SheetStatus', 2)).toHaveTextContent(/written 1 of 1/i),
    )

    await press(user, () => inArea('Payments', 'ReleaseContents.CopyPromptButton', 2))

    await copied('# Backend 2.4.0 — Payments, part 2 of 2\n\nRead the sheet with tcms_read_pack.')
    const prompts = get.mock.calls
      .map(([path]) => urlOf(String(path)))
      .filter((url) => url.pathname === '/releases/rel1/pack/prompt')
    expect(prompts.map(partAsked)).toContain('a-pay:2')
    expect([...post.mock.calls, ...put.mock.calls, ...patch.mock.calls]).toEqual([])
  })

  it('J2 TP-002 AC16 AC17: a tester reads a part’s sheets, records a verdict with Evidence only and sees the open questions together', async () => {
    const asked = (question: string, assume: string) => aPackQuestion({ question, assume })
    const { put } = serve({
      contents: cut(
        [released('PAY-1', PAYMENTS.id), released('PAY-2', PAYMENTS.id), released('PAY-3', PAYMENTS.id)],
        [share(PAYMENTS, 1, 3, 3)],
      ),
      packs: {
        'a-pay:1': paymentsPack([
          onThePack(
            'PAY-1',
            aPackEntry({
              body: sheet('The basket forgot a voucher.'),
              questions: [asked('Does a voucher outlive a sign-out?', 'It is kept for a day.')],
            }),
          ),
          onThePack(
            'PAY-2',
            aPackEntry({
              body: sheet('The build skipped the currency check.'),
              questions: [asked('Which currencies count?', 'Only euro and lev.')],
            }),
          ),
          onThePack('PAY-3', aPackEntry({ body: sheet('The receipt had no date.') })),
        ]),
      },
    })
    put.mockImplementation((async (path: string, body: TestVerdictInput) => {
      if (path !== '/releases/rel1/issues/PAY-2/verdict') throw new Error(`unmocked write: ${path}`)
      const verdict = aTestVerdictSummary({
        version: '2.4.0',
        result: body.result,
        checked: body.checked ?? null,
        recordedBy: NORA,
      })
      const issues = world.contents.issues.map((issue) =>
        issue.key === 'PAY-2' ? { ...issue, testState: 'PASSED' as const, verdict } : issue,
      )
      world.contents = { ...world.contents, issues, testing: aReleaseTesting({ passed: 1, toTest: 2 }) }
      putOnThePack('PAY-2', { testState: 'PASSED' })
      return issues.find((issue) => issue.key === 'PAY-2')
    }) as never)
    const pack = open(PAYMENTS_PACK_ROUTE)

    await waitFor(() => expect(screen.getAllByTestId('Pack.Entry')).toHaveLength(3))
    expect(packEntry('PAY-1')).toHaveTextContent('The basket forgot a voucher.')
    expect(packEntry('PAY-1')).toHaveTextContent('Where to see it')
    const questions = screen.getByTestId('Pack.OpenQuestions')
    const lineAsking = (question: string) =>
      within(questions)
        .getAllByRole('listitem')
        .find((item) => item.textContent?.includes(question))
    expect(lineAsking('Does a voucher outlive a sign-out?')).toHaveTextContent('PAY-1')
    expect(lineAsking('Does a voucher outlive a sign-out?')).toHaveTextContent('It is kept for a day.')
    expect(lineAsking('Which currencies count?')).toHaveTextContent('PAY-2')
    expect(lineAsking('Which currencies count?')).toHaveTextContent('Only euro and lev.')
    expect(questions).not.toHaveTextContent('PAY-3')

    await press(pack.user, () => within(packEntry('PAY-2')).getByTestId('Pack.RecordButton'))
    const drawer = within(await screen.findByRole('dialog'))
    await pack.user.click(drawer.getByRole('radio', { name: /^passed/i }))
    await pack.user.click(drawer.getByRole('radio', { name: /^evidence only/i }))
    await press(pack.user, () => screen.getByTestId('Verdict.SaveButton'))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await waitFor(() => expect(packEntry('PAY-2')).toHaveTextContent('Passed'))
    expect(put.mock.calls).toHaveLength(1)
    expect(put.mock.calls[0][1]).toEqual(expect.objectContaining({ result: 'PASS', checked: 'EVIDENCE' }))
    pack.unmount()

    open(RELEASE_ROUTE)
    await waitFor(() => expect(releaseRow('PAY-2')).toHaveTextContent('Evidence'))
  })

  it('J3 TP-003 AC2: Write all on my key runs the waiting jobs', async () => {
    const { post } = serve({
      jobs: [writingJob('aj-pay', 'Payments', 'a-pay:1'), writingJob('aj-chk', 'Checkout', 'a-chk:1')],
    })
    acceptsWriting(post, [PAYMENTS.id, CHECKOUT.id])
    const gateway = gatewayRuns()
    const status = (areaName: string) => inArea(areaName, 'ReleaseContents.SheetStatus')
    const writeAll = () => screen.getByTestId('ReleaseContents.WriteAllButton')
    const keyless = open(RELEASE_ROUTE)

    for (const areaName of ['Payments', 'Checkout']) {
      await waitFor(() => expect(status(areaName)).toHaveTextContent(/waiting/i))
      expect(status(areaName)).toHaveTextContent('No server agent is set up')
    }
    await press(keyless.user, writeAll)

    expect(await screen.findByRole('link', { name: /add your key/i })).toHaveAttribute('href', '/account/ai')
    await keyless.user.keyboard('{Escape}')
    await press(keyless.user, () => inArea('Payments', 'ReleaseContents.CopyPromptButton'))
    await copied('# Backend 2.4.0 — Payments, part 1\n\nRead the sheet with tcms_read_pack.')
    expect(gateway.sent).toEqual([])
    keyless.unmount()
    post.mockClear()

    saveModelKey(NORA.id, {
      key: MODEL_KEY,
      provider: 'anthropic',
      model: 'claude-sonnet-5-5',
      remembered: false,
    })
    const keyed = open(RELEASE_ROUTE)
    await press(keyed.user, writeAll)

    await waitFor(() => expect(gateway.sent).toHaveLength(2), AFTER_A_POLL)
    expect([...gateway.jobs].sort()).toEqual(['aj-chk', 'aj-pay'])
    for (const request of gateway.sent) {
      expect(request.method).toBe('POST')
      expect(request.headers['x-model-key']).toBe(MODEL_KEY)
      expect(JSON.parse(request.body)).toEqual({ projectId: 'p1' })
    }
    const asked = post.mock.calls.filter(([path]) => path === '/releases/rel1/pack/write')
    expect(asked.length).toBeGreaterThan(0)
    const everyPart = asked[0][1] as PackWriteInput
    expect([everyPart.part, everyPart.areaId, everyPart.keys, everyPart.redraft].filter(Boolean)).toEqual([])

    const [finished, writing] = gateway.jobs.map((id) => JOBS[id])
    await waitFor(
      () =>
        expect(status(finished.areaName)).toHaveTextContent(`Written ${finished.total} of ${finished.total}`),
      AFTER_A_POLL,
    )
    await waitFor(() => expect(status(writing.areaName)).toHaveTextContent(/writing/i), AFTER_A_POLL)
  })

  it('J4 TP-004 AC5 AC7: edits an entry, is told another saved first and keeps what was typed; a redraft of a held entry asks first', async () => {
    drivingAFailedWrite()
    const question = aPackQuestion({ question: 'Are refunds rounded too?', assume: 'Yes, to the cent.' })
    const { put, post } = serve({
      contents: cut([released('PAY-1', PAYMENTS.id), released('PAY-3', PAYMENTS.id)], [share(PAYMENTS, 1, 2, 2)]),
      packs: {
        'a-pay:1': paymentsPack([
          onThePack(
            'PAY-1',
            heldByMilo(sheet('The total was a cent short.'), { questions: [question], lockVersion: 3 }),
          ),
          onThePack('PAY-3', heldByMilo(sheet('The receipt had no date.'))),
        ]),
      },
    })
    acceptsWriting(post, [PAYMENTS.id])
    put.mockImplementation((async (path: string, body: PackEntryInput) => {
      if (path !== '/releases/rel1/issues/PAY-1/sheet') throw new Error(`unmocked write: ${path}`)
      return putOnThePack('PAY-1', {
        entry: aPackEntry({
          body: body.body,
          questions: body.questions,
          evidenceOnly: body.evidenceOnly,
          held: true,
          writtenBy: NORA,
          editedBy: NORA,
          lockVersion: 5,
        }),
      })
    }) as never)
    put.mockImplementationOnce((async () => {
      putOnThePack('PAY-1', {
        entry: heldByMilo(sheet('Milo saw the total rounded down.'), { questions: [question], lockVersion: 4 }),
      })
      throw new ApiError(
        409, 'Somebody else saved this entry.', null, null, null, null, null, null, null, 'entry-changed',
      )
    }) as never)
    const { user } = open(PAYMENTS_PACK_ROUTE)
    await waitFor(() => expect(screen.getAllByTestId('Pack.Entry')).toHaveLength(2))
    const save = () => within(packEntry('PAY-1')).getByRole('button', { name: /^save/i })

    await press(user, () => within(packEntry('PAY-1')).getByTestId('Pack.EditButton'))
    await user.type(
      await waitFor(() => editorHolding('The total was a cent short.')),
      '\nNora adds: check a refund.',
    )
    await press(user, save)

    await waitFor(() => expect(document.body).toHaveTextContent('Milo saw the total rounded down.'))
    expect(editorHolding('Nora adds: check a refund.')).toBeInTheDocument()
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        body: expect.stringContaining('Nora adds: check a refund.'),
        questions: [question],
        evidenceOnly: false,
        lockVersion: 3,
      }),
    )

    await press(user, save)

    await waitFor(() => expect(packEntry('PAY-1')).toHaveTextContent(/edited by\W*Nora/i))
    expect(packEntry('PAY-1')).toHaveTextContent('Nora adds: check a refund.')
    expect(put.mock.calls).toHaveLength(2)
    expect(put.mock.calls[1][1]).toEqual(expect.objectContaining({ lockVersion: 4 }))

    const redraft = () => within(packEntry('PAY-3')).getByTestId('Pack.RedraftButton')
    await press(user, redraft)
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: /cancel/i }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(post.mock.calls).toEqual([])

    await press(user, redraft)
    expect(post.mock.calls).toEqual([])
    await user.click(
      within(await screen.findByRole('dialog')).getByRole('button', { name: /redraft|replace/i }),
    )

    await waitFor(() => expect(post.mock.calls).toHaveLength(1))
    expect(post.mock.calls[0][0]).toBe('/releases/rel1/pack/write')
    expect(post.mock.calls[0][1]).toEqual(expect.objectContaining({ keys: ['PAY-3'] }))
    expect((post.mock.calls[0][1] as PackWriteInput).redraft ?? false).toBe(false)
  })

  it('J5 TP-005 AC13: a Manager sets and clears a stack’s procedure', async () => {
    const own = 'Follow docs/testing.md in this repository.'
    const { patch } = serve({ keys: MANAGER_KEYS, stacks: [aStack({ testProcedure: null })] })
    patch.mockImplementation((async (path: string, body: StackUpdate) => {
      if (path !== '/stacks/st1') throw new Error(`unmocked write: ${path}`)
      world.stacks = [aStack({ testProcedure: body.testProcedure ?? null })]
      return world.stacks[0]
    }) as never)
    const { user } = open(STACKS_ROUTE)

    await waitFor(() => expect(procedureEditor()).toHaveValue(''))
    expect(onScreen()).toContain(DEFAULT_FIRST_STEP)
    expect(onScreen()).toContain(DEFAULT_LAST_STEP)

    await user.type(procedureEditor(), own)
    await press(user, () => screen.getByTestId('StackSettings.ProcedureSaveButton'))

    await waitFor(() => expect(onScreen()).not.toContain(DEFAULT_LAST_STEP))
    expect(procedureEditor()).toHaveValue(own)
    expect(patch.mock.calls[0][1]).toEqual({ name: 'Backend', testProcedure: own })

    await press(user, () => screen.getByTestId('StackSettings.ProcedureResetButton'))

    await waitFor(() => expect(onScreen()).toContain(DEFAULT_LAST_STEP))
    expect(procedureEditor()).toHaveValue('')
    expect(patch.mock.calls).toHaveLength(2)
    expect(patch.mock.calls[1][1]).toEqual({ name: 'Backend', testProcedure: null })
  })

  it('AC3 TP-006: with AI off no Write, Write all or waiting state is shown, and Copy prompt and What to check stay', async () => {
    const { post } = serve({
      ai: false,
      contents: cut(
        [released('PAY-1', PAYMENTS.id), released('PAY-2', PAYMENTS.id), released('CHK-1', CHECKOUT.id)],
        [share(PAYMENTS, 1, 0, 2), share(CHECKOUT, 1, 1, 1)],
      ),
      packs: { 'a-pay:1': paymentsPack([onThePack('PAY-1', null), onThePack('PAY-2', null)]) },
      /* Queued before AI was switched off: still listed, and not to be shown. */
      jobs: [writingJob('aj-pay', 'Payments', 'a-pay:1')],
    })
    const { user } = open(RELEASE_ROUTE)

    for (const areaName of ['Payments', 'Checkout']) {
      await waitFor(() => expect(inArea(areaName, 'ReleaseContents.CopyPromptButton')).toBeEnabled())
      expect(inArea(areaName, 'ReleaseContents.OpenSheetButton')).toBeInTheDocument()
    }
    expect(screen.queryByTestId('ReleaseContents.WriteSheetButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.WriteAllButton')).not.toBeInTheDocument()
    for (const state of screen.queryAllByTestId('ReleaseContents.SheetStatus')) {
      expect(state).not.toHaveTextContent(/waiting|writing/i)
    }
    expect(document.body).not.toHaveTextContent('No server agent is set up')

    await press(user, () => inArea('Payments', 'ReleaseContents.CopyPromptButton'))
    await copied('# Backend 2.4.0 — Payments, part 1\n\nRead the sheet with tcms_read_pack.')
    await press(user, () => inArea('Payments', 'ReleaseContents.OpenSheetButton'))

    await waitFor(() => expect(screen.getAllByTestId('Pack.Entry')).toHaveLength(2))
    expect(urlOf(address).pathname).toBe(PACK_ROUTE)
    expect(urlOf(address).searchParams.get('area')).toBe('a-pay')
    expect(urlOf(address).searchParams.get('part')).toBe('1')
    expect(screen.getByTestId('Pack.CopyPromptButton')).toBeInTheDocument()
    expect(screen.queryByTestId('Pack.WritingBanner')).not.toBeInTheDocument()
    expect(post.mock.calls).toEqual([])
  })
})
