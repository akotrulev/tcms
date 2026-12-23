/** S3, J2 (plan 039 §10.12). */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AiJob, PermissionKey, ServerAgent } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { aProject, aServerAgent, anAiJob, anAssistModel, anAssistStatus } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { ServerAgentPage } from './ServerAgentPage'

const MODELS = [anAssistModel(), anAssistModel({ provider: 'openai', id: 'gpt-6.2-sol', label: 'GPT 6.2' })]
const SET_UP = aServerAgent({
  configured: true,
  enabled: true,
  provider: 'anthropic',
  model: 'claude-sonnet-5-5',
  keyHint: '1234',
  tokensThisMonth: 1_200_000,
  updatedAt: '2026-12-20T10:00:00Z',
})

interface World {
  agent: ServerAgent
  keys: PermissionKey[]
  /** What `GET /ai-jobs/{id}` answers. */
  job: AiJob
  enabled: boolean
}

function mockReads(overrides: Partial<World> = {}): World {
  const world: World = { agent: aServerAgent(), keys: MANAGER_KEYS, job: anAiJob(), enabled: true, ...overrides }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: world.enabled, models: world.enabled ? MODELS : [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(world.keys)
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p1', name: 'Storefront' })
    if (/^\/projects\/[^/]+\/server-agent$/.test(path)) return world.agent
    if (/^\/projects\/[^/]+\/ai-jobs\/[^/]+$/.test(path)) return world.job
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return world
}

function renderPage(client = createTestQueryClient()) {
  render(
    <TestProviders client={client} route="/projects/p1/settings/server-agent" userId="u1">
      <TooltipProvider>
        <Routes>
          <Route path="/projects/:projectId/settings/server-agent" element={<ServerAgentPage />} />
        </Routes>
      </TooltipProvider>
    </TestProviders>,
  )
  return client
}

const type = (testId: string, text: string) => userEvent.type(screen.getByTestId(testId), text)

describe('Server agent', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('AC8 TP-182: not set up shows an empty form, and Save waits for a key', async () => {
    mockReads()
    renderPage()

    expect(await screen.findByTestId('ServerAgent.KeyInput')).toHaveValue('')
    expect(screen.getByTestId('ServerAgent.State')).toHaveTextContent('Not set up')
    expect(screen.getByTestId('ServerAgent.SaveButton')).toBeDisabled()
    expect(screen.getByTestId('ServerAgent.CheckButton')).toBeDisabled()
    expect(screen.getByTestId('ServerAgent.RemoveButton')).toBeDisabled()
  })

  it('AC8 TP-182: a Member who types the address is told it is not theirs', async () => {
    mockReads({ keys: MEMBER_KEYS })
    renderPage()

    expect(await screen.findByTestId('ServerAgent.Forbidden')).toHaveTextContent('Only a Manager')
    expect(screen.queryByTestId('ServerAgent.Form')).not.toBeInTheDocument()
  })

  it('AC24 TP-182: with AI off the page is not found', async () => {
    mockReads({ enabled: false })
    renderPage()

    expect(await screen.findByTestId('NotFound')).toBeInTheDocument()
  })

  it('AC8 AC9 TP-183: the first save sends the key, then the field is empty again', async () => {
    mockReads()
    const put = vi.spyOn(api, 'put').mockResolvedValue(SET_UP as never)
    renderPage()

    await screen.findByTestId('ServerAgent.KeyInput')
    await type('ServerAgent.KeyInput', 'sk-ant-secret-1234')
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))

    await waitFor(() => expect(screen.getByTestId('ServerAgent.State')).toHaveTextContent('On'))
    expect(put).toHaveBeenCalledWith(
      '/projects/p1/server-agent',
      {
        provider: 'anthropic',
        model: 'claude-sonnet-5-5',
        apiKey: 'sk-ant-secret-1234',
        enabled: true,
        monthlyTokenBudget: 2_000_000,
        dailyDigest: true,
      },
      expect.anything(),
    )
    expect(screen.getByTestId('ServerAgent.KeyInput')).toHaveValue('')
    expect(screen.getByTestId('ServerAgent.Form')).toHaveTextContent('ends in 1234')
  })

  it('AC9 TP-183: an edit with the key left empty sends none, and another vendor needs its own', async () => {
    mockReads({ agent: SET_UP })
    const put = vi.spyOn(api, 'put').mockResolvedValue(SET_UP as never)
    renderPage()

    expect(await screen.findByTestId('ServerAgent.KeyInput')).toHaveValue('')
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))
    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(put.mock.calls[0]?.[1]).not.toHaveProperty('apiKey')

    await userEvent.selectOptions(screen.getByTestId('ServerAgent.ModelSelect'), 'openai:gpt-6.2-sol')
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))
    expect(await screen.findByText('A different vendor needs its own key.')).toBeInTheDocument()
    expect(put).toHaveBeenCalledTimes(1)
  })

  it('AC9 TP-188: after a save the query cache holds the hint and never the key', async () => {
    mockReads()
    vi.spyOn(api, 'put').mockResolvedValue(SET_UP as never)
    const client = renderPage()

    await screen.findByTestId('ServerAgent.KeyInput')
    await type('ServerAgent.KeyInput', 'sk-ant-marker-9999')
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))
    await waitFor(() => expect(screen.getByTestId('ServerAgent.Form')).toHaveTextContent('ends in 1234'))

    const cached = JSON.stringify([
      client.getQueryCache().getAll().map((q) => q.state.data),
      client.getMutationCache().getAll().map((m) => m.state.variables),
    ])
    expect(cached).toContain('1234')
    expect(cached).not.toContain('marker')
  })

  it('AC15 TP-184: shows the month’s use against the budget, and says when it is spent', async () => {
    mockReads({ agent: SET_UP })
    renderPage()

    expect(await screen.findByTestId('ServerAgent.Usage')).toHaveTextContent('1,200,000 of 2,000,000')
    expect(screen.getByTestId('ServerAgent.UsageBar')).toHaveAttribute('aria-valuenow', '60')
    expect(screen.getByTestId('ServerAgent.Usage')).not.toHaveTextContent('spent')
  })

  it.each([
    [2_000_000, '100'],
    [2_500_000, '100'],
  ])('AC15 TP-184: %i tokens of 2,000,000 reads spent with a full bar', async (tokensThisMonth, share) => {
    mockReads({ agent: { ...SET_UP, tokensThisMonth } })
    renderPage()

    expect(await screen.findByTestId('ServerAgent.Usage')).toHaveTextContent('the budget is spent')
    expect(screen.getByTestId('ServerAgent.UsageBar')).toHaveAttribute('aria-valuenow', share)
  })

  it('AC17 TP-184: a refused key is named, with what to do', async () => {
    mockReads({ agent: { ...SET_UP, keyRefusedCode: 'byo_key_rejected' } })
    renderPage()

    expect(await screen.findByTestId('ServerAgent.KeyRefused')).toHaveTextContent('byo_key_rejected')
    expect(screen.getByTestId('ServerAgent.KeyRefused')).toHaveTextContent('save a new key')
    expect(screen.getByTestId('ServerAgent.State')).toHaveTextContent('Key refused')
  })

  it('AC17 TP-184: switched off reads Off', async () => {
    mockReads({ agent: { ...SET_UP, enabled: false } })
    renderPage()

    expect(await screen.findByTestId('ServerAgent.State')).toHaveTextContent('Off')
  })

  it.each([
    ['999', 'At least 1,000 tokens.'],
    ['1000', null],
    ['1000000000', null],
    ['1000000001', 'At most 1,000,000,000 tokens.'],
    ['a lot', 'Enter a whole number of tokens.'],
  ])('AC8 TP-187: a budget of %s', async (budget, message) => {
    mockReads({ agent: SET_UP })
    const put = vi.spyOn(api, 'put').mockResolvedValue(SET_UP as never)
    renderPage()

    await userEvent.clear(await screen.findByTestId('ServerAgent.BudgetInput'))
    await type('ServerAgent.BudgetInput', budget)
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))

    if (message) {
      expect(await screen.findByText(message)).toBeInTheDocument()
      expect(put).not.toHaveBeenCalled()
    } else {
      await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    }
  })

  it.each([
    ['on', true],
    ['off', false],
  ])('049 AC24 TP-104: the daily digest switch shows the saved value, %s, and a save sends it changed', async (_, saved) => {
    mockReads({ agent: { ...SET_UP, dailyDigest: saved } })
    const put = vi.spyOn(api, 'put').mockResolvedValue(SET_UP as never)
    renderPage()

    const digest = await screen.findByRole('switch', { name: 'Daily digest' })
    expect(digest).toHaveAttribute('aria-checked', String(saved))

    await userEvent.click(digest)
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))

    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(put.mock.calls[0]?.[1]).toHaveProperty('dailyDigest', !saved)
  })

  it('AC8 puts the API’s refusal of a model on the model field', async () => {
    mockReads({ agent: SET_UP })
    drivingAFailedWrite()
    vi.spyOn(api, 'put').mockRejectedValue(
      new ApiError(400, 'Invalid', { model: ['Not offered here.'] }),
    )
    renderPage()

    await userEvent.click(await screen.findByTestId('ServerAgent.SaveButton'))

    expect(await screen.findByText('Not offered here.')).toBeInTheDocument()
  })

  it('AC8 TP-186: Remove asks first, then the page reads not set up', async () => {
    const world = mockReads({ agent: SET_UP })
    const del = vi.spyOn(api, 'del').mockImplementation((async () => {
      world.agent = aServerAgent()
    }) as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('ServerAgent.RemoveButton'))
    expect(del).not.toHaveBeenCalled()
    await userEvent.click(screen.getByTestId('ServerAgent.Confirm.Submit'))

    await waitFor(() => expect(screen.getByTestId('ServerAgent.State')).toHaveTextContent('Not set up'))
    expect(del).toHaveBeenCalledWith('/projects/p1/server-agent', expect.anything())
  })

  it('AC8 AC10 J2 TP-185 TP-194: set up, save, check, and the job turns done', async () => {
    const world = mockReads()
    vi.spyOn(api, 'put').mockImplementation((async () => (world.agent = SET_UP)) as never)
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      world.job = anAiJob({
        state: 'DONE',
        waitingReason: null,
        model: 'claude-sonnet-5-5',
        inputTokens: 900,
        outputTokens: 100,
        summary: 'This is Storefront.',
      })
      return anAiJob({ state: 'QUEUED', waitingReason: null })
    }) as never)
    renderPage()

    await screen.findByTestId('ServerAgent.KeyInput')
    await type('ServerAgent.KeyInput', 'sk-ant-secret-1234')
    await userEvent.click(screen.getByTestId('ServerAgent.SaveButton'))
    await waitFor(() => expect(screen.getByTestId('ServerAgent.CheckButton')).toBeEnabled())
    await userEvent.click(screen.getByTestId('ServerAgent.CheckButton'))

    expect(post).toHaveBeenCalledWith('/projects/p1/server-agent/check', undefined, expect.anything())
    const result = await screen.findByTestId('ServerAgent.CheckResult')
    await waitFor(() => expect(result).toHaveTextContent('Done'))
    expect(result).toHaveTextContent('claude-sonnet-5-5 · 1,000 tokens')
    expect(result).toHaveTextContent('This is Storefront.')
  })

  it('AC10 AC17 J2 TP-185 TP-194: a failed check says why and the refusal marks the form', async () => {
    const world = mockReads({ agent: SET_UP })
    vi.spyOn(api, 'post').mockImplementation((async () => {
      world.agent = { ...SET_UP, keyRefusedCode: 'byo_key_rejected' }
      return anAiJob({ state: 'WAITING', waitingReason: 'KEY_REFUSED', errorCode: 'byo_key_rejected' })
    }) as never)
    world.job = anAiJob({ state: 'WAITING', waitingReason: 'KEY_REFUSED', errorCode: 'byo_key_rejected' })
    renderPage()

    await userEvent.click(await screen.findByTestId('ServerAgent.CheckButton'))

    const result = await screen.findByTestId('ServerAgent.CheckResult')
    expect(within(result).getByText(/key was refused/)).toBeInTheDocument()
    expect(result).toHaveTextContent('byo_key_rejected')
    expect(await screen.findByTestId('ServerAgent.KeyRefused')).toBeInTheDocument()
  })

  it('AC10 says when the check could not be queued', async () => {
    mockReads({ agent: SET_UP })
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(409, 'Not set up'))
    renderPage()

    await userEvent.click(await screen.findByTestId('ServerAgent.CheckButton'))

    expect(await screen.findByTestId('ServerAgent.CheckFailed')).toBeInTheDocument()
  })
})
