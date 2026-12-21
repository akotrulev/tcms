/** S2, `/account/ai`: testing, keeping and forgetting the person's own key (spec `## Experience`). */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { accessToken } from '../../auth/accessToken'
import { anAssistModel, anAssistStatus } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { jsonResponse, problemResponse, recording, type SentRequest } from '../assistant/testSupport'
import { AiKeyPage } from './AiKeyPage'

const MODELS = [
  anAssistModel(),
  anAssistModel({ id: 'claude-haiku-5-5', label: 'Claude Haiku 5.5' }),
  anAssistModel({ provider: 'openai', id: 'gpt-6.2-sol', label: 'GPT 6.2' }),
]

let sent: SentRequest[]
let answer: () => Response

function reads(status: unknown = anAssistStatus({ models: MODELS })) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') {
      if (status instanceof Error) throw status
      return status
    }
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

function renderPage() {
  render(
    <TestProviders client={createTestQueryClient()} route="/account/ai" userId="u1">
      <AiKeyPage />
    </TestProviders>,
  )
  return userEvent.setup()
}

const kept = () => [sessionStorage.getItem('tcms.ai-key:u1'), localStorage.getItem('tcms.ai-key:u1')]

async function paste(user: ReturnType<typeof userEvent.setup>, key: string) {
  await user.type(await screen.findByTestId('AiKey.KeyInput'), key)
}

beforeEach(() => {
  vi.restoreAllMocks()
  sent = []
  answer = () => jsonResponse({ ok: true })
  accessToken.set('session-token')
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    sent.push(recording(input, init))
    return answer()
  })
  reads()
})

afterEach(() => {
  accessToken.clear()
  vi.unstubAllGlobals()
})

describe('the AI key page', () => {
  it('AC1 TP-175 offers only the recognised vendor’s models, the first by default', async () => {
    const user = renderPage()
    await paste(user, 'sk-ant-abc')

    const select = screen.getByTestId('AiKey.ModelSelect')
    expect(within(select).getAllByRole('option').map((o) => o.textContent)).toEqual([
      MODELS[0].label,
      'Claude Haiku 5.5',
    ])
    expect(select).toHaveValue(MODELS[0].id)
    expect(screen.getByText('Recognised: Anthropic')).toBeInTheDocument()
  })

  it('AC1 TP-175 says when the list of models cannot be read, and retries', async () => {
    drivingAFailedRead()
    reads(new Error('down'))
    const user = renderPage()

    expect(await screen.findByTestId('AiKey.Models.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('AiKey.KeyInput')).not.toBeInTheDocument()

    reads()
    await user.click(screen.getByTestId('AiKey.Models.Retry'))

    expect(await screen.findByTestId('AiKey.KeyInput')).toBeInTheDocument()
  })

  it('AC24 TP-165 is not a page when AI is off', async () => {
    reads(anAssistStatus({ enabled: false, models: [] }))
    renderPage()

    expect(await screen.findByTestId('NotFound')).toBeInTheDocument()
    expect(screen.queryByTestId('AiKey.KeyInput')).not.toBeInTheDocument()
  })

  it('AC1 TP-176 TP-179 tests the key, keeps it for the tab and shows its last four only', async () => {
    const user = renderPage()
    const input = await screen.findByTestId('AiKey.KeyInput')
    expect(input).toHaveAttribute('type', 'password')
    expect(input).toHaveAttribute('autocomplete', 'off')

    await paste(user, '  sk-ant-secret-WXYZ  ')
    await user.selectOptions(screen.getByTestId('AiKey.ModelSelect'), 'claude-haiku-5-5')
    await user.click(screen.getByTestId('AiKey.SaveButton'))

    const current = await screen.findByTestId('AiKey.Current.Hint')
    expect(current).toHaveTextContent('WXYZ')
    expect(screen.getByTestId('AiKey.Current')).toHaveTextContent('Anthropic · Claude Haiku 5.5')
    expect(screen.getByTestId('AiKey.Current')).toHaveTextContent('until you close this tab')
    expect(document.body).not.toHaveTextContent('sk-ant-secret')
    expect(input).toHaveValue('')
    expect(kept()[0]).toContain('"sk-ant-secret-WXYZ"')
    expect(kept()[1]).toBeNull()
    expect(sent).toHaveLength(1)
    expect(sent[0]).toMatchObject({ url: '/api/chat/key-test', method: 'POST' })
    expect(sent[0].headers).toMatchObject({
      'x-model-key': 'sk-ant-secret-WXYZ',
      'x-model-id': 'claude-haiku-5-5',
    })
  })

  it('AC1 TP-177 remembers it on the device only when asked, and Forget key clears it', async () => {
    const user = renderPage()
    await paste(user, 'sk-proj-abcd')
    await user.click(screen.getByTestId('AiKey.RememberCheckbox'))
    await user.click(screen.getByTestId('AiKey.SaveButton'))

    await screen.findByTestId('AiKey.ForgetButton')
    expect(kept()[0]).toBeNull()
    expect(kept()[1]).toContain('sk-proj-abcd')
    expect(screen.getByTestId('AiKey.Current')).toHaveTextContent('Kept on this device')

    await user.click(screen.getByTestId('AiKey.ForgetButton'))

    expect(kept()).toEqual([null, null])
    expect(screen.getByTestId('AiKey.Current.None')).toBeInTheDocument()
  })

  it.each([
    [422, 'byo_key_rejected', 'Your key was refused'],
    [402, 'byo_quota_exhausted', 'quota'],
    [503, 'unavailable', 'The assistant is unavailable'],
  ])('AC1 TP-176 %i %s says why and saves nothing', async (status, code, text) => {
    answer = () => problemResponse(status, code)
    const user = renderPage()
    await paste(user, 'sk-ant-bad')
    await user.click(screen.getByTestId('AiKey.SaveButton'))

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent(text))
    expect(kept()).toEqual([null, null])
    expect(screen.getByTestId('AiKey.KeyInput')).toHaveValue('sk-ant-bad')
  })

  it('AC1 refuses a key of no known vendor, or of a vendor with no model here, without a call', async () => {
    const user = renderPage()
    await paste(user, 'hello')
    await user.click(screen.getByTestId('AiKey.SaveButton'))
    expect(await screen.findByRole('alert')).toHaveTextContent('does not look like a key')

    await user.clear(screen.getByTestId('AiKey.KeyInput'))
    await paste(user, 'AIzaNoModel')
    await user.click(screen.getByTestId('AiKey.SaveButton'))
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('no model for that vendor'))
    expect(sent).toHaveLength(0)
  })
})
