/**
 * Plan 049, task Q6: Home's web journeys J1–J3 and AC1's screen half
 * (`docs/specs/2026-12-20-what-happened-design.md` `## Experience` and `## Acceptance criteria`; test plan
 * `docs/test-plans/049-what-happened.md`, TP-001–005). The keys, groups, dates and figures are the literals of
 * `docs/test-cases/049-what-happened.md`, TC-HOME-001–007 (W-SPLIT, W-D, W-T).
 *
 * Written before Home exists: the app's own router at `/` and `/projects`, controls found by the spec's test
 * ids, the API played by `api` doubles that `contractDoubles` checks against the contract, the gateway's run
 * by a `fetch` double. The doubles stand in for the server, so every state they serve is staged. ~~Read-only to
 * FE1 (`AC1`, `J1`, `J3 done`) and FE2 (`J2`, `J3 share`).~~ → plan 051 D7: Home is split, so `AC1`, `J1` and
 * the last part of `J2` now read what waits on Today (`/`, `GET /home/today`), and the digest, Done and AI share
 * on `/activity`. Below, `Home.NeedsYou*` names are history.
 *
 * Where neither the spec nor the cases name a control or a wording, these tests assume:
 * - `Home.NeedsYou`, `Home.Digest`, `Home.InProgress`, `Home.Done` and `Home.AiShare` are on the regions,
 *   `Home.NeedsYouRow` on each item, which is a link or holds one and names its issue's key and title;
 * - an `AI_WAITING` row links to its project's AI work page, where the waiting job is listed;
 * - `Home.SinceFilter` holds one button each for Today, 7 days and 30 days;
 * - `Home.ProjectFilter` is a native select whose option values are project ids, and `""` for every project;
 * - each line of Done is a list item, an issue's naming its key;
 * - the key prompt is a link to the AI key whose name reads "add … key", and Escape closes it if it is a
 *   dialog;
 * - dates are written by the shared formatter (`yyyy-mm-dd`) and figures as whole percents (`33%`);
 * - in the AI share, each count stands beside its word (AI, people, automatic) and each project has a row or
 *   a list item naming its key.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  AiShare,
  AiWorkDone,
  ChangeCounts,
  Digest,
  DoneItem,
  HomePeriod,
  Issue,
  NeedsYouItem,
  Project,
  ProjectAiShare,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aChangeCounts,
  aDigest,
  aDoneItem,
  aHomeActivity,
  aHomeActor,
  aTodayItem,
  aNeedsYouItem,
  aProject,
  aProjectAiShare,
  aProjectWorkflow,
  aRefinement,
  aShareWeek,
  aStack,
  aStatusRef,
  aToday,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAiShare,
  anAiWorkDone,
  anAssistStatus,
  anIssue,
  anIssueType,
  projectSettings,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'

vi.setConfig({ testTimeout: 60_000 })

/** Longer than one poll of the AI work list, and than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

/** The server's now and where each period starts (W-D). */
const NOW = '2027-01-20T09:00:00Z'
const FROM: Record<HomePeriod, string> = {
  '1d': '2027-01-20T00:00:00Z',
  '7d': '2027-01-14T00:00:00Z',
  '30d': '2026-12-22T00:00:00Z',
}
const MODEL_KEY = 'sk-ant-test-0000'
const REQUEST_PATH = '/projects/p1/digest/request'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })

const project = (id: string, key: string, name: string) => aProject({ id, key, name })
const HM = project('p1', 'HM', 'Home market')
const HD = project('p1', 'HD', 'Help desk')
const QT = project('p2', 'QT', 'Quote tool')

// ── staged records ──────────────────────────────────────────────────────────

const waitingIssue = (
  kind: NeedsYouItem['kind'],
  owner: NeedsYouItem['owner'],
  issueKey: string,
  title: string,
  since: string,
) => aNeedsYouItem({ kind, owner, issueKey, title, since, projectKey: 'HM', releaseId: null })

const HM_4 = waitingIssue('ISSUE_BLOCKED', 'YOU', 'HM-4', 'Archive old statements', '2026-12-16T09:00:00Z')
const HM_1 = waitingIssue('VERDICT_FAILED', 'YOU', 'HM-1', 'Import supplier invoices', '2026-12-16T09:05:00Z')
const HM_3 = waitingIssue('ISSUE_BLOCKED', 'ANYONE', 'HM-3', 'Export to accounting', '2026-12-16T09:10:00Z')

/** W-SPLIT as Nora reads it, oldest first. HM-2 is Milo's, so the server never lists it to her. */
const SPLIT = [HM_4, { ...HM_1, releaseId: 'rel1' }, HM_3]

const issueNamed = (item: NeedsYouItem): Issue =>
  anIssue({ key: item.issueKey ?? '', title: item.title, projectKey: item.projectKey })

const inHd = { projectId: 'p1', projectKey: 'HD' }
const inQt = { projectId: 'p2', projectKey: 'QT' }

const done = (at: string, overrides: Partial<DoneItem>) =>
  aDoneItem({ at, issueKey: null, by: aHomeActor({ user: MILO }), ...overrides })

const finished = (issueKey: string, at: string, overrides: Partial<DoneItem> = {}) =>
  done(at, { ...inHd, issueKey, title: `Ticket ${issueKey.slice(-1)} of the desk`, ...overrides })

/** Newest first, as served. HD-1 to HD-6 are W-D's; the other project holds the other five kinds. */
const DONE_ITEMS = [
  finished('HD-6', '2027-01-20T00:00:00Z', { withAi: true }),
  done('2027-01-20T00:00:00Z', { ...inQt, issueKey: 'QT-1', title: 'Price a renewal' }),
  finished('HD-5', '2027-01-19T23:59:59Z', { withAi: true, by: aHomeActor({ kind: 'ASSISTANT', user: NORA }) }),
  done('2027-01-19T15:00:00Z', { ...inQt, kind: 'RELEASE_CUT', title: 'Web 2.4.0', releaseId: 'rel1' }),
  done('2027-01-16T11:00:00Z', { ...inQt, kind: 'TEST_RUN', title: 'Nightly regression', testRunId: 'tr1' }),
  finished('HD-4', '2027-01-14T00:00:00Z', { by: aHomeActor({ kind: 'PULL_REQUEST', user: null }) }),
  finished('HD-3', '2027-01-13T23:59:59Z', { withAi: true, by: aHomeActor({ kind: 'SERVER_AGENT', user: null }) }),
  done('2027-01-10T10:00:00Z', { ...inQt, kind: 'RUNBOOK_RUN', title: 'Sign-in checks', runId: 'rr1' }),
  done('2027-01-08T13:00:00Z', { ...inQt, kind: 'FINDING_LOGGED', title: 'Totals are rounded twice', findingId: 'f1' }),
  done('2027-01-02T16:00:00Z', { ...inQt, kind: 'RELEASE_CLOSED', title: 'Mobile 1.9', releaseId: 'rel2' }),
  finished('HD-2', '2026-12-22T00:00:00Z', { by: aHomeActor({ kind: 'CI', user: null }) }),
  finished('HD-1', '2026-12-21T23:59:59Z'),
]

const REFINED = anAiWorkDone({ ...inQt, jobKind: 'story.refine', count: 37 })

const DIGEST_BODY = 'HM-1 was finished by Milo. Release 2.4.0 is being tested: 1 passed, 1 failed.'

const DIGEST = aDigest({
  projectKey: 'HM',
  body: DIGEST_BODY,
  periodFrom: FROM['7d'],
  periodTo: NOW,
  writtenAt: NOW,
  payer: 'PERSON',
  writtenBy: NORA,
})

const counts = (ai: number, people: number, automatic: number, percent: number): ChangeCounts =>
  aChangeCounts({ ai, people, automatic, percent })

/** The 12 Mondays that end with the week of `NOW`, oldest first. */
const weeksOf = (of: (index: number) => ChangeCounts) =>
  Array.from({ length: 12 }, (_, index) =>
    aShareWeek({ weekStart: new Date(Date.UTC(2026, 10, 2 + index * 7)).toISOString().slice(0, 10), counts: of(index) }),
  )

/** Staged so that each of the 12 bars can be told apart; the cases give the 30-day figures only. */
const WEEK_PERCENTS = [41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52]

const HM_SHARE = aProjectAiShare({
  projectKey: 'HM',
  last30Days: counts(1, 6, 1, 13),
  weeks: weeksOf((index) => (index === 11 ? counts(1, 6, 1, 13) : aChangeCounts())),
  baseline: { day: 8, counts: null },
})

const QT_SHARE = aProjectAiShare({
  ...inQt,
  last30Days: counts(3, 1, 0, 75),
  weeks: weeksOf((index) => (index === 11 ? counts(3, 1, 0, 75) : aChangeCounts())),
  baseline: { day: null, counts: counts(3, 1, 0, 75) },
})

const EVERY_PROJECT_SHARE = anAiShare({
  last30Days: counts(4, 7, 1, 33),
  weeks: weeksOf((index) => counts(WEEK_PERCENTS[index], 100 - WEEK_PERCENTS[index], 0, WEEK_PERCENTS[index])),
  projects: [HM_SHARE, QT_SHARE],
})

const shareOfOne = (share: ProjectAiShare): AiShare =>
  anAiShare({ last30Days: share.last30Days, weeks: share.weeks, projects: [share] })

const digestJob = () =>
  anAiJob({
    kind: 'digest.write',
    title: 'Digest — HM',
    waitingReason: 'NEEDS_A_PERSON',
    requestedBy: NORA,
    createdAt: NOW,
  })

/** What the asker reads while her job waits for a key. */
const WAITING_ITEM = aNeedsYouItem({
  kind: 'AI_WAITING',
  projectKey: 'HM',
  title: 'Digest — HM',
  since: NOW,
  issueKey: null,
  releaseId: null,
  waitingReason: 'NEEDS_A_PERSON',
})

const RUNNING: Partial<AiJob> = { state: 'RUNNING', waitingReason: null, payer: 'PERSON', paidBy: NORA, startedAt: NOW }
const FINISHED_JOB: Partial<AiJob> = { ...RUNNING, state: 'DONE', finishedAt: NOW }

/** What waits, as Today serves it: the first of the reader's is next. */
function todayOf(items: NeedsYouItem[]) {
  const waiting = items.map((item) => aTodayItem({ ...item }))
  const yours = waiting.filter((item) => item.owner === 'YOU')
  const open = waiting.filter((item) => item.owner === 'ANYONE')
  const nextUp = yours[0] ?? open[0] ?? null
  return aToday({
    nextUp,
    yours: yours.filter((item) => item !== nextUp),
    open: open.filter((item) => item !== nextUp),
    yoursTotal: yours.length,
    openTotal: open.length,
  })
}

// ── the server double ───────────────────────────────────────────────────────

interface World {
  projects: Project[]
  ai: boolean
  needsYou: NeedsYouItem[]
  issues: Record<string, Issue | undefined>
  done: DoneItem[]
  aiWork: AiWorkDone[]
  digests: Digest[]
  jobs: AiJob[]
}

let world: World

function projectRead(rest: string, url: URL): unknown {
  switch (rest) {
    case '/ai-jobs': {
      const { kind, state } = Object.fromEntries(url.searchParams)
      const items = world.jobs.filter((job) => (!kind || job.kind === kind) && (!state || job.state === state))
      return anAiJobPage({ items, total: items.length })
    }
    case '/ai-proposals':
      return { items: [], page: 0, size: 20, total: 0 }
    case '/workflow':
      return aProjectWorkflow({ statuses: [aStatusRef()], types: [anIssueType()] })
    case '/settings':
      return projectSettings({ trackTime: false })
    case '/stacks':
      return [aStack()]
    case '/members':
      return [NORA]
    case '/classification':
    case '/area-proposals':
    case '/releases':
    case '/labels':
      return []
    default:
      return world.jobs.find((job) => `/ai-jobs/${job.id}` === rest)
  }
}

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const bare = url.pathname
  const only = url.searchParams.get('projectId')
  const inView = <T extends { projectId: string }>(items: T[]) =>
    items.filter((item) => only === null || item.projectId === only)

  if (bare === '/home/today') {
    const waiting = world.jobs.some((job) => job.state === 'WAITING') ? [WAITING_ITEM] : []
    return todayOf(inView([...world.needsYou, ...waiting]))
  }
  if (bare === '/home/activity') {
    const since = (url.searchParams.get('since') ?? '7d') as HomePeriod
    const inPeriod = inView(world.done).filter((item) => Date.parse(item.at) >= Date.parse(FROM[since]))
    return aHomeActivity({
      from: FROM[since],
      to: NOW,
      done: inPeriod,
      doneTotal: inPeriod.length,
      aiWork: since === '1d' ? [] : inView(world.aiWork),
      digests: inView(world.digests),
    })
  }
  if (bare === '/home/ai-share') {
    if (only === 'p1') return shareOfOne(HM_SHARE)
    if (only === 'p2') return shareOfOne(QT_SHARE)
    return EVERY_PROJECT_SHARE
  }
  if (bare === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(MEMBER_KEYS, {}, only)
  if (bare === '/projects') return world.projects
  if (bare === '/issues') return []

  const found = world.projects.find((each) => bare === `/projects/${each.id}`)
  if (found) return found

  const issueKey = /^\/issues\/([^/]+)$/.exec(bare)?.[1]
  if (issueKey) {
    const issue = world.issues[issueKey]
    if (!issue) throw new ApiError(404, 'Not Found')
    return issue
  }
  if (/^\/issues\/[^/]+\/refinement$/.test(bare)) return aRefinement()
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases|case-suggestions)$/.test(bare)) return []

  const rest = /^\/projects\/p[12](\/.+)$/.exec(bare)?.[1]
  const body = rest ? projectRead(rest, url) : undefined
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

/** Stores one job; asked again while it is open, answers the same one. */
function requestDigest(): AiJob {
  if (world.jobs.length === 0) world.jobs = [digestJob()]
  return world.jobs[0]
}

function serve(overrides: Partial<World> = {}) {
  world = {
    projects: [HM, QT],
    ai: false,
    needsYou: [],
    issues: {},
    done: [],
    aiWork: [],
    digests: [],
    jobs: [],
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
    if (path === REQUEST_PATH) return requestDigest()
    throw new Error(`unmocked write: ${path}`)
  }) as never)
  post.mockClear()
  return { post }
}

const moveJob = (jobId: string, to: Partial<AiJob>) => {
  world.jobs = world.jobs.map((job) => (job.id === jobId ? { ...job, ...to } : job))
}

/** The gateway claims the job it is asked to run; the test says when the run ends. */
function gatewayRuns() {
  const sent: SentRequest[] = []
  const jobs: string[] = []
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const id = /^\/api\/assist\/jobs\/([^/]+)\/run$/.exec(String(input))?.[1]
    if (!id) throw new Error(`unmocked fetch: ${String(input)}`)
    sent.push(recording(input, init))
    jobs.push(id)
    moveJob(id, RUNNING)
    return new Response(null, { status: 202 })
  })
  return { sent, jobs }
}

const holdMyKey = () =>
  saveModelKey(NORA.id, { key: MODEL_KEY, provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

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

/** Waits for the control to be there and usable: a permission gate draws a new node as it opens. */
async function press(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled(), ARRIVES)
  await user.click(control())
}

const region = (testId: string) => screen.getByTestId(testId)

const regionReads = (testId: string, words: string | RegExp) =>
  waitFor(() => expect(region(testId)).toHaveTextContent(words), ARRIVES)

const nextUpReads = (words: string) => regionReads('Today.NextUp', words)

const linkNamed = (name: string) => screen.getByRole('link', { name })

const goHome = (user: User) => user.click(screen.getByTestId('Nav.Wordmark'))

const address = () => screen.getByTestId('Address').textContent

/** The innermost list item of Done that names `subject`. */
function doneLine(subject: string): HTMLElement {
  const found = within(region('Home.Done'))
    .getAllByRole('listitem')
    .filter((item) => item.textContent?.includes(subject))
    .at(-1)
  if (!found) throw new Error(`no done line for ${subject}`)
  return found
}

function shareRow(projectKey: string): HTMLElement {
  const share = within(region('Home.AiShare'))
  const found = [...share.queryAllByRole('row'), ...share.queryAllByRole('listitem')]
    .filter((item) => item.textContent?.includes(projectKey))
    .at(-1)
  if (!found) throw new Error(`no AI share row for ${projectKey}`)
  return found
}

function expectInOrder(element: HTMLElement, parts: string[]) {
  const text = element.textContent ?? ''
  const at = parts.map((part) => text.indexOf(part))
  expect(at).not.toContain(-1)
  expect(at).toEqual([...at].sort((a, b) => a - b))
}

/** `count` standing beside `word`, on either side of it. */
const counted = (count: number, word: string) => {
  const figure = `(?<!\\d)${count}(?!\\d)`
  return new RegExp(`${figure}\\D{0,16}(?:${word})|(?:${word})\\D{0,16}${figure}`, 'i')
}

const choosePeriod = (user: User, name: RegExp) =>
  user.click(within(region('Home.SinceFilter')).getByRole('button', { name }))

async function chooseProject(user: User, projectId: string, name: RegExp) {
  await within(region('Home.ProjectFilter')).findByRole('option', { name }, ARRIVES)
  await user.selectOptions(region('Home.ProjectFilter'), projectId)
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey(NORA.id)
})

afterEach(() => {
  vi.unstubAllGlobals()
  forgetModelKey(NORA.id)
})

describe('Home journeys, on Today and Activity', () => {
  it('AC1 TP-001: opening the product shows Today, and the list of projects is at Projects, one click away', async () => {
    serve({ needsYou: SPLIT })
    const { user } = open('/')

    await nextUpReads('HM-4')
    expect(region('Today.Yours')).toBeInTheDocument()
    expect(screen.queryByTestId('Projects.Header')).not.toBeInTheDocument()

    await user.click(screen.getByTestId('Nav.Launcher'))
    const you = within(await screen.findByTestId('Nav.Launcher.You'))
    expect(you.getAllByRole('menuitem')[0]).toBe(you.getByTestId('Nav.Link.Today'))
    expect(you.getByTestId('Nav.Link.Today')).toHaveAttribute('href', '/')
    expect(you.getByTestId('Nav.Link.Projects')).toHaveAttribute('href', '/projects')

    await user.click(you.getByTestId('Nav.Link.Projects'))

    await waitFor(() => expect(screen.getAllByTestId('Projects.Card')).toHaveLength(2), ARRIVES)
    expect(address()).toBe('/projects')
    expect(screen.queryByTestId('Today.NextUp')).not.toBeInTheDocument()

    await goHome(user)

    await nextUpReads('HM-4')
    expect(address()).toBe('/')
  })

  it('J1 TP-002 AC2 AC12: what waits is yours or anyone’s, a row opens the screen it names, and it is gone once resolved', async () => {
    // The removed target's screen reads a 404, which is the state under test.
    drivingAFailedRead()
    serve({ needsYou: SPLIT, issues: { 'HM-1': issueNamed(HM_1) } })
    const first = open('/')

    await nextUpReads('HM-4')
    await regionReads('Today.Yours', 'HM-1')
    expect(region('Today.Yours')).toHaveTextContent(HM_1.title)
    expect(region('Today.Open')).toHaveTextContent('HM-3')
    expect(linkNamed('Open: HM-1')).toHaveAttribute('href', '/issues/HM-1')
    expect(screen.queryByRole('button', { name: /dismiss|snooze/i })).not.toBeInTheDocument()

    await first.user.click(linkNamed('Open: HM-1'))
    await waitFor(() => expect(screen.getByTestId('Issue.Header')).toHaveTextContent('HM-1'), ARRIVES)
    world.needsYou = [HM_4, HM_3]
    await goHome(first.user)

    await waitFor(() => expect(region('Today.Yours')).not.toHaveTextContent('HM-1'), ARRIVES)
    expect(region('Today.NextUp')).toHaveTextContent('HM-4')
    expect(region('Today.Open')).toHaveTextContent('HM-3')
    first.unmount()

    serve({ needsYou: SPLIT })
    const { user } = open('/')
    await nextUpReads('HM-4')

    await user.click(linkNamed('Open: HM-4'))

    await waitFor(() => expect(screen.getByTestId('Issue.Content.Error')).toHaveTextContent('Not found'), ARRIVES)
    world.needsYou = [HM_1, HM_3]
    await goHome(user)

    await waitFor(() => expect(region('Today.NextUp')).not.toHaveTextContent('HM-4'), ARRIVES)
    await nextUpReads('HM-1')
    expect(region('Today.Open')).toHaveTextContent('HM-3')
  })

  it('J2 TP-003 AC21 AC22: Summarise runs on the reader’s key and shows the digest, and with no key offers one while the job waits', async () => {
    const { post } = serve({ ai: true })
    const gateway = gatewayRuns()
    holdMyKey()
    const first = open('/activity?project=p1')
    const summarise = () => screen.getByTestId('Home.SummariseButton')

    await press(first.user, summarise)

    await waitFor(() => expect(gateway.sent).toHaveLength(1), ARRIVES)
    expect(post.mock.calls.map(([path]) => path)).toEqual([REQUEST_PATH])
    expect([{}, { since: '7d' }]).toContainEqual(post.mock.calls[0][1])
    expect(gateway.sent[0].headers['x-model-key']).toBe(MODEL_KEY)
    await regionReads('Home.Digest', /writing|being written/i)

    world.digests = [DIGEST]
    moveJob('aj1', FINISHED_JOB)

    await regionReads('Home.Digest', DIGEST_BODY)
    expect(region('Home.Digest')).toHaveTextContent('Written by AI')
    expect(region('Home.Digest')).toHaveTextContent('2027-01-14')
    expect(region('Home.Digest')).toHaveTextContent('2027-01-20')
    first.unmount()

    forgetModelKey(NORA.id)
    serve({ ai: true })
    const unkeyed = gatewayRuns()
    const second = open('/activity?project=p1')

    await press(second.user, summarise)

    await waitFor(
      () => expect(screen.getByRole('link', { name: /add.*key/i })).toHaveAttribute('href', '/account/ai'),
      ARRIVES,
    )
    await second.user.keyboard('{Escape}')
    second.unmount()
    const third = open('/activity?project=p1')

    await waitFor(() => expect(summarise()).toBeInTheDocument(), ARRIVES)
    expect(region('Home.Digest')).not.toHaveTextContent(DIGEST_BODY)

    await goHome(third.user)

    await nextUpReads('AI work waits for a person to run it')
    expect(screen.getByTestId('Today.NextUp.Action')).toHaveAttribute('href', '/projects/p1/ai')
    expect(unkeyed.sent).toEqual([])
  })

  it('J3 done TP-004 AC15 AC16: Done follows 7 days, today, 30 days and the project, saying what, when and who', async () => {
    serve({ projects: [HD, QT], done: DONE_ITEMS, aiWork: [REFINED] })
    const { user } = open('/activity?project=p1')

    await regionReads('Home.Done', 'HD-4')
    expectInOrder(region('Home.Done'), ['HD-6', 'HD-5', 'HD-4'])
    expect(region('Home.Done')).not.toHaveTextContent('HD-3')
    expect(region('Home.Done')).toHaveTextContent('2027-01-20')
    expect(region('Home.Done')).toHaveTextContent('2027-01-19')
    expect(region('Home.Done')).toHaveTextContent('2027-01-14')
    expect(doneLine('HD-6')).toHaveTextContent('Milo')
    expect(doneLine('HD-6')).toHaveTextContent(/with AI/i)
    expect(doneLine('HD-5')).toHaveTextContent('Nora')
    expect(doneLine('HD-5')).toHaveTextContent(/assistant/i)
    expect(doneLine('HD-5')).toHaveTextContent(/with AI/i)
    expect(doneLine('HD-4')).toHaveTextContent(/pull request/i)
    expect(doneLine('HD-4')).not.toHaveTextContent(/with AI/i)

    await choosePeriod(user, /today/i)

    await waitFor(() => expect(region('Home.Done')).not.toHaveTextContent('HD-5'), ARRIVES)
    await regionReads('Home.Done', 'HD-6')
    expect(region('Home.Done')).not.toHaveTextContent('HD-4')

    await choosePeriod(user, /30 days/i)

    await regionReads('Home.Done', 'HD-2')
    expectInOrder(region('Home.Done'), ['HD-6', 'HD-5', 'HD-4', 'HD-3', 'HD-2'])
    expect(region('Home.Done')).not.toHaveTextContent('HD-1')
    expect(region('Home.Done')).not.toHaveTextContent('QT-1')
    expect(region('Home.Done')).toHaveTextContent('2027-01-13')
    expect(region('Home.Done')).toHaveTextContent('2026-12-22')
    expect(doneLine('HD-3')).toHaveTextContent(/server agent/i)
    expect(doneLine('HD-3')).toHaveTextContent(/with AI/i)
    expect(doneLine('HD-2')).toHaveTextContent(/(?<![A-Z])CI(?![A-Za-z])/)
    expect(doneLine('HD-2')).not.toHaveTextContent(/with AI/i)
    expect(address()).toContain('since=30d')
    expect(address()).toContain('project=p1')

    await user.selectOptions(region('Home.ProjectFilter'), '')

    await regionReads('Home.Done', 'QT-1')
    expect(address()).not.toContain('project=')
    expect(doneLine('Web 2.4.0')).toHaveTextContent(/cut/i)
    expect(doneLine('Nightly regression')).toHaveTextContent(/test run/i)
    expect(doneLine('Sign-in checks')).toHaveTextContent(/runbook/i)
    expect(doneLine('Totals are rounded twice')).toHaveTextContent(/finding/i)
    expect(doneLine('Mobile 1.9')).toHaveTextContent(/closed/i)
    expect(region('Home.Done')).toHaveTextContent(/(?<!\d)37(?!\d)/)
  })

  it('J3 share TP-005 AC18 AC19: the AI share shows its figure, counts, baseline and 12 weeks, and follows the project', async () => {
    serve()
    const { user } = open('/activity')

    await regionReads('Home.AiShare', '33%')
    expect(region('Home.AiShare')).toHaveTextContent(counted(4, 'AI'))
    expect(region('Home.AiShare')).toHaveTextContent(counted(7, 'people|person'))
    expect(region('Home.AiShare')).toHaveTextContent(counted(1, 'automatic'))
    expect(WEEK_PERCENTS.filter((percent) => !region('Home.AiShare').textContent?.includes(`${percent}%`))).toEqual([])
    expect(shareRow('HM')).toHaveTextContent('13%')
    expect(shareRow('QT')).toHaveTextContent('75%')
    expect(region('Home.AiShare')).toHaveTextContent(/measuring, day 8 of 30/i)
    expect(region('Home.AiShare')).toHaveTextContent(/Baseline:? 75%/i)

    await chooseProject(user, 'p1', /HM|Home market/)

    await waitFor(() => expect(region('Home.AiShare')).not.toHaveTextContent('33%'), ARRIVES)
    await regionReads('Home.AiShare', '13%')
    expect(region('Home.AiShare')).toHaveTextContent(counted(1, 'AI'))
    expect(region('Home.AiShare')).toHaveTextContent(counted(6, 'people|person'))
    expect(region('Home.AiShare')).toHaveTextContent(counted(1, 'automatic'))
    expect(region('Home.AiShare')).toHaveTextContent(/measuring, day 8 of 30/i)
    expect(region('Home.AiShare')).not.toHaveTextContent(/Baseline:? \d+%/i)
    expect(region('Home.AiShare')).not.toHaveTextContent('QT')
    expect(region('Home.AiShare')).not.toHaveTextContent(/(?<!\d)0%/)
  })
})
