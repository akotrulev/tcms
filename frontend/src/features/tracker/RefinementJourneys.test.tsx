/**
 * Plan 048, task Q5: the web journeys J1–J3 and the screens' halves of AC1, AC9, AC10 and AC15
 * (`docs/specs/2026-12-20-story-refinement-design.md` `## Experience`; test plan
 * `docs/test-plans/048-story-refinement-proposals.md`, TP-001–003 and TP-067–072; the literals are the
 * F1 and F2 filings of `docs/test-cases/048-story-refinement-proposals.md`).
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the spec's
 * test ids, the API played by `api` doubles that `contractDoubles` checks against the contract, the
 * gateway's run by a `fetch` double. The doubles stand in for the server, so every state they serve is
 * staged. Read-only to FE1 (`S1 issue page`) and FE2 (`S2 refinement board`), which repair wiring only
 * (a label, a role or a control they chose differently from the spec).
 *
 * Where the spec names no control, these tests assume:
 * - on the issue page `Refinement.NoteInput` stands beside `Refinement.AskButton`, which asks at once;
 * - the card menu's `BoardCard.AskForProposal` opens a dialog holding `Refinement.NoteInput` and a button
 *   whose name starts with "Ask";
 * - each `Refinement.ItemRow`, criterion or task, holds a checkbox, and the button beside Accept all is
 *   named "Accept selected";
 * - `Refinement.EditButton` turns the row's title into a textbox holding it and shows
 *   `Refinement.StackSelect`, a native select; the row's Accept sends what they hold, with no save between;
 * - Reject acts at once;
 * - a refused accept shows the server's message for the field in that item's row;
 * - a link to the AI key has "key" in its name.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  BoardColumnConfig,
  BoardIssueCard,
  Issue,
  IssueStatusRef,
  Refinement,
  RefinementAcceptInput,
  RefinementItem,
  RefinementRejectInput,
} from '../../api/types'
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
  aProject,
  aProjectWorkflow,
  aRefinement,
  aRefinementAcceptResult,
  aRefinementItem,
  aRefinementNeed,
  aRefinementRequest,
  aRefinementRound,
  aServerAgent,
  aStack,
  aStackRef,
  aStatusRef,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  anIssue,
  anIssueSummary,
  anIssueType,
  boardContents,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'

vi.setConfig({ testTimeout: 60_000 })

/** Longer than one poll of the AI work list, and than the first load of a lazy route. */
const ARRIVES = { timeout: 20_000 }

const KEY = 'PRJ-2'
const OTHER_KEY = 'PRJ-4'
const ISSUE_ROUTE = `/issues/${KEY}`
const BOARD_ROUTE = '/projects/p1/work?view=board&board=b2'
const REQUEST_PATH = `/issues/${KEY}/refinement/request`
const ACCEPT_PATH = `/issues/${KEY}/refinement/accept`
const REJECT_PATH = `/issues/${KEY}/refinement/reject`
const MODEL_KEY = 'sk-ant-test-0000'
const AT = '2026-12-23T09:00:00Z'

const BEING_WRITTEN = /being written|being proposed|proposing|running/i
const WAITING_WHY = /waiting for a key|needs a person/i

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })

const NEW = aStatusRef({ id: 's-new', name: 'New', position: 0 })
const REFINING = aStatusRef({ id: 's-ref', name: 'Refining', position: 1 })
const TODO = aStatusRef({ id: 's-todo', name: 'To do', position: 2 })

const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })
const SUBTASK = anIssueType({ id: 'ty-sub', name: 'Sub-task', level: 'TASK' })

const BACKEND = aStackRef({ id: 'st-be', name: 'Backend' })
const FRONTEND = aStackRef({ id: 'st-fe', name: 'Frontend' })
const STACKS = [aStack({ id: BACKEND.id, name: BACKEND.name }), aStack({ id: FRONTEND.id, name: FRONTEND.name, position: 1 })]

// ── staged records ──────────────────────────────────────────────────────────

const criterion = (id: string, title: string) => aRefinementItem({ id, title })

const task = (id: string, title: string, overrides: Partial<RefinementItem> = {}) =>
  aRefinementItem({ id, title, kind: 'ISSUE', type: SUBTASK, stack: BACKEND, ...overrides })

const QUESTION = 'What happens to a row whose invoice number already exists?'
const SUMMARY = 'Criteria and three sub-tasks for the CSV import'

const C1 = criterion('ri-c1', 'A file over 10 MB is refused')
const C2 = criterion('ri-c2', 'A row with a bad date is reported with its line number')
const C3 = criterion('ri-c3', 'The upload shows how many rows were imported')
const C4 = criterion('ri-c4', 'Only a finance user can upload')
const T1 = task('ri-t1', 'Parse the CSV file', {
  description: 'Read the file row by row.',
  criteria: ['A quoted comma stays inside its field'],
})
const T2 = task('ri-t2', 'Store imported invoices')
const T3 = task('ri-t3', 'Build the upload screen', {
  stack: FRONTEND,
  needs: [aRefinementNeed({ itemId: T2.id, title: T2.title })],
})

/** Round 1: seven items wait and one question is open. */
const roundOne = (): Refinement =>
  aRefinement({
    latest: aRefinementRound({ round: 1, summary: SUMMARY, questions: [QUESTION], createdBy: NORA }),
    waiting: [C1, C2, C3, C4, T1, T2, T3],
  })

/** Round 2, filed after two items were accepted and one rejected. */
const roundTwo = (): Refinement =>
  aRefinement({
    latest: aRefinementRound({ proposalId: 'rp2', round: 2, summary: 'One more check for duplicates', createdBy: NORA }),
    waiting: [
      criterion('ri-d1', 'A duplicate invoice number is reported'),
      criterion('ri-d2', C3.title),
      task('ri-d3', 'Reject duplicate invoice numbers'),
    ],
    acceptedCount: 2,
    rejectedCount: 1,
    rejected: [T3.title],
  })

const story = (): Issue =>
  anIssue({
    key: KEY,
    seq: 2,
    title: 'Import supplier invoices',
    type: STORY,
    status: REFINING,
    acceptanceCriteria: [
      { id: 'ac-1', text: 'A CSV upload creates one invoice per row', done: true, position: 0 },
      { id: 'ac-2', text: 'A row with no amount is reported', done: false, position: 1 },
    ],
    children: [anIssueSummary({ key: 'PRJ-3', title: 'Add the import endpoint', type: SUBTASK, status: TODO, projectId: 'p1' })],
  })

const boardCard = (key: string, title: string, columnId: string, status: IssueStatusRef) =>
  aBoardIssueCard({
    key,
    title,
    columnId,
    status,
    allowedTransitions: [status.id === NEW.id ? REFINING : NEW],
  })

const refinementJob = (id: string, overrides: Partial<AiJob> = {}) =>
  anAiJob({
    id,
    kind: 'story.refine',
    title: `Propose a breakdown of ${KEY}`,
    subjectId: 'issue-2',
    subjectKey: KEY,
    waitingReason: 'NEEDS_A_PERSON',
    requestedBy: NORA,
    ...overrides,
  })

const RUNNING: Partial<AiJob> = { state: 'RUNNING', waitingReason: null, payer: 'PERSON', paidBy: NORA, startedAt: AT }
const DONE: Partial<AiJob> = { ...RUNNING, state: 'DONE', finishedAt: AT }

const column = (id: string, name: string, position: number, status: IssueStatusRef): BoardColumnConfig => ({
  id,
  name,
  position,
  wipLimit: null,
  statuses: [status],
  defaultStatusId: status.id,
})

const COLUMNS = [column('col-new', 'New', 0, NEW), column('col-ref', 'Refining', 1, REFINING)]

// ── the server double ───────────────────────────────────────────────────────

interface World {
  ai: boolean
  issue: Issue
  refinement: Refinement
  /** Newest first. */
  jobs: AiJob[]
  cards: BoardIssueCard[]
}

let world: World

function projectRead(rest: string, url: URL): unknown {
  switch (rest) {
    case '/ai-jobs': {
      const { kind, state } = Object.fromEntries(url.searchParams)
      const items = world.jobs.filter((job) => (!kind || job.kind === kind) && (!state || job.state === state))
      return anAiJobPage({ items, total: items.length })
    }
    case '/boards':
      return [aBoardSummary({ id: 'b2', name: 'Refinement', kind: 'REFINEMENT', columnCount: 2 })]
    case '/workflow':
      return aProjectWorkflow({ statuses: [NEW, REFINING, TODO], types: [STORY, SUBTASK] })
    case '/settings':
      return projectSettings({ projectId: 'p1', trackTime: false })
    case '/stacks':
      return STACKS
    case '/members':
      return [NORA]
    case '/server-agent':
      return aServerAgent()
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
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(MEMBER_KEYS)
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/issues') return []
  if (bare === `/issues/${KEY}`) return world.issue
  if (bare === `/issues/${KEY}/refinement`) return world.refinement
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases|case-suggestions)$/.test(bare)) return []
  if (bare === '/projects/p1/ai-proposals') return { items: [], page: 0, size: 20, total: 0 }
  if (bare === '/boards/b2') {
    return aBoardConfig({ id: 'b2', name: 'Refinement', kind: 'REFINEMENT', columns: COLUMNS })
  }
  if (bare === '/boards/b2/cards') {
    return boardContents({ boardId: 'b2', lanes: [aBoardLane({ cards: world.cards })] })
  }

  const rest = /^\/projects\/p1(\/.+)$/.exec(bare)?.[1]
  const body = rest ? projectRead(rest, url) : undefined
  if (body === undefined) throw new Error(`unmocked read: ${path}`)
  return body
}

function requestJob() {
  const id = `aj${world.jobs.length + 1}`
  world.jobs = [refinementJob(id), ...world.jobs]
  return aRefinementRequest({ jobId: id })
}

/** Takes the decided items off what waits and puts what was accepted on the story. */
function accept({ items }: RefinementAcceptInput) {
  const criteria = [...(world.issue.acceptanceCriteria ?? [])]
  const children = [...world.issue.children]
  const created: { itemId: string; key: string }[] = []
  let criteriaAdded = 0
  for (const entry of items) {
    const item = world.refinement.waiting.find((each) => each.id === entry.itemId)
    if (!item) throw new Error(`not waiting: ${entry.itemId}`)
    const title = entry.title ?? item.title
    if (item.kind === 'CRITERION') {
      criteria.push({ id: `ac-${criteria.length + 1}`, text: title, done: false, position: criteria.length })
      criteriaAdded += 1
    } else {
      const key = `PRJ-${4 + children.length}`
      children.push(anIssueSummary({ key, title, type: SUBTASK, status: TODO, projectId: 'p1' }))
      created.push({ itemId: item.id, key })
    }
  }
  const decided = new Set(items.map((entry) => entry.itemId))
  world.issue = { ...world.issue, acceptanceCriteria: criteria, children }
  world.refinement = {
    ...world.refinement,
    waiting: world.refinement.waiting.filter((item) => !decided.has(item.id)),
    acceptedCount: world.refinement.acceptedCount + decided.size,
  }
  return aRefinementAcceptResult({ refinement: world.refinement, created, criteriaAdded })
}

function reject({ itemIds }: RefinementRejectInput) {
  const gone = world.refinement.waiting.filter((item) => itemIds.includes(item.id))
  world.refinement = {
    ...world.refinement,
    waiting: world.refinement.waiting.filter((item) => !itemIds.includes(item.id)),
    rejectedCount: world.refinement.rejectedCount + gone.length,
    rejected: [...world.refinement.rejected, ...gone.map((item) => item.title)],
  }
  return world.refinement
}

function serve(overrides: Partial<World> = {}) {
  world = {
    ai: true,
    issue: story(),
    refinement: aRefinement(),
    jobs: [],
    cards: [
      boardCard(KEY, 'Import supplier invoices', 'col-ref', REFINING),
      boardCard(OTHER_KEY, 'Export invoices to accounting', 'col-new', NEW),
    ],
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string, body: unknown) => {
    if (path === REQUEST_PATH) return requestJob()
    if (path === ACCEPT_PATH) return accept(body as RefinementAcceptInput)
    if (path === REJECT_PATH) return reject(body as RefinementRejectInput)
    throw new Error(`unmocked write: ${path}`)
  }) as never)
  return { post }
}

type Post = ReturnType<typeof serve>['post']

const sentTo = (post: Post, to: string) => post.mock.calls.filter(([path]) => path === to).map(([, body]) => body)

const acceptsSent = (post: Post) => sentTo(post, ACCEPT_PATH) as RefinementAcceptInput[]

const itemIdsOf = (input: RefinementAcceptInput) => input.items.map((item) => item.itemId).sort()

const moveJob = (jobId: string, to: Partial<AiJob>) => {
  world.jobs = world.jobs.map((job) => (job.id === jobId ? { ...job, ...to } : job))
}

/** The run has filed `refinement` and ended. */
function finishJob(jobId: string, refinement: Refinement) {
  world.refinement = refinement
  world.cards = world.cards.map((card) =>
    card.key === KEY ? { ...card, refinementWaiting: refinement.waiting.length } : card,
  )
  moveJob(jobId, DONE)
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

function open(route: string) {
  render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={NORA.id}>
                <AppRouter />
              </TestProviders>
            </TooltipProvider>
          </SessionRecoveryContext.Provider>
        </NotificationsProvider>
      </AnnouncerProvider>
    </ColorSchemeProvider>,
  )
  return userEvent.setup()
}

type User = ReturnType<typeof userEvent.setup>

// ── finding things ──────────────────────────────────────────────────────────

/** Waits for the control to be there and usable: a permission gate draws a new node as it opens. */
async function press(user: User, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled(), ARRIVES)
  await user.click(control())
}

const itemRows = () => screen.queryAllByTestId('Refinement.ItemRow')

const rowsArrive = (count: number) => waitFor(() => expect(itemRows()).toHaveLength(count), ARRIVES)

/** The first row in filing order that reads `title`, as text or in its editor. */
function itemRow(title: string): HTMLElement {
  const found = itemRows().find(
    (row) => row.textContent?.includes(title) || within(row).queryByDisplayValue(title) !== null,
  )
  if (!found) throw new Error(`no row for ${title}`)
  return found
}

const inRow = (title: string, testId: string) => () => within(itemRow(title)).getByTestId(testId)

async function tick(user: User, title: string) {
  const box = () => within(itemRow(title)).getByRole('checkbox')
  if (!box().matches(':checked') && box().getAttribute('aria-checked') !== 'true') await user.click(box())
  expect(box()).toBeChecked()
}

const acceptSelected = () => screen.getByRole('button', { name: /accept selected/i })

async function retitle(user: User, from: string, to: string) {
  await press(user, inRow(from, 'Refinement.EditButton'))
  const editor = within(itemRow(from)).getByDisplayValue(from)
  await user.clear(editor)
  await user.type(editor, to)
}

async function askOnThePage(user: User, note?: string) {
  if (note) await user.type(await screen.findByTestId('Refinement.NoteInput', undefined, ARRIVES), note)
  await press(user, () => screen.getByTestId('Refinement.AskButton'))
}

const criteriaOnTheStory = () => within(screen.getByTestId('Story.Criteria')).getAllByTestId('Story.Criteria.Item')

const subTasksOnTheStory = () => within(screen.getByTestId('Story.SubTasks')).getAllByTestId('Story.SubTasks.Row')

const columnOf: Record<string, string> = { [KEY]: 'Refining', [OTHER_KEY]: 'New' }

const card = (key: string) => screen.getByTestId(`ProjectBoard.Lane.none.Cell.${columnOf[key]}.Card.${key}`)

const cardState = () => within(card(KEY)).getByTestId('BoardCard.RefinementState')

const cardReads = (words: RegExp) => waitFor(() => expect(cardState()).toHaveTextContent(words), ARRIVES)

const openCardMenu = (user: User) => press(user, () => screen.getByRole('button', { name: `Move ${KEY}` }))

async function askFromTheCard(user: User, note?: string) {
  await openCardMenu(user)
  await user.click(await screen.findByTestId('BoardCard.AskForProposal'))
  const dialog = within(await screen.findByRole('dialog'))
  if (note) await user.type(dialog.getByTestId('Refinement.NoteInput'), note)
  await user.click(dialog.getByRole('button', { name: /^ask/i }))
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey(NORA.id)
})

afterEach(() => {
  vi.unstubAllGlobals()
  forgetModelKey(NORA.id)
})

describe('S1 issue page', () => {
  it('J2 TP-002 AC2 AC4 AC7: a Member asks, reviews the criteria, tasks and questions, edits one item and accepts it', async () => {
    const { post } = serve()
    holdMyKey()
    const gateway = gatewayRuns()
    const user = open(ISSUE_ROUTE)

    await askOnThePage(user)

    await waitFor(() => expect(gateway.sent).toHaveLength(1), ARRIVES)
    expect(sentTo(post, REQUEST_PATH)).toHaveLength(1)
    expect(gateway.sent[0].headers['x-model-key']).toBe(MODEL_KEY)
    await waitFor(() => expect(document.body).toHaveTextContent(BEING_WRITTEN), ARRIVES)

    finishJob(gateway.jobs[0], roundOne())

    await rowsArrive(7)
    expect(document.body).toHaveTextContent(SUMMARY)
    expect(screen.getByTestId('Refinement.Questions')).toHaveTextContent(QUESTION)
    expect(itemRow(T1.title)).toHaveTextContent('Backend')
    expect(itemRow(T3.title)).toHaveTextContent('Frontend')
    expect(itemRow(T3.title)).toHaveTextContent(T2.title)
    expect(criteriaOnTheStory()).toHaveLength(2)
    expect(subTasksOnTheStory()).toHaveLength(1)
    expect(acceptsSent(post)).toEqual([])

    await retitle(user, C1.title, 'A file over 5 MB is refused')
    await press(user, inRow('A file over 5 MB is refused', 'Refinement.AcceptButton'))

    await rowsArrive(6)
    expect(acceptsSent(post)).toEqual([
      { items: [expect.objectContaining({ itemId: C1.id, title: 'A file over 5 MB is refused' })] },
    ])
    await waitFor(() => expect(criteriaOnTheStory()).toHaveLength(3))
    expect(screen.getByTestId('Story.Criteria')).toHaveTextContent('A file over 5 MB is refused')
    await waitFor(() => expect(document.body).toHaveTextContent(/1 accepted, 0 rejected so far/i))
  })

  it('J2 TP-002 TP-069 AC10: Accept all sends every waiting item in one request and the story shows them', async () => {
    const { post } = serve({ refinement: roundOne() })
    const user = open(ISSUE_ROUTE)
    await rowsArrive(7)

    await press(user, () => screen.getByTestId('Refinement.AcceptAllButton'))

    await rowsArrive(0)
    expect(acceptsSent(post)).toHaveLength(1)
    expect(itemIdsOf(acceptsSent(post)[0])).toEqual([C1, C2, C3, C4, T1, T2, T3].map((item) => item.id).sort())
    await waitFor(() => expect(criteriaOnTheStory()).toHaveLength(6))
    await waitFor(() => expect(subTasksOnTheStory()).toHaveLength(4))
    expect(screen.getByTestId('Story.SubTasks')).toHaveTextContent(T3.title)
    await waitFor(() => expect(document.body).toHaveTextContent(/7 accepted, 0 rejected so far/i))
  })

  it('J3 TP-003 AC10 AC11 AC13: accepts several, is told which one cannot be, rejects it, and asks again', async () => {
    drivingAFailedWrite()
    const { post } = serve({ refinement: roundOne(), jobs: [refinementJob('aj1', DONE)] })
    post.mockImplementationOnce((async (_path: string, body: RefinementAcceptInput) => {
      const at = body.items.findIndex((item) => item.itemId === T3.id)
      throw new ApiError(400, 'The items could not be accepted.', {
        [`items[${at}].stackId`]: ['That stack is not available.'],
      })
    }) as never)
    holdMyKey()
    const gateway = gatewayRuns()
    const user = open(ISSUE_ROUTE)
    await rowsArrive(7)

    await tick(user, C1.title)
    await tick(user, T2.title)
    await tick(user, T3.title)
    await press(user, acceptSelected)

    await waitFor(() => expect(itemRow(T3.title)).toHaveTextContent('That stack is not available.'))
    expect(itemRows()).toHaveLength(7)
    expect(criteriaOnTheStory()).toHaveLength(2)
    expect(subTasksOnTheStory()).toHaveLength(1)

    await press(user, inRow(T3.title, 'Refinement.RejectButton'))

    await rowsArrive(6)
    expect(sentTo(post, REJECT_PATH)).toEqual([{ itemIds: [T3.id] }])

    await tick(user, C1.title)
    await tick(user, T2.title)
    await press(user, acceptSelected)

    await rowsArrive(4)
    expect(itemIdsOf(acceptsSent(post)[1])).toEqual([C1.id, T2.id])
    await waitFor(() => expect(criteriaOnTheStory()).toHaveLength(3))
    await waitFor(() => expect(screen.getByTestId('Story.SubTasks')).toHaveTextContent(T2.title))

    await askOnThePage(user, 'split out the duplicate check')

    await waitFor(() => expect(gateway.sent).toHaveLength(1), ARRIVES)
    expect(sentTo(post, REQUEST_PATH)).toEqual([{ note: 'split out the duplicate check' }])
    await waitFor(() => expect(document.body).toHaveTextContent(BEING_WRITTEN), ARRIVES)

    finishJob(gateway.jobs[0], roundTwo())

    await rowsArrive(3)
    expect(itemRow('A duplicate invoice number is reported')).toBeInTheDocument()
    expect(itemRow('Reject duplicate invoice numbers')).toBeInTheDocument()
    expect(screen.queryByText(C4.title)).not.toBeInTheDocument()
    expect(screen.queryByText(T1.title)).not.toBeInTheDocument()
    expect(document.body).toHaveTextContent(/2 accepted, 1 rejected so far/i)
  })

  it('AC1 TP-067: an issue nobody asked about offers Ask', async () => {
    serve()

    open(ISSUE_ROUTE)

    await waitFor(() => expect(screen.getByTestId('Refinement.AskButton')).toBeEnabled(), ARRIVES)
    expect(itemRows()).toEqual([])
    expect(document.body).not.toHaveTextContent(BEING_WRITTEN)
  })

  it('AC1 TP-067: while the job runs the page says the proposal is being written', async () => {
    serve({ jobs: [refinementJob('aj1', RUNNING)] })

    open(ISSUE_ROUTE)

    await waitFor(() => expect(document.body).toHaveTextContent(BEING_WRITTEN), ARRIVES)
  })

  it('AC1 TP-067: a job waiting for a person, with no key held, says why and links to the AI key', async () => {
    serve({ jobs: [refinementJob('aj1')] })

    open(ISSUE_ROUTE)

    await waitFor(() => expect(document.body).toHaveTextContent(WAITING_WHY), ARRIVES)
    expect(screen.getByRole('link', { name: /key/i })).toHaveAttribute('href', '/account/ai')
  })

  it('AC9 TP-068: an edited title and stack are what the accept sends and what the story then shows', async () => {
    const { post } = serve({ refinement: roundOne() })
    const user = open(ISSUE_ROUTE)
    await rowsArrive(7)

    await retitle(user, T1.title, 'Parse the CSV')
    await user.selectOptions(inRow('Parse the CSV', 'Refinement.StackSelect')(), FRONTEND.name)
    await press(user, inRow('Parse the CSV', 'Refinement.AcceptButton'))

    await rowsArrive(6)
    expect(acceptsSent(post)).toEqual([
      { items: [expect.objectContaining({ itemId: T1.id, title: 'Parse the CSV', stackId: FRONTEND.id })] },
    ])
    await waitFor(() => expect(screen.getByTestId('Story.SubTasks')).toHaveTextContent('Parse the CSV'))
    expect(screen.getByTestId('Story.SubTasks')).not.toHaveTextContent(T1.title)
  })

  it('AC10 TP-069: Accept selected sends exactly the selection, marks the refused row and shows nothing as created', async () => {
    drivingAFailedWrite()
    const { post } = serve({ refinement: roundOne() })
    post.mockImplementationOnce((async () => {
      throw new ApiError(400, 'The items could not be accepted.', {
        'items[1].title': ['Write a title for this item.'],
      })
    }) as never)
    const user = open(ISSUE_ROUTE)
    await rowsArrive(7)

    await tick(user, C1.title)
    await tick(user, T1.title)
    await press(user, acceptSelected)

    await waitFor(() => expect(acceptsSent(post)).toHaveLength(1))
    expect(itemIdsOf(acceptsSent(post)[0])).toEqual([C1.id, T1.id])
    const second = acceptsSent(post)[0].items[1].itemId === C1.id ? C1 : T1
    await waitFor(() => expect(itemRow(second.title)).toHaveTextContent('Write a title for this item.'))
    expect(itemRows()).toHaveLength(7)
    expect(criteriaOnTheStory()).toHaveLength(2)
    expect(subTasksOnTheStory()).toHaveLength(1)
  })

  it('AC15 TP-070: with AI off no Ask shows, and what waits can still be edited, accepted and rejected', async () => {
    const { post } = serve({ ai: false, refinement: roundOne() })
    const user = open(ISSUE_ROUTE)
    await rowsArrive(7)
    expect(screen.queryByTestId('Refinement.AskButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Refinement.NoteInput')).not.toBeInTheDocument()

    await retitle(user, C1.title, 'A file over 5 MB is refused')
    await press(user, inRow('A file over 5 MB is refused', 'Refinement.AcceptButton'))
    await rowsArrive(6)
    await press(user, inRow(C4.title, 'Refinement.RejectButton'))
    await rowsArrive(5)

    await waitFor(() =>
      expect(screen.getByTestId('Story.Criteria')).toHaveTextContent('A file over 5 MB is refused'),
    )
    expect(sentTo(post, REJECT_PATH)).toEqual([{ itemIds: [C4.id] }])
    await waitFor(() => expect(document.body).toHaveTextContent(/1 accepted, 1 rejected so far/i))
    expect(screen.queryByTestId('Refinement.AskButton')).not.toBeInTheDocument()
  })
})

describe('S2 refinement board', () => {
  it('J1 TP-001 AC1 AC21: a card asks, reads Proposing, then 7 to review, and opens the issue', async () => {
    const { post } = serve()
    holdMyKey()
    const gateway = gatewayRuns()
    const user = open(BOARD_ROUTE)

    await askFromTheCard(user)

    await waitFor(() => expect(gateway.sent).toHaveLength(1), ARRIVES)
    expect(sentTo(post, REQUEST_PATH)).toHaveLength(1)
    expect(gateway.sent[0].headers['x-model-key']).toBe(MODEL_KEY)
    await cardReads(/proposing/i)
    expect(within(card(OTHER_KEY)).queryByTestId('BoardCard.RefinementState')).not.toBeInTheDocument()

    finishJob(gateway.jobs[0], roundOne())

    await cardReads(/7 to review/i)
    await user.click(within(card(KEY)).getByRole('link', { name: 'Import supplier invoices' }))
    await rowsArrive(7)
  })

  it('J1 TP-001 AC1: with no key the card says the proposal is waiting for one', async () => {
    const { post } = serve()
    const gateway = gatewayRuns()
    const user = open(BOARD_ROUTE)

    await askFromTheCard(user, 'split the import into smaller tasks')

    await cardReads(/waiting for a key/i)
    expect(sentTo(post, REQUEST_PATH)).toEqual([{ note: 'split the import into smaller tasks' }])
    expect(gateway.sent).toEqual([])
  })

  it.each([
    { state: 'Proposing', words: /proposing/i, jobs: [refinementJob('aj1', RUNNING)], waiting: 0 },
    { state: 'Waiting for a key', words: /waiting for a key/i, jobs: [refinementJob('aj1')], waiting: 0 },
    { state: '7 to review', words: /7 to review/i, jobs: [], waiting: 7 },
  ])('AC1 TP-071: a card reads $state, in words and icon', async ({ words, jobs, waiting }) => {
    serve({
      jobs,
      cards: [{ ...boardCard(KEY, 'Import supplier invoices', 'col-ref', REFINING), refinementWaiting: waiting }],
    })

    open(BOARD_ROUTE)

    await cardReads(words)
    expect(cardState().querySelector('svg')).not.toBeNull()
  })

  it('AC15 TP-072: with AI off a card shows the count only and its menu offers no Ask', async () => {
    serve({
      ai: false,
      jobs: [refinementJob('aj1')],
      cards: [{ ...boardCard(KEY, 'Import supplier invoices', 'col-ref', REFINING), refinementWaiting: 7 }],
    })
    const user = open(BOARD_ROUTE)

    await cardReads(/7 to review/i)
    expect(cardState()).not.toHaveTextContent(/proposing|waiting/i)
    await openCardMenu(user)

    expect(await screen.findByRole('menu')).toBeInTheDocument()
    expect(screen.queryByTestId('BoardCard.AskForProposal')).not.toBeInTheDocument()
  })
})
