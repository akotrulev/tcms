/**
 * S1, the panel (spec `## Experience`): every state, over a `fetch` double answering with the gateway's
 * pinned frames.
 */
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useNavigate } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { accessToken } from '../../auth/accessToken'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { installFaultConsole } from '../../lib/devFaults'
import { aProject, anAssistModel, anAssistStatus } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { Assistant } from './Assistant'
import { saveModelKey } from './keyStore'
import {
  FIXTURE,
  openStream,
  problemResponse,
  recording,
  sseResponse,
  type SentRequest,
} from './testSupport'

const P1 = '11111111-1111-4111-8111-111111111111'
const P2 = '11111111-1111-4111-8111-111111111112'
const KEY = 'sk-ant-test-key-WXYZ'

let sent: SentRequest[]
/** The console switches `installFaultConsole` puts on `window`. */
const faults = () =>
  (window as unknown as { tcmsFaults?: Record<'off' | 'hang' | 'drift' | 'expire', () => void> }).tcmsFaults
let answer: (request: SentRequest) => Response | Promise<Response>
const reportUnauthorized = vi.fn()

function reads(status: unknown = anAssistStatus({ models: [anAssistModel()] })) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') {
      if (status instanceof Error) throw status
      return status
    }
    if (path === '/projects') {
      return [aProject({ id: P1, name: 'Online Banking' }), aProject({ id: P2, key: 'MOB', name: 'Mobile' })]
    }
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

let goTo: (path: string) => void
function Navigator() {
  const navigate = useNavigate()
  goTo = (path) => void navigate(path)
  return null
}

const recoveryValue = {
  reportUnauthorized,
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function renderAssistant(route = `/projects/${P1}/cases`) {
  return render(
    <TestProviders client={createTestQueryClient()} route={route} userId="u1">
      <SessionRecoveryContext value={recoveryValue}>
        <Navigator />
        <Assistant />
      </SessionRecoveryContext>
    </TestProviders>,
  )
}

const addKey = () =>
  saveModelKey('u1', { key: KEY, provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

async function openPanel() {
  const user = userEvent.setup()
  await user.click(await screen.findByTestId('Assistant.OpenButton'))
  await screen.findByTestId('Assistant.Panel')
  return user
}

async function ask(user: ReturnType<typeof userEvent.setup>, text = 'What is here?') {
  await user.type(screen.getByTestId('Assistant.Input'), `${text}{Enter}`)
}

const chats = () => sent.filter((request) => request.url === '/api/chat')

beforeEach(() => {
  vi.restoreAllMocks()
  reportUnauthorized.mockReset()
  sent = []
  answer = () => sseResponse(FIXTURE.frames)
  accessToken.set('session-token')
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = recording(input, init)
    sent.push(request)
    return answer(request)
  })
  reads()
})

afterEach(() => {
  accessToken.clear()
  vi.unstubAllGlobals()
  faults()?.off()
})

describe('where the assistant shows', () => {
  it.each(['/', '/my-work', `/projects/${P1}/cases`, '/issues/PRJ-1', '/account/assistants'])(
    'AC2 TP-164 offers Ask on %s',
    async (route) => {
      renderAssistant(route)
      expect(await screen.findByTestId('Assistant.OpenButton')).toBeInTheDocument()
    },
  )

  it('AC2 TP-164 opens on Mod+J with focus in the input, and Esc closes it', async () => {
    addKey()
    renderAssistant()
    await screen.findByTestId('Assistant.OpenButton')
    const user = userEvent.setup()

    await user.keyboard('{Control>}j{/Control}')

    await waitFor(() => expect(screen.getByTestId('Assistant.Input')).toHaveFocus())
    await user.keyboard('{Escape}')
    await waitFor(() => expect(screen.queryByTestId('Assistant.Panel')).not.toBeInTheDocument())
  })

  it('AC24 TP-165 shows nothing and calls nothing when AI is off', async () => {
    reads(anAssistStatus({ enabled: false, models: [] }))
    renderAssistant()
    await waitFor(() => expect(api.get).toHaveBeenCalledWith('/assist', expect.anything()))

    await userEvent.setup().keyboard('{Control>}j{/Control}')

    expect(screen.queryByTestId('Assistant.OpenButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Assistant.Panel')).not.toBeInTheDocument()
    expect(sent).toHaveLength(0)
  })

  it('AC24 TP-166 shows nothing while it is unknown whether AI is on, or when that cannot be read', async () => {
    drivingAFailedRead()
    reads(new Error('down'))
    renderAssistant()

    expect(screen.queryByTestId('Assistant.OpenButton')).not.toBeInTheDocument()
    await waitFor(() => expect(api.get).toHaveBeenCalledWith('/assist', expect.anything()))
    expect(screen.queryByTestId('Assistant.OpenButton')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})

describe('the panel', () => {
  it('AC3 TP-167 says there is no key, links to add one, and calls no model', async () => {
    renderAssistant()
    const user = await openPanel()

    expect(screen.getByTestId('Assistant.NoKey')).toBeInTheDocument()
    expect(screen.getByTestId('Assistant.AddKeyLink')).toHaveAttribute('href', '/account/ai')
    await ask(user)

    expect(screen.getByTestId('Assistant.SendButton')).toBeDisabled()
    expect(sent).toHaveLength(0)
  })

  it('AC2 TP-168 sends the question, the page and the project, with the key in its headers only', async () => {
    addKey()
    renderAssistant(`/projects/${P1}/cases/TC-1`)
    const user = await openPanel()

    await user.type(screen.getByTestId('Assistant.Input'), '   ')
    expect(screen.getByTestId('Assistant.SendButton')).toBeDisabled()
    await user.clear(screen.getByTestId('Assistant.Input'))
    await ask(user)

    await waitFor(() => expect(chats()).toHaveLength(1))
    const [request] = chats()
    expect(request.method).toBe('POST')
    for (const name of FIXTURE.request.headers) expect(request.headers).toHaveProperty(name)
    expect(request.headers).toMatchObject({
      authorization: 'Bearer session-token',
      'x-model-key': KEY,
      'x-model-id': 'claude-sonnet-5-5',
      'x-tcms-project': P1,
    })
    const body = JSON.parse(request.body) as Record<string, unknown>
    expect(body).toEqual({ ...FIXTURE.request.body, threadId: expect.any(String) })
    expect(request.body).not.toContain(KEY)
  })

  it('AC2 TP-172 sends no project and no page outside one', async () => {
    addKey()
    renderAssistant('/my-work')
    const user = await openPanel()
    await ask(user)

    await waitFor(() => expect(chats()).toHaveLength(1))
    expect(chats()[0].headers).not.toHaveProperty('x-tcms-project')
    expect(JSON.parse(chats()[0].body)).not.toHaveProperty('page')
    expect(screen.getByTestId('Assistant.Scope')).toHaveTextContent('All your projects')
  })

  it('AC7 TP-172 keeps a conversation to its project', async () => {
    addKey()
    renderAssistant()
    const user = await openPanel()
    await ask(user, 'In the bank')
    await screen.findByText('Done.')

    act(() => goTo(`/projects/${P2}/cases`))
    await waitFor(() => expect(screen.getByTestId('Assistant.Scope')).toHaveTextContent('Mobile'))
    expect(screen.queryByTestId('Assistant.Exchange')).not.toBeInTheDocument()
    await ask(user, 'On the phone')
    await waitFor(() => expect(chats()).toHaveLength(2))

    const threads = chats().map((request) => (JSON.parse(request.body) as { threadId: string }).threadId)
    expect(threads[0]).not.toBe(threads[1])
  })

  it('AC2 TP-169 renders the answer as it arrives, with its tool activity, and Stop keeps what came', async () => {
    addKey()
    const stream = openStream()
    answer = () => stream.response
    renderAssistant()
    const user = await openPanel()
    await ask(user)

    await act(async () => {
      stream.push(FIXTURE.frames[0])
      stream.push({ type: 'text-delta', text: 'First words' })
    })

    expect(await screen.findByText('First words')).toBeInTheDocument()
    expect(screen.getByTestId('Assistant.Tool')).toHaveTextContent('write suite · working')
    await act(async () => stream.push(FIXTURE.frames[2]))
    await waitFor(() => expect(screen.getByTestId('Assistant.Tool')).toHaveTextContent('write suite · done'))

    await user.click(screen.getByTestId('Assistant.StopButton'))

    await screen.findByText('Stopped.')
    expect(screen.getByText('First words')).toBeInTheDocument()
    expect(chats()[0].signal?.aborted).toBe(true)
    expect(stream.cancelled()).toBe(true)
    expect(screen.getByTestId('Assistant.SendButton')).toBeInTheDocument()
  })

  it('AC6 TP-169 shows a refused tool as refused', async () => {
    addKey()
    answer = () => sseResponse(FIXTURE.refusedDelete)
    renderAssistant()
    const user = await openPanel()
    await ask(user)

    await waitFor(() => expect(screen.getByTestId('Assistant.Tool')).toHaveTextContent('refused'))
  })

  it.each([
    [422, 'byo_key_rejected', 'Your key was refused', 'Assistant.AddKeyLink'],
    [402, 'byo_quota_exhausted', 'Your key’s quota is used up', 'Assistant.AddKeyLink'],
    [403, 'byo_model_not_allowed', 'That model is not available here', 'Assistant.AddKeyLink'],
    [429, 'byo_rate_limited', 'The vendor is limiting your key', 'Assistant.RetryButton'],
    [429, 'rate_limited', 'Too many messages', 'Assistant.RetryButton'],
    [502, 'byo_provider_error', 'The model vendor could not answer', 'Assistant.RetryButton'],
    [503, 'tools_unavailable', 'The app’s tools could not be reached', 'Assistant.RetryButton'],
    [503, 'unavailable', 'The assistant is unavailable', 'Assistant.RetryButton'],
  ])('AC1 AC2 TP-170 %i %s says so, offers its action and keeps the key', async (status, code, title, action) => {
    addKey()
    answer = () => problemResponse(status, code, code === 'rate_limited' ? { 'retry-after': '12' } : {})
    renderAssistant()
    const user = await openPanel()
    await ask(user)

    const failure = await screen.findByTestId('Assistant.Failure')
    expect(failure).toHaveTextContent(title)
    expect(within(failure).getByTestId(action)).toBeInTheDocument()
    expect(sessionStorage.getItem('tcms.ai-key:u1')).toContain(KEY)
    expect(chats()).toHaveLength(1)
    if (code === 'rate_limited') expect(failure).toHaveTextContent('12 seconds')
  })

  it('AC2 TP-170 reads a network failure as unavailable, and Try again sends the question again', async () => {
    addKey()
    answer = () => {
      throw new TypeError('Failed to fetch')
    }
    renderAssistant()
    const user = await openPanel()
    await ask(user)
    expect(await screen.findByTestId('Assistant.Failure')).toHaveTextContent('The assistant is unavailable')

    answer = () => sseResponse(FIXTURE.frames)
    await user.click(screen.getByTestId('Assistant.RetryButton'))

    await screen.findByText('Done.')
    expect(screen.getAllByTestId('Assistant.Exchange')).toHaveLength(1)
    expect(screen.queryByTestId('Assistant.Failure')).not.toBeInTheDocument()
  })

  it('AC2 TP-170 reads an error frame, and a stream that just ends, as failures', async () => {
    addKey()
    answer = () => sseResponse([{ type: 'text-delta', text: 'Half' }, { type: 'error', code: 'byo_quota_exhausted' }])
    renderAssistant()
    const user = await openPanel()
    await ask(user)
    expect(await screen.findByTestId('Assistant.Failure')).toHaveTextContent('quota')
    expect(screen.getByText('Half')).toBeInTheDocument()

    answer = () => sseResponse([{ type: 'text-delta', text: 'Cut' }])
    await ask(user, 'Again')
    await waitFor(() => expect(screen.getAllByTestId('Assistant.Failure')).toHaveLength(2))
  })

  it('AC2 TP-171 a hung gateway ends in the timeout state', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    installFaultConsole()
    addKey()
    renderAssistant()
    const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime })
    await user.click(await screen.findByTestId('Assistant.OpenButton'))
    faults()!.hang()
    await ask(user)

    await act(() => vi.advanceTimersByTimeAsync(90_000))

    expect(await screen.findByTestId('Assistant.Failure')).toHaveTextContent('took too long')
    expect(sent).toHaveLength(0)
  })

  it('AC2 TP-171 a drifted answer reads as failed, not as an empty one', async () => {
    installFaultConsole()
    addKey()
    renderAssistant()
    const user = await openPanel()
    faults()!.drift()
    await ask(user)

    expect(await screen.findByTestId('Assistant.Failure')).toHaveTextContent('unavailable')
  })

  it('AC2 TP-171 an expired session asks for a sign-in once and the next try goes through', async () => {
    installFaultConsole()
    addKey()
    renderAssistant()
    const user = await openPanel()
    faults()!.expire()
    await ask(user)

    expect(await screen.findByTestId('Assistant.Failure')).toHaveTextContent('Your session ended')
    expect(reportUnauthorized).toHaveBeenCalledTimes(1)
    await user.click(screen.getByTestId('Assistant.RetryButton'))
    await screen.findByText('Done.')
  })

  it('AC25 TP-173 keeps the conversation in memory only, and New conversation clears it', async () => {
    addKey()
    renderAssistant()
    const user = await openPanel()
    await ask(user, 'marker-question')
    await screen.findByText('Done.')

    const everything = JSON.stringify({ ...localStorage }) + JSON.stringify({ ...sessionStorage })
    expect(everything).not.toContain('marker-question')
    expect(everything).not.toContain('Done.')
    await user.click(screen.getByTestId('Assistant.CloseButton'))
    await user.click(screen.getByTestId('Assistant.OpenButton'))
    expect(screen.getByText('marker-question')).toBeInTheDocument()

    await user.click(screen.getByTestId('Assistant.NewConversationButton'))
    expect(screen.queryByTestId('Assistant.Exchange')).not.toBeInTheDocument()
  })

  it('AC2 TP-181 is a labelled dialog that says once where answers go, and gives focus back', async () => {
    addKey()
    renderAssistant()
    const user = await openPanel()

    expect(screen.getByRole('dialog', { name: 'Assistant' })).toBeInTheDocument()
    expect(screen.getAllByTestId('Assistant.VendorNotice')).toHaveLength(1)
    expect(screen.getByTestId('Assistant.VendorNotice')).toHaveTextContent('Anthropic')
    await user.click(screen.getByTestId('Assistant.CloseButton'))

    await waitFor(() => expect(screen.getByTestId('Assistant.OpenButton')).toHaveFocus())
  })
})
