/** S5 and J4's end (plan 039 §10.12). */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { aProject, anAssistStatus, anAssistant } from '../../test/fixtures'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { jsonResponse, problemResponse, recording, type SentRequest } from '../assistant/testSupport'
import type { Grant } from '../assistant/gatewayClient'
import { AssistantsPage } from './AssistantsPage'

const GRANT: Grant = {
  id: 'g1',
  clientName: 'Claude Desktop',
  grantScopes: ['read', 'write'],
  createdAt: '2026-12-20T10:00:00Z',
  lastUsedAt: null,
  status: 'active',
  projectId: 'p1',
}

function mockApi(enabled = true) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled, models: enabled ? anAssistStatus().models : [] })
    if (path === '/me/assistants') return [anAssistant()]
    if (path === '/projects') return [aProject({ id: 'p1', name: 'Storefront' })]
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function gateway(rows: Grant[], answer?: (request: SentRequest) => Response | undefined) {
  const sent: SentRequest[] = []
  let grants = rows
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = recording(input, init)
    sent.push(request)
    const override = answer?.(request)
    if (override) return override
    if (request.method === 'DELETE') {
      grants = grants.filter((grant) => !request.url.endsWith(grant.id))
      return new Response(null, { status: 204 })
    }
    return jsonResponse(grants)
  }))
  return sent
}

function renderPage() {
  render(
    <TestProviders client={createTestQueryClient()} route="/account/assistants" userId="u1">
      <AssistantsPage />
    </TestProviders>,
  )
}

describe('AI assistants: connect by address', () => {
  beforeEach(() => vi.restoreAllMocks())
  afterEach(() => vi.unstubAllGlobals())

  it('AC21 J4 TP-196 TP-204: offers the address to copy beside the token path', async () => {
    mockApi()
    gateway([])
    renderPage()

    expect(await screen.findByTestId('Assistants.McpAddress.Value')).toHaveTextContent(`${window.location.origin}/mcp`)
    expect(screen.getByTestId('Assistants.Connect')).toBeInTheDocument()
    expect(await screen.findByTestId('Assistants.Apps.Empty')).toHaveTextContent('No connected apps')
  })

  it('AC22 TP-196: lists name, project, what it may do and when it was last used', async () => {
    mockApi()
    gateway([GRANT, { ...GRANT, id: 'g2', clientName: 'Reader', grantScopes: ['read'], status: 'reauth_required', projectId: null, lastUsedAt: '2026-12-21T00:00:00Z' }])
    renderPage()

    const [first, second] = await screen.findAllByTestId('Assistants.App')
    await waitFor(() => expect(first).toHaveTextContent('Storefront'))
    expect(first).toHaveTextContent('May change things')
    expect(first).toHaveTextContent('never used')
    expect(second).toHaveTextContent('Reads only')
    expect(second).toHaveTextContent('last used')
    expect(second).toHaveTextContent('Needs reconnecting')
  })

  it('AC22 TP-196: a gateway that is down fails this region and leaves the tokens working', async () => {
    drivingAFailedRead()
    mockApi()
    gateway([], () => problemResponse(503, 'unavailable'))
    renderPage()

    expect(await screen.findByTestId('Assistants.Apps.Error')).toBeInTheDocument()
    expect(screen.getByTestId('Assistants.Row')).toBeInTheDocument()
  })

  it('AC24 TP-196: with AI off there is no address, no apps and no gateway call', async () => {
    mockApi(false)
    const sent = gateway([])
    renderPage()

    expect(await screen.findByTestId('Assistants.Row')).toBeInTheDocument()
    expect(screen.queryByTestId('Assistants.Address')).not.toBeInTheDocument()
    expect(sent).toHaveLength(0)
  })

  it('AC22 J4 TP-197 TP-204: Revoke asks first, then the row leaves', async () => {
    mockApi()
    const sent = gateway([GRANT])
    renderPage()

    await userEvent.click(await screen.findByTestId('Assistants.RevokeButton'))
    expect(screen.getByTestId('Assistants.App.Confirm')).toHaveTextContent('Claude Desktop')
    expect(sent.some((r) => r.method === 'DELETE')).toBe(false)
    await userEvent.click(screen.getByTestId('Assistants.App.Confirm.Submit'))

    expect(await screen.findByTestId('Assistants.Apps.Empty')).toBeInTheDocument()
    expect(sent.find((r) => r.method === 'DELETE')?.url).toBe('/api/grants/g1')
  })

  it('AC22 TP-197: a failed revoke keeps the row and says so', async () => {
    drivingAFailedWrite()
    mockApi()
    gateway([GRANT], (request) => (request.method === 'DELETE' ? problemResponse(503, 'unavailable') : undefined))
    renderPage()

    await userEvent.click(await screen.findByTestId('Assistants.RevokeButton'))
    await userEvent.click(screen.getByTestId('Assistants.App.Confirm.Submit'))

    expect(await screen.findByTestId('Assistants.App.Confirm.Failed')).toBeInTheDocument()
    await userEvent.click(screen.getByTestId('Assistants.App.Confirm.Cancel'))
    expect(within(screen.getByTestId('Assistants.ConnectionList')).getByTestId('Assistants.App')).toBeInTheDocument()
  })
})
