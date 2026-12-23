/** Plan 048 FE2: asking for a proposal from a refinement card, and what the card's foot says (TP-099). */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AiJob, BoardConfig, BoardIssueCard, IssueStatusRef, PermissionKey } from '../../api/types'
import { disabledReason } from '../../lib/permissions'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aProjectWorkflow,
  aRefinementRequest,
  aStatusRef,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  boardContents,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'
import { ProjectBoardView } from './ProjectBoardView'
import { cardRefinementOf } from './refinementCards'

const USER = 'u1'

const NEW = aStatusRef({ id: 's-new', name: 'New', position: 0 })
const REFINING = aStatusRef({ id: 's-ref', name: 'Refining', position: 1 })
const DONE_STATUS = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 2 })

const COLUMNS = [NEW, REFINING].map((status: IssueStatusRef, position) => ({
  id: `col-${position}`,
  name: status.name,
  position,
  wipLimit: null,
  statuses: [status],
  defaultStatusId: status.id,
}))

const card = (key: string, overrides: Partial<BoardIssueCard> = {}) =>
  aBoardIssueCard({
    key,
    title: `Story ${key}`,
    columnId: 'col-0',
    status: NEW,
    allowedTransitions: [REFINING],
    ...overrides,
  })

const job = (subjectKey: string | null, overrides: Partial<AiJob> = {}) =>
  anAiJob({
    id: `aj-${subjectKey}`,
    kind: 'story.refine',
    subjectKey,
    waitingReason: 'NEEDS_A_PERSON',
    ...overrides,
  })

const RUNNING: Partial<AiJob> = { state: 'RUNNING', waitingReason: null }

interface World {
  kind: BoardConfig['kind']
  ai: boolean
  cards: BoardIssueCard[]
  /** Newest first. */
  jobs: AiJob[]
  held: PermissionKey[]
  jobsFail: boolean
}

let world: World

function read(path: string): unknown {
  const bare = path.split('?')[0]
  if (bare === '/assist') return anAssistStatus(world.ai ? {} : { enabled: false, models: [] })
  if (bare === '/me/permissions') return heldPermissions(world.held)
  if (bare === '/boards/b1') return aBoardConfig({ id: 'b1', kind: world.kind, columns: COLUMNS })
  if (bare === '/boards/b1/cards') return boardContents({ lanes: [aBoardLane({ cards: world.cards })] })
  if (bare === '/projects/p1/boards') return [aBoardSummary({ id: 'b1', kind: world.kind })]
  if (bare === '/projects/p1/workflow') return aProjectWorkflow({ statuses: [NEW, REFINING] })
  if (/^\/projects\/p1\/(labels|members|stacks)$/.test(bare)) return []
  if (bare === '/projects/p1/ai-jobs') {
    if (world.jobsFail) throw new ApiError(500, 'The AI work list failed.')
    return anAiJobPage({ items: world.jobs, total: world.jobs.length })
  }
  throw new Error(`unmocked read: ${path}`)
}

function open(overrides: Partial<World> = {}) {
  world = {
    kind: 'REFINEMENT',
    ai: true,
    cards: [card('PRJ-2')],
    jobs: [],
    held: MEMBER_KEYS,
    jobsFail: false,
    ...overrides,
  }
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockResolvedValue(aRefinementRequest({ jobId: 'aj7' }) as never)
  render(
    <TestProviders client={createTestQueryClient()} route="/projects/p1/work?view=board" userId={USER}>
      <Routes>
        <Route path="/projects/:projectId/work" element={<ProjectBoardView projectId="p1" />} />
      </Routes>
    </TestProviders>,
  )
  const reads = (path: string) => get.mock.calls.filter(([sent]) => String(sent).split('?')[0] === path)
  return { user: userEvent.setup(), post, reads }
}

/** The gateway's job run, which is `fetch` and not `api`. */
function gateway(response: () => Response = () => new Response(null, { status: 202 })) {
  const sent: SentRequest[] = []
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    sent.push(recording(input, init))
    return response()
  })
  return sent
}

const refused = (code: string) => () =>
  new Response(JSON.stringify({ code }), { status: 400, headers: { 'content-type': 'application/json' } })

const holdMyKey = () =>
  saveModelKey(USER, { key: 'sk-ant-test-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

const face = (key: string) => screen.findByTestId(`ProjectBoard.Lane.none.Cell.New.Card.${key}`)

const stateOn = async (key: string) => within(await face(key)).findByTestId('BoardCard.RefinementState')

type User = ReturnType<typeof userEvent.setup>

const trigger = (key: string) => screen.findByRole('button', { name: `Move ${key}` })

/** Waits for the permission answer: the trigger stays disabled until it lands. */
async function openMenu(user: User, key = 'PRJ-2') {
  const button = await trigger(key)
  await waitFor(() => expect(button).toBeEnabled())
  await user.click(button)
  return screen.findByRole('menu')
}

const askEntry = () => screen.findByTestId('BoardCard.AskForProposal')

async function openDialog(user: User) {
  await openMenu(user)
  await user.click(await askEntry())
  return within(await screen.findByRole('dialog'))
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey(USER)
})

afterEach(() => {
  vi.unstubAllGlobals()
  forgetModelKey(USER)
})

describe('what a card says about its proposal', () => {
  it.each([
    { name: 'a queued job', job: job('PRJ-2', { state: 'QUEUED', waitingReason: null }), waiting: 4, hasKey: false, words: 'Proposing' },
    { name: 'a running job', job: job('PRJ-2', RUNNING), waiting: 0, hasKey: true, words: 'Proposing' },
    { name: 'no key', job: job('PRJ-2'), waiting: 4, hasKey: false, words: 'Waiting for a key' },
    { name: 'a key held', job: job('PRJ-2'), waiting: 0, hasKey: true, words: 'It needs a person to run it' },
    { name: 'a spent budget', job: job('PRJ-2', { waitingReason: 'BUDGET_SPENT' }), waiting: 0, hasKey: false, words: 'This month’s budget is spent' },
    { name: 'no reason given', job: job('PRJ-2', { waitingReason: null }), waiting: 0, hasKey: false, words: 'Waiting' },
    { name: 'a finished job', job: job('PRJ-2', { state: 'DONE' }), waiting: 3, hasKey: false, words: '3 to review' },
    { name: 'no job', job: undefined, waiting: 1, hasKey: false, words: '1 to review' },
  ])('says $words with $name', ({ job: held, waiting, hasKey, words }) => {
    expect(cardRefinementOf(waiting, held, hasKey)?.words).toBe(words)
  })

  it('says nothing when nothing waits and the last job failed', () => {
    expect(cardRefinementOf(0, job('PRJ-2', { state: 'FAILED' }), true)).toBeNull()
  })

  it('takes the newest job of its own issue', async () => {
    open({
      cards: [card('PRJ-2'), card('PRJ-4', { refinementWaiting: 2 })],
      jobs: [job(null, RUNNING), job('PRJ-2', RUNNING), job('PRJ-2', { id: 'aj-old', state: 'WAITING' })],
    })

    await waitFor(async () => expect(await stateOn('PRJ-2')).toHaveTextContent('Proposing'))
    expect(await stateOn('PRJ-4')).toHaveTextContent('2 to review')
  })

  it('reads the job list once for all its cards', async () => {
    const { reads } = open({
      cards: [card('PRJ-2'), card('PRJ-4'), card('PRJ-5')],
      jobs: [job('PRJ-5', RUNNING)],
    })

    expect(await stateOn('PRJ-5')).toHaveTextContent('Proposing')

    expect(reads('/projects/p1/ai-jobs')).toHaveLength(1)
  })

  it('links a card waiting for a key to the AI key', async () => {
    open({ jobs: [job('PRJ-2')] })

    const state = await stateOn('PRJ-2')

    expect(within(state).getByRole('link', { name: 'Waiting for a key' })).toHaveAttribute('href', '/account/ai')
  })

  it('reads the cards again when a run ends', async () => {
    const { user } = open({
      cards: [card('PRJ-2'), card('PRJ-4')],
      jobs: [job('PRJ-2', RUNNING)],
    })
    expect(await stateOn('PRJ-2')).toHaveTextContent('Proposing')
    await openMenu(user, 'PRJ-4')
    await user.click(await askEntry())
    const dialog = within(await screen.findByRole('dialog'))
    world.jobs = [job('PRJ-2', { state: 'DONE', waitingReason: null })]
    world.cards = [card('PRJ-2', { refinementWaiting: 3 }), card('PRJ-4')]

    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    await waitFor(async () => expect(await stateOn('PRJ-2')).toHaveTextContent('3 to review'))
  })

  it('shows the count only with AI off, and reads no jobs', async () => {
    const { reads } = open({ ai: false, cards: [card('PRJ-2', { refinementWaiting: 7 })], jobs: [job('PRJ-2')] })

    expect(await stateOn('PRJ-2')).toHaveTextContent('7 to review')

    expect(reads('/projects/p1/ai-jobs')).toEqual([])
  })

  it('says when the AI work list cannot be read, and reads it again on request', async () => {
    drivingAFailedRead()
    const { user } = open({ jobs: [job('PRJ-2', RUNNING)], jobsFail: true })
    const retry = await screen.findByRole('button', { name: 'Try again' })
    world.jobsFail = false

    await user.click(retry)

    await waitFor(async () => expect(await stateOn('PRJ-2')).toHaveTextContent('Proposing'))
    expect(screen.queryByTestId('ProjectBoard.Refinement.JobsUnknown')).not.toBeInTheDocument()
  })
})

describe('the Building board', () => {
  it('shows no refinement state and offers no Ask, and reads neither the assistant nor its jobs', async () => {
    const { user, reads } = open({
      kind: 'BUILDING',
      cards: [card('PRJ-2', { refinementWaiting: 7 })],
      jobs: [job('PRJ-2')],
    })

    await openMenu(user)

    expect(screen.queryByTestId('BoardCard.AskForProposal')).not.toBeInTheDocument()
    expect(screen.queryByTestId('BoardCard.RefinementState')).not.toBeInTheDocument()
    expect(reads('/assist')).toEqual([])
    expect(reads('/projects/p1/ai-jobs')).toEqual([])
  })
})

describe('Ask for a proposal', () => {
  it('sends the trimmed note, closes and gives the focus back to the menu', async () => {
    const { user, post } = open()
    const dialog = await openDialog(user)

    await user.type(dialog.getByRole('textbox', { name: 'Note (optional)' }), '  split the import  ')
    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(post).toHaveBeenCalledWith(
      '/issues/PRJ-2/refinement/request',
      { note: 'split the import' },
      expect.anything(),
    )
    await waitFor(async () => expect(await trigger('PRJ-2')).toHaveFocus())
  })

  it('sends no note when the field holds only spaces', async () => {
    const { user, post } = open()
    const dialog = await openDialog(user)

    await user.type(dialog.getByRole('textbox', { name: 'Note (optional)' }), '   ')
    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    await waitFor(() => expect(post).toHaveBeenCalledWith('/issues/PRJ-2/refinement/request', {}, expect.anything()))
  })

  it('sends nothing when cancelled', async () => {
    const { user, post } = open()
    const dialog = await openDialog(user)

    await user.click(dialog.getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(post).not.toHaveBeenCalled()
  })

  it('stays open with the note when the server refuses', async () => {
    drivingAFailedWrite()
    const { user, post } = open()
    post.mockRejectedValue(new ApiError(422, 'The issue is in a cut release.'))
    const dialog = await openDialog(user)

    await user.type(dialog.getByRole('textbox', { name: 'Note (optional)' }), 'split the import')
    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    await waitFor(() => expect(dialog.getByRole('button', { name: 'Ask' })).toBeEnabled())
    expect(post).toHaveBeenCalledTimes(1)
    expect(dialog.getByRole('textbox', { name: 'Note (optional)' })).toHaveValue('split the import')
  })

  it('says the key was refused and links to it', async () => {
    holdMyKey()
    gateway(refused('byo_key_rejected'))
    const { user } = open()
    const dialog = await openDialog(user)

    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    expect(await screen.findByTestId('ProjectBoard.Refinement.RunFailed')).toHaveTextContent('Your key was refused.')
    expect(screen.getByRole('link', { name: 'Check your key' })).toHaveAttribute('href', '/account/ai')
  })

  it('offers no key link when the vendor could not answer', async () => {
    holdMyKey()
    gateway(refused('byo_provider_error'))
    const { user } = open()
    const dialog = await openDialog(user)

    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    expect(await screen.findByTestId('ProjectBoard.Refinement.RunFailed')).toHaveTextContent(
      'The model vendor could not answer.',
    )
    expect(screen.queryByRole('link', { name: 'Check your key' })).not.toBeInTheDocument()
  })

  it('runs an already waiting job on the key, and asks for no note', async () => {
    holdMyKey()
    const sent = gateway()
    const { user, post } = open({ jobs: [job('PRJ-2')] })
    await stateOn('PRJ-2')
    const dialog = await openDialog(user)
    expect(dialog.queryByRole('textbox')).not.toBeInTheDocument()

    await user.click(dialog.getByRole('button', { name: 'Ask' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(post).toHaveBeenCalledWith('/issues/PRJ-2/refinement/request', {}, expect.anything())
  })

  it.each([
    { name: 'a job is running', jobs: [job('PRJ-2', RUNNING)], held: MEMBER_KEYS, reason: 'Already being proposed' },
    { name: 'a job waits and no key is held', jobs: [job('PRJ-2')], held: MEMBER_KEYS, reason: 'Waiting for a key' },
    {
      name: 'the reader may not contribute',
      jobs: [],
      held: ['project:read', 'issue:write'] satisfies PermissionKey[],
      reason: disabledReason('project:contribute'),
    },
  ])('is disabled with why when $name', async ({ jobs, held, reason }) => {
    const { user } = open({ jobs, held })
    await screen.findByText('Story PRJ-2')

    await openMenu(user)

    const entry = await askEntry()
    expect(entry).toHaveAttribute('aria-disabled', 'true')
    expect(entry).toHaveTextContent(reason)
  })

  it('is not offered for a done issue', async () => {
    const { user } = open({ cards: [card('PRJ-2', { status: DONE_STATUS })] })

    await openMenu(user)

    expect(screen.queryByTestId('BoardCard.AskForProposal')).not.toBeInTheDocument()
  })

  it('is the whole menu of a card that cannot move, beside why it cannot', async () => {
    const { user } = open({ cards: [card('PRJ-2', { typeLevel: 'EPIC', typeName: 'Epic', allowedTransitions: [] })] })

    await openMenu(user)

    expect(await askEntry()).toBeInTheDocument()
    expect(screen.getAllByRole('menuitem')).toHaveLength(1)
    expect(screen.getByTestId('ProjectBoard.Lane.none.Cell.New.Card.PRJ-2.Move.Immobile')).toBeInTheDocument()
  })

  it('gives a card that cannot move no menu with AI off', async () => {
    open({
      ai: false,
      cards: [card('PRJ-2', { typeLevel: 'EPIC', typeName: 'Epic', allowedTransitions: [], refinementWaiting: 1 })],
    })

    await stateOn('PRJ-2')

    expect(screen.queryByRole('button', { name: 'Move PRJ-2' })).not.toBeInTheDocument()
  })
})
