/** S4, J3 (plan 039 §10.12). */
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { AiJob, PermissionKey, ServerAgent } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { aServerAgent, aUserRef, anAiJob, anAiJobPage, anAssistStatus } from '../../test/fixtures'
import { AUTOMATION_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { AiWorkPage } from './AiWorkPage'
import { forgetModelKey, saveModelKey } from './keyStore'
import { problemResponse, recording, type SentRequest } from './testSupport'

interface World {
  jobs: AiJob[]
  total?: number
  keys: PermissionKey[]
  agent: ServerAgent
  fails: boolean
}

function mockReads(overrides: Partial<World> = {}) {
  const world: World = { jobs: [anAiJob()], keys: MEMBER_KEYS, agent: aServerAgent(), fails: false, ...overrides }
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus()
    if (path.startsWith('/me/permissions')) return heldPermissions(world.keys)
    if (/\/server-agent$/.test(path)) return world.agent
    if (/\/ai-jobs\?/.test(path)) {
      if (world.fails) throw new Error('down')
      return anAiJobPage({ items: world.jobs, total: world.total ?? world.jobs.length })
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return { world, get, reads: () => get.mock.calls.filter(([path]) => /\/ai-jobs\?/.test(String(path))).length }
}

/** The gateway's run route. */
function gateway(answer: (request: SentRequest) => Response) {
  const sent: SentRequest[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = recording(input, init)
    sent.push(request)
    return answer(request)
  }))
  return sent
}

const accepted = () => new Response(null, { status: 202 })
const giveKey = () =>
  saveModelKey('u1', { key: 'sk-ant-mine-0000', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

function renderPage(route = '/projects/p1/ai') {
  const client = createTestQueryClient()
  render(
    <TestProviders client={client} route={route} userId="u1">
      <TooltipProvider>
        <Routes>
          <Route path="/projects/:projectId/ai" element={<AiWorkPage />} />
        </Routes>
      </TooltipProvider>
    </TestProviders>,
  )
  return client
}

const rows = () => screen.findAllByTestId('AiWork.Row')

describe('AI work', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    forgetModelKey('u1')
  })
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
    forgetModelKey('u1')
  })

  it('AC12 TP-189: says there is no AI work yet', async () => {
    mockReads({ jobs: [] })
    renderPage()

    expect(await screen.findByTestId('AiWork.Empty')).toHaveTextContent('No AI work yet')
  })

  it('AC12 TP-189: a failed read is a failure, not an empty list', async () => {
    drivingAFailedRead()
    mockReads({ fails: true })
    renderPage()

    expect(await screen.findByTestId('AiWork.Region.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('AiWork.Empty')).not.toBeInTheDocument()
  })

  it.each([
    ['NEEDS_A_PERSON', 'It needs a person to run it'],
    ['NO_SERVER_AGENT', 'No server agent is set up'],
    ['SERVER_AGENT_OFF', 'The server agent is switched off'],
    ['KEY_REFUSED', 'The server agent’s key was refused'],
    ['BUDGET_SPENT', 'This month’s budget is spent'],
  ] as const)('AC12 TP-189: waiting for %s reads as a sentence', async (waitingReason, sentence) => {
    mockReads({ jobs: [anAiJob({ waitingReason })] })
    renderPage()

    expect((await rows())[0]).toHaveTextContent(sentence)
  })

  it('AC20 TP-189: a row says what, who asked, who paid, the model and the tokens', async () => {
    mockReads({
      jobs: [
        anAiJob({
          id: 'a',
          state: 'DONE',
          waitingReason: null,
          requestedBy: aUserRef({ displayName: 'Dana' }),
          payer: 'PERSON',
          paidBy: aUserRef({ id: 'u2', displayName: 'Sam' }),
          model: 'claude-sonnet-5-5',
          inputTokens: 1000,
          outputTokens: 234,
          summary: 'Named the project.',
        }),
        anAiJob({ id: 'b', state: 'DONE', waitingReason: null, payer: 'SERVER_AGENT' }),
      ],
    })
    renderPage()

    const [mine, theirs] = await rows()
    for (const text of ['Check the server agent', 'Done', 'Dana', 'Sam', 'claude-sonnet-5-5', '1,234', 'Named the project.']) {
      expect(mine).toHaveTextContent(text)
    }
    expect(theirs).toHaveTextContent('Automatic')
    expect(theirs).toHaveTextContent('Server agent')
  })

  it('AC12 TP-189: the line above the list says how the server agent is', async () => {
    mockReads({ agent: aServerAgent({ configured: true, enabled: true }) })
    renderPage()

    expect(await screen.findByTestId('AiWork.ServerAgent')).toHaveTextContent('Set up and on')
  })

  it.each([
    ['WAITING', true, true, false],
    ['QUEUED', true, true, false],
    ['RUNNING', false, true, false],
    ['FAILED', false, false, true],
    ['DONE', false, false, false],
    ['CANCELLED', false, false, false],
  ] as const)('AC18 AC19 TP-192: a %s job offers Run %s, Cancel %s, Retry %s', async (state, run, cancel, retry) => {
    giveKey()
    mockReads({ jobs: [anAiJob({ state, waitingReason: state === 'WAITING' ? 'NO_SERVER_AGENT' : null })] })
    renderPage()

    const row = within((await rows())[0] as HTMLElement)
    expect(row.queryByTestId('AiWork.RunButton') !== null).toBe(run)
    expect(row.queryByTestId('AiWork.CancelButton') !== null).toBe(cancel)
    expect(row.queryByTestId('AiWork.RetryButton') !== null).toBe(retry)
  })

  it('AC13 AC19 TP-191: without project:contribute the actions are disabled and the list still reads', async () => {
    giveKey()
    mockReads({ keys: AUTOMATION_KEYS, jobs: [anAiJob(), anAiJob({ id: 'f', state: 'FAILED', waitingReason: null })] })
    renderPage()

    await rows()
    await waitFor(() => expect(screen.getByTestId('AiWork.RunButton')).toBeDisabled())
    expect(screen.getByTestId('AiWork.CancelButton')).toBeDisabled()
    expect(screen.getByTestId('AiWork.RetryButton')).toBeDisabled()
  })

  it('AC13 TP-191: without it, nobody is sent to add a key they could not use', async () => {
    mockReads({ keys: AUTOMATION_KEYS })
    renderPage()

    await rows()
    await waitFor(() => expect(screen.getByTestId('AiWork.RunButton')).toBeDisabled())
    expect(screen.queryByTestId('AiWork.AddKeyLink')).not.toBeInTheDocument()
  })

  it.each([
    ['cancel', 'WAITING', 'AiWork.CancelButton'],
    ['retry', 'FAILED', 'AiWork.RetryButton'],
  ] as const)('AC18 AC19 TP-192: %s posts and reads the list again', async (action, state, testId) => {
    const { reads } = mockReads({ jobs: [anAiJob({ state, waitingReason: null })] })
    const post = vi.spyOn(api, 'post').mockResolvedValue(anAiJob() as never)
    renderPage()

    await userEvent.click(await screen.findByTestId(testId))

    await waitFor(() => expect(reads()).toBeGreaterThan(1))
    expect(post).toHaveBeenCalledWith(`/projects/p1/ai-jobs/aj1/${action}`, undefined, expect.anything())
  })

  it('AC13 J3 TP-190 TP-195: with no key, offers to add one and calls no gateway', async () => {
    const sent = gateway(accepted)
    mockReads()
    renderPage()

    expect(await screen.findByTestId('AiWork.AddKeyLink')).toHaveAttribute('href', '/account/ai')
    expect(screen.queryByTestId('AiWork.RunButton')).not.toBeInTheDocument()
    expect(sent).toHaveLength(0)
  })

  it('AC13 AC20 J3 TP-190 TP-195: run on my key, running, then done and paid by the person', async () => {
    giveKey()
    const { world } = mockReads()
    const sent = gateway(() => {
      world.jobs = [anAiJob({ state: 'RUNNING', waitingReason: null, payer: 'PERSON', paidBy: aUserRef() })]
      return accepted()
    })
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const client = renderPage()

    await userEvent.click(await screen.findByTestId('AiWork.RunButton'), { advanceTimers: vi.advanceTimersByTime })

    await waitFor(() => expect(screen.getByTestId('AiWork.Row')).toHaveTextContent('Running'))
    expect(sent).toHaveLength(1)
    expect(sent[0]?.url).toBe('/api/assist/jobs/aj1/run')
    expect(sent[0]?.headers).toMatchObject({ 'x-model-key': 'sk-ant-mine-0000', 'x-model-id': 'claude-sonnet-5-5' })
    expect(JSON.parse(sent[0]?.body ?? '')).toEqual({ projectId: 'p1' })

    world.jobs = [anAiJob({ state: 'DONE', waitingReason: null, payer: 'PERSON', paidBy: aUserRef() })]
    await act(() => vi.advanceTimersByTimeAsync(5_000))

    await waitFor(() => expect(screen.getByTestId('AiWork.Row')).toHaveTextContent('Done'))
    expect(screen.getByTestId('AiWork.Row')).toHaveTextContent('A. Person')
    const cached = JSON.stringify([
      client.getQueryCache().getAll().map((q) => [q.queryKey, q.state.data]),
      client.getMutationCache().getAll().map((m) => m.state.variables),
    ])
    expect(cached).not.toContain('sk-ant-mine')
  })

  it.each([
    [409, 'job-not-claimable', 'already taken'],
    [422, 'byo_key_rejected', 'key was refused'],
    [403, 'byo_model_not_allowed', 'model is not available'],
    [403, 'forbidden', 'Not allowed'],
    [503, 'unavailable', 'unavailable'],
  ])('AC13 AC14 TP-190: a %i %s says so and reads the list again', async (status, code, words) => {
    giveKey()
    const { reads } = mockReads()
    gateway(() => problemResponse(status, code))
    renderPage()

    await userEvent.click(await screen.findByTestId('AiWork.RunButton'))

    expect(await screen.findByTestId('AiWork.RunFailed')).toHaveTextContent(new RegExp(words, 'i'))
    await waitFor(() => expect(reads()).toBeGreaterThan(1))
  })

  it.each(['QUEUED', 'RUNNING'] as const)('AC12 AC20 TP-193: reads again 5 s after a %s job, not before', async (state) => {
    vi.useFakeTimers()
    const { reads } = mockReads({ jobs: [anAiJob({ state, waitingReason: null })] })
    renderPage()
    await act(() => vi.advanceTimersByTimeAsync(50))
    const first = reads()

    await act(() => vi.advanceTimersByTimeAsync(4_800))
    expect(reads()).toBe(first)
    await act(() => vi.advanceTimersByTimeAsync(200))
    expect(reads()).toBe(first + 1)
  })

  it('AC12 TP-193: nothing in flight, nothing read again', async () => {
    vi.useFakeTimers()
    const { reads } = mockReads()
    renderPage()
    await act(() => vi.advanceTimersByTimeAsync(50))
    const first = reads()

    await act(() => vi.advanceTimersByTimeAsync(20_000))

    expect(reads()).toBe(first)
  })

  it('AC20 TP-193: a failed refresh keeps the rows and marks them stale', async () => {
    drivingAFailedRead()
    vi.useFakeTimers()
    const { world } = mockReads({ jobs: [anAiJob({ state: 'RUNNING', waitingReason: null })] })
    renderPage()
    await act(() => vi.advanceTimersByTimeAsync(50))
    world.fails = true

    await act(() => vi.advanceTimersByTimeAsync(5_100))

    expect(screen.getByTestId('AiWork.Region.Stale')).toBeInTheDocument()
    expect(screen.getByTestId('AiWork.Row')).toBeInTheDocument()
  })

  it('AC20 pages through more work than one page holds', async () => {
    const { get } = mockReads({ total: 120 })
    renderPage()

    expect(await screen.findByTestId('AiWork.Previous')).toBeDisabled()
    await userEvent.click(screen.getByTestId('AiWork.Next'))

    await waitFor(() => expect(get).toHaveBeenCalledWith('/projects/p1/ai-jobs?page=1&size=50', expect.anything()))
  })

  it('AC19 announces nothing of its own when a cancel is refused, and reads again', async () => {
    drivingAFailedWrite()
    const { reads } = mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(new Error('409'))
    renderPage()

    await userEvent.click(await screen.findByTestId('AiWork.CancelButton'))

    await waitFor(() => expect(reads()).toBeGreaterThan(1))
  })
})

describe('Sort unsorted issues (plan 040)', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it.each([
    [1, 'Queued 1 issue.'],
    [0, 'None needed it.'],
  ])('says what queueing %i came to', async (queued, sentence) => {
    mockReads({ jobs: [] })
    const post = vi.spyOn(api, 'post').mockResolvedValue({ queued })
    renderPage()
    // Re-queried each time: the permission read replaces the disabled button's wrapper.
    await waitFor(() => expect(screen.getByTestId('AiWork.SortUnsortedButton')).toBeEnabled())

    await userEvent.click(screen.getByTestId('AiWork.SortUnsortedButton'))

    expect(await screen.findByText(sentence)).toBeInTheDocument()
    expect(post).toHaveBeenCalledWith('/projects/p1/sorting/request')
  })

  it('is disabled, not hidden, without project:contribute', async () => {
    mockReads({ keys: ['project:read'] })
    renderPage()

    expect(await screen.findByTestId('AiWork.SortUnsortedButton')).toBeDisabled()
  })
})
