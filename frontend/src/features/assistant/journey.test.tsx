/**
 * J1 (spec `## Experience`) through the shell and the real API client, over one `fetch` double, so that
 * every request the browser would make can be read for the key.
 */
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { accessToken } from '../../auth/accessToken'
import { AppShell } from '../../app/AppShell'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { heldPermissions } from '../../test/permissions'
import { aProject, aToday, anAssistStatus } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { AiKeyPage } from '../account/AiKeyPage'
import {
  FIXTURE,
  jsonResponse,
  problemResponse,
  recording,
  sseResponse,
  type SentRequest,
} from './testSupport'

const P1 = '11111111-1111-4111-8111-111111111111'
const KEY = 'sk-ant-marker-never-to-the-api-9Q7Z'

let sent: SentRequest[]
let keyTest: () => Response
let logged: unknown[][]

beforeEach(() => {
  sent = []
  logged = []
  keyTest = () => jsonResponse({ ok: true })
  accessToken.set('session-token')
  for (const level of ['log', 'info', 'warn', 'error', 'debug'] as const) {
    const real = console[level].bind(console)
    vi.spyOn(console, level).mockImplementation((...args: unknown[]) => {
      logged.push(args)
      real(...args)
    })
  }
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = recording(input, init)
    sent.push(request)
    const path = request.url.replace(/\?.*$/, '')
    if (path === '/api/v1/home/today') return jsonResponse(aToday())
    if (path === '/api/v1/assist') return jsonResponse(anAssistStatus())
    if (path === '/api/v1/projects') return jsonResponse([aProject({ id: P1 })])
    if (path === '/api/v1/me/permissions') return jsonResponse(heldPermissions([]))
    if (path === '/api/chat/key-test') return keyTest()
    if (path === '/api/chat') return sseResponse(FIXTURE.frames)
    return jsonResponse([])
  })
})

afterEach(() => {
  accessToken.clear()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

function start() {
  const client = createTestQueryClient()
  render(
    <TestProviders client={client} route={`/projects/${P1}/cases/TC-1`} userId="u1">
      <ColorSchemeProvider>
        <Routes>
          <Route element={<AppShell />}>
            <Route path="/account/ai" element={<AiKeyPage />} />
            <Route path="/projects/:projectId/cases/:caseId" element={<h1>The case</h1>} />
          </Route>
        </Routes>
      </ColorSchemeProvider>
    </TestProviders>,
  )
  return { client, user: userEvent.setup() }
}

async function toTheKeyPage(user: ReturnType<typeof userEvent.setup>) {
  await user.click(await screen.findByTestId('Assistant.OpenButton'))
  await user.click(await screen.findByTestId('Assistant.AddKeyLink'))
  await user.type(await screen.findByTestId('AiKey.KeyInput'), KEY)
  await user.click(screen.getByTestId('AiKey.SaveButton'))
}

describe('J1 — add a key from the panel, then ask', () => {
  it('AC1 AC2 AC3 TP-180 goes Ask → Add your key → Test and save → back → send', async () => {
    const { user } = start()
    await toTheKeyPage(user)

    expect(await screen.findByText('The case')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByTestId('Assistant.Input')).toHaveFocus())
    await user.type(screen.getByTestId('Assistant.Input'), 'What is here?{Enter}')

    expect(await screen.findByText('Done.')).toBeInTheDocument()
    expect(sent.filter((r) => r.url.startsWith('/api/chat')).map((r) => r.url)).toEqual([
      '/api/chat/key-test',
      '/api/chat',
    ])
  })

  it('AC1 TP-180 a refused key saves nothing and stays on the page', async () => {
    keyTest = () => problemResponse(422, 'byo_key_rejected')
    const { user } = start()
    await toTheKeyPage(user)

    expect(await screen.findByText(/Your key was refused/)).toBeInTheDocument()
    expect(screen.queryByText('The case')).not.toBeInTheDocument()
    expect(sessionStorage.getItem('tcms.ai-key:u1')).toBeNull()
    expect(localStorage.getItem('tcms.ai-key:u1')).toBeNull()
  })

  it('AC1 TP-178 the key reaches no API request, cache, error report or console', async () => {
    const { client, user } = start()
    await toTheKeyPage(user)
    await user.type(await screen.findByTestId('Assistant.Input'), 'What is here?{Enter}')
    await screen.findByText('Done.')

    const carrying = sent.filter((request) => JSON.stringify(request).includes(KEY))
    expect(carrying.map((r) => r.url)).toEqual(['/api/chat/key-test', '/api/chat'])
    for (const request of carrying) {
      expect(request.headers['x-model-key']).toBe(KEY)
      const rest = { ...request, headers: { ...request.headers, 'x-model-key': '' } }
      expect(JSON.stringify(rest)).not.toContain(KEY)
    }
    expect(sent.some((request) => request.url.startsWith('/api/v1/'))).toBe(true)

    const cache = client.getQueryCache().getAll().map((q) => [q.queryKey, q.state.data, String(q.state.error)])
    const mutations = client.getMutationCache().getAll().map((m) => [m.state.variables, m.state.data])
    const reports = (window as unknown as { __tcmsErrors?: unknown }).__tcmsErrors ?? []
    expect(JSON.stringify([cache, mutations, reports, logged])).not.toContain(KEY)
    expect(window.location.href).not.toContain(KEY)
  })
})
