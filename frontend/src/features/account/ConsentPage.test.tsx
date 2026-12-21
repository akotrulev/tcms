/** S6 and J4 (plan 039 §10.12). */
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { RequireAuth } from '../../auth/RequireAuth'
import { AuthContext, type AuthValue } from '../../auth/authContextValue'
import { replaceNavigationForTests } from '../../lib/leaveApp'
import { aProject, anAssistStatus, anAssistant } from '../../test/fixtures'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { jsonResponse, problemResponse, recording, type SentRequest } from '../assistant/testSupport'
import { ConsentPage } from './ConsentPage'

const REQUEST = {
  id: 'req1',
  clientName: 'Claude Desktop',
  redirectHost: 'callback.example.test',
  grantScopes: [
    { id: 'read', required: true, sentence: 'Read' },
    { id: 'write', required: false, sentence: 'Change' },
  ],
  expiresAt: '2030-01-01T00:00:00Z',
}
const BACK = 'https://callback.example.test/cb?code=abc&state=xyz'

let left: string[] = []
let restore: () => void

function gateway(overrides: Partial<Record<'show' | 'approve' | 'deny', () => Response>> = {}) {
  const sent: SentRequest[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = recording(input, init)
    sent.push(request)
    if (request.url.endsWith('/approve')) return (overrides.approve ?? (() => jsonResponse({ redirectTo: BACK })))()
    if (request.url.endsWith('/deny')) {
      return (overrides.deny ?? (() => jsonResponse({ redirectTo: 'https://callback.example.test/cb?error=access_denied' })))()
    }
    return (overrides.show ?? (() => jsonResponse(REQUEST)))()
  }))
  return sent
}

function mockApi() {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus()
    if (path === '/projects') return [aProject({ id: 'p1', name: 'Storefront' })]
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const names: string[] = []
  const post = vi.spyOn(api, 'post').mockImplementation((async (_path: string, body: { name: string }) => {
    names.push(body.name)
    return { assistant: anAssistant({ id: 'minted-1', name: body.name }), secret: 'tcms_minted_secret' }
  }) as never)
  const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
  return { post, del, names }
}

function renderPage(route = '/assistant/consent?request=req1') {
  const client = createTestQueryClient()
  render(
    <TestProviders client={client} route={route} userId="u1">
      <ConsentPage />
    </TestProviders>,
  )
  return client
}

async function pickProject() {
  await screen.findByRole('option', { name: 'Storefront' })
  await userEvent.selectOptions(screen.getByTestId('Consent.ProjectSelect'), 'p1')
}

describe('Allow an assistant', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    left = []
    restore = replaceNavigationForTests((href) => left.push(href))
  })
  afterEach(() => {
    restore()
    vi.unstubAllGlobals()
  })

  it('AC21 TP-198: leads with where it returns, and waits for a project', async () => {
    mockApi()
    const sent = gateway()
    renderPage()

    expect(await screen.findByTestId('Consent.Host')).toHaveTextContent('callback.example.test')
    expect(screen.getByTestId('Consent.Client')).toHaveTextContent('Claude Desktop')
    expect(screen.getByTestId('Consent.WriteCheckbox')).toBeChecked()
    expect(screen.getByTestId('Consent.Never')).toHaveTextContent('delete anything')
    expect(screen.getByTestId('Consent.AllowButton')).toBeDisabled()
    expect(sent[0]?.url).toBe('/api/authorizations/req1')
  })

  it.each([
    ['an unknown request', '/assistant/consent?request=gone'],
    ['no request at all', '/assistant/consent'],
  ])('AC21 TP-198: %s reads expired, with no Allow', async (_what, route) => {
    // The 404 is the subject.
    drivingAFailedRead()
    mockApi()
    gateway({ show: () => problemResponse(404, 'not_found') })
    renderPage(route)

    expect(await screen.findByTestId('Consent.Expired')).toHaveTextContent('expired')
    expect(screen.queryByTestId('Consent.AllowButton')).not.toBeInTheDocument()
  })

  it('AC21 TP-198: a gateway that is down is a failure with a retry, not an expired request', async () => {
    drivingAFailedRead()
    mockApi()
    gateway({ show: () => problemResponse(503, 'unavailable') })
    renderPage()

    expect(await screen.findByTestId('Consent.Request.Retry')).toBeInTheDocument()
    expect(screen.queryByTestId('Consent.Expired')).not.toBeInTheDocument()
  })

  it('AC21 AC23 J4 TP-199 TP-201: mints, approves with that token and nothing of the session, and goes back', async () => {
    const { post, del, names } = mockApi()
    const sent = gateway()
    const client = renderPage()

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    await waitFor(() => expect(left).toEqual([BACK]))
    expect(post).toHaveBeenCalledWith('/me/assistants', expect.objectContaining({ projectId: 'p1' }), expect.anything())
    expect(names[0]).toMatch(/^Claude Desktop · Test user · [0-9a-z]{4}$/)
    const approve = sent.find((r) => r.url.endsWith('/approve'))
    expect(JSON.parse(approve?.body ?? '')).toEqual({ scopes: ['read', 'write'], identityProof: 'tcms_minted_secret' })
    expect(del).not.toHaveBeenCalled()
    const cached = JSON.stringify([
      client.getQueryCache().getAll().map((q) => q.state.data),
      client.getMutationCache().getAll().map((m) => [m.state.variables, m.state.data]),
    ])
    expect(cached).not.toContain('tcms_minted_secret')
  })

  it('AC21 TP-199: unticked allows reading only', async () => {
    mockApi()
    const sent = gateway()
    renderPage()

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.WriteCheckbox'))
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    await waitFor(() => expect(left).toHaveLength(1))
    expect(JSON.parse(sent.find((r) => r.url.endsWith('/approve'))?.body ?? '').scopes).toEqual(['read'])
  })

  it('AC21 TP-199: an assistant that asks only to read is offered no write box', async () => {
    mockApi()
    gateway({ show: () => jsonResponse({ ...REQUEST, grantScopes: [REQUEST.grantScopes[0]] }) })
    renderPage()

    expect(await screen.findByText('It asks only to read.')).toBeInTheDocument()
    expect(screen.queryByTestId('Consent.WriteCheckbox')).not.toBeInTheDocument()
  })

  it('AC21 J4 TP-199: Deny mints nothing and returns', async () => {
    const { post } = mockApi()
    gateway()
    renderPage()

    await userEvent.click(await screen.findByTestId('Consent.DenyButton'))

    await waitFor(() => expect(left).toEqual(['https://callback.example.test/cb?error=access_denied']))
    expect(post).not.toHaveBeenCalled()
  })

  it('AC21 AC23 TP-200: a failed approval revokes what was minted, and says so', async () => {
    const { del } = mockApi()
    gateway({ approve: () => problemResponse(403, 'forbidden') })
    renderPage()

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    expect(await screen.findByTestId('Consent.Failed')).toBeInTheDocument()
    expect(del).toHaveBeenCalledWith('/me/assistants/minted-1', expect.anything())
    expect(left).toEqual([])
    expect(screen.getByTestId('Consent.AllowButton')).toBeEnabled()
  })

  it('AC23 TP-200: a revoke that also fails names the token left behind', async () => {
    drivingAFailedWrite()
    const { del } = mockApi()
    del.mockRejectedValue(new ApiError(500, 'no'))
    gateway({ approve: () => problemResponse(503, 'unavailable') })
    renderPage()

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    expect(await screen.findByText(/its token is still live/)).toHaveTextContent('Claude Desktop')
  })

  it('AC21 TP-200: two connections of one client get different names', async () => {
    const { names } = mockApi()
    gateway({ approve: () => problemResponse(503, 'unavailable') })
    renderPage()

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))
    await waitFor(() => expect(screen.getByTestId('Consent.AllowButton')).toBeEnabled())
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    await waitFor(() => expect(names).toHaveLength(2))
    expect(names[0]).not.toBe(names[1])
  })

  it.each(['javascript:alert(1)', 'data:text/html,hi', 'not a url'])(
    'AC21 TP-202: an answer of %s is not followed, and the token is revoked',
    async (redirectTo) => {
      const { del } = mockApi()
      gateway({ approve: () => jsonResponse({ redirectTo }) })
      renderPage()

      await pickProject()
      await userEvent.click(screen.getByTestId('Consent.AllowButton'))

      expect(await screen.findByTestId('Consent.Failed')).toHaveTextContent('will not open')
      expect(left).toEqual([])
      expect(del).toHaveBeenCalled()
    },
  )

  it('AC21 TP-202: goes where the gateway says, never where the address bar says', async () => {
    mockApi()
    gateway()
    renderPage('/assistant/consent?request=req1&redirectTo=https://evil.example.test&redirect_uri=https://evil.example.test')

    await pickProject()
    await userEvent.click(screen.getByTestId('Consent.AllowButton'))

    await waitFor(() => expect(left).toEqual([BACK]))
  })

  it('AC21 TP-203: signed out, goes to sign in carrying this same address', async () => {
    const signedOut = { user: null, status: 'ready' } as unknown as AuthValue
    const Login = () => <p data-testid="Login.From">{(useLocation().state as { from: string }).from}</p>
    render(
      <TestProviders client={createTestQueryClient()} route="/assistant/consent?request=req1">
        <AuthContext value={signedOut}>
          <Routes>
            <Route path="/login" element={<Login />} />
            <Route element={<RequireAuth />}>
              <Route path="/assistant/consent" element={<ConsentPage />} />
            </Route>
          </Routes>
        </AuthContext>
      </TestProviders>,
    )

    expect(await screen.findByTestId('Login.From')).toHaveTextContent('/assistant/consent?request=req1')
  })
})
