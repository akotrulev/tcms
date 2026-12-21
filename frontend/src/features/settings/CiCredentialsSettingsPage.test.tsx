import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { CiCredential, CiCredentialInput, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { anAssistStatus, aCiCredential, aProject, aUser, anIssuedCiCredential } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { CiCredentialsSettingsPage } from './CiCredentialsSettingsPage'

/** S4 and S5 of plan 034, and journey J4. */

const SECRET = 'tcms_0000000-not-a-real-secret'

let credentials: CiCredential[]

function serve({
  keys = MANAGER_KEYS,
  initial = [],
}: { keys?: PermissionKey[]; initial?: CiCredential[] } = {}) {
  credentials = [...initial]
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p1', name: 'Storefront' })
    if (/^\/projects\/[^/]+\/ci-credentials$/.test(path)) return credentials
    if (path === '/users') return [aUser({ id: 'u-ada', displayName: 'Ada' })]
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string, body: unknown) => {
    expect(path).toBe('/projects/p1/ci-credentials')
    const { name } = body as CiCredentialInput
    const created = aCiCredential({ id: 'tok-new', name, ownerId: 'u-ada' })
    credentials = [created, ...credentials]
    return anIssuedCiCredential({ id: 'tok-new', name, secret: SECRET })
  }) as never)
  const del = vi.spyOn(api, 'del').mockImplementation((async (path: string) => {
    const id = path.split('/').pop()
    credentials = credentials.map((row) =>
      row.id === id ? { ...row, revokedAt: '2026-01-02T00:00:00Z' } : row,
    )
  }) as never)
  return { get, post, del }
}

function renderPage() {
  return render(
    <TestProviders client={createTestQueryClient()} userId="u-ada" route="/projects/p1/settings/ci-credentials">
      <Routes>
        <Route
          path="/projects/:projectId/settings/ci-credentials"
          element={<CiCredentialsSettingsPage />}
        />
      </Routes>
    </TestProviders>,
  )
}

async function create(name: string) {
  await userEvent.click(await screen.findByTestId('CiCredentials.CreateButton'))
  if (name) await userEvent.type(screen.getByTestId('CiCredential.Name'), name)
  await userEvent.click(screen.getByRole('button', { name: 'Create' }))
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('CI credentials', () => {
  it('J4 (TP-004, AC13): creates, shows the secret once, lists it, and revokes after confirming', async () => {
    const { post, del } = serve()
    renderPage()

    await create('pipeline')

    expect(post.mock.calls[0]?.[1]).toEqual({ name: 'pipeline', expiresAt: null })
    const reveal = await screen.findByTestId('CiCredential.Secret.Value')
    expect(reveal).toHaveTextContent(SECRET)
    // The secret has one way out.
    await userEvent.keyboard('{Escape}')
    expect(screen.getByTestId('CiCredential.Secret')).toBeInTheDocument()

    await userEvent.click(screen.getByTestId('CiCredential.Done'))
    expect(screen.queryByText(SECRET)).not.toBeInTheDocument()

    const table = await screen.findByTestId('CiCredentials.Table')
    expect(table).toHaveTextContent('pipeline')
    expect(table).toHaveTextContent('Ada')
    expect(table).not.toHaveTextContent(SECRET)

    await userEvent.click(within(table).getByTestId('CiCredentials.Table.Row.Revoke'))
    expect(await screen.findByTestId('CiCredentials.Revoke')).toHaveTextContent('Revoke pipeline?')
    expect(del).not.toHaveBeenCalled()
    await userEvent.click(screen.getByTestId('CiCredentials.Revoke.Confirm'))

    expect(del.mock.calls[0]?.[0]).toBe('/projects/p1/ci-credentials/tok-new')
    expect(await screen.findByTestId('CiCredentials.Table.Row.Revoked')).toBeInTheDocument()
    expect(screen.queryByTestId('CiCredentials.Revoke')).not.toBeInTheDocument()
  })

  it('AC13: copies the secret', async () => {
    serve()
    renderPage()
    const user = userEvent.setup()
    await user.click(await screen.findByTestId('CiCredentials.CreateButton'))
    await user.type(screen.getByTestId('CiCredential.Name'), 'pipeline')
    await user.click(screen.getByTestId('CiCredential.Submit'))

    await user.click(await screen.findByTestId('CiCredential.Secret.Copy'))

    expect(await window.navigator.clipboard.readText()).toBe(SECRET)
  })

  it('AC13: sends an expiry as an instant', async () => {
    const { post } = serve()
    renderPage()

    await userEvent.click(await screen.findByTestId('CiCredentials.CreateButton'))
    await userEvent.type(screen.getByTestId('CiCredential.Name'), 'pipeline')
    await userEvent.type(screen.getByTestId('CiCredential.Expires'), '2027-03-01T12:30')
    await userEvent.click(screen.getByTestId('CiCredential.Submit'))

    expect(post.mock.calls[0]?.[1]).toEqual({
      name: 'pipeline',
      expiresAt: new Date('2027-03-01T12:30').toISOString(),
    })
  })

  it('AC13: refuses a half-filled expiry rather than create a credential that never expires', async () => {
    const { post } = serve()
    renderPage()

    await userEvent.click(await screen.findByTestId('CiCredentials.CreateButton'))
    await userEvent.type(screen.getByTestId('CiCredential.Name'), 'pipeline')
    // A date with no time: the browser keeps it on screen and answers `value === ''`. jsdom has no
    // `badInput`, so the test states it.
    Object.defineProperty(screen.getByTestId('CiCredential.Expires'), 'validity', {
      value: { badInput: true },
    })
    await userEvent.click(screen.getByTestId('CiCredential.Submit'))

    expect(
      await screen.findByText('Enter both a date and a time, or clear the field.'),
    ).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('refuses an empty name before sending', async () => {
    const { post } = serve()
    renderPage()

    await create('')

    expect(await screen.findByText('Name the credential.')).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('TP-057: puts each server field error on its field', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      new ApiError(400, 'Invalid.', { name: ['Already in use.'], expiresAt: ['In the past.'] }),
    )
    renderPage()

    await create('pipeline')

    await waitFor(() =>
      expect(screen.getByTestId('CiCredential.Name')).toHaveAccessibleDescription('Already in use.'),
    )
    expect(screen.getByTestId('CiCredential.Expires')).toHaveAccessibleDescription('In the past.')
    expect(screen.queryByTestId('CiCredential.Error')).not.toBeInTheDocument()
  })

  it('shows a refusal no field owns above the form', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(new ApiError(503, 'down'))
    renderPage()

    await create('pipeline')

    expect(await screen.findByTestId('CiCredential.Error')).toBeInTheDocument()
    await userEvent.click(screen.getByTestId('CiCredential.Cancel'))
    expect(screen.queryByTestId('CiCredential')).not.toBeInTheDocument()
    await waitFor(() => expect(screen.getByTestId('CiCredentials.CreateButton')).toHaveFocus())
  })

  it('says what a credential can and cannot do when there are none', async () => {
    serve()
    renderPage()

    const empty = await screen.findByTestId('CiCredentials.List.Empty')
    expect(empty).toHaveTextContent('start runs, send results and evidence, add test cases')
    expect(empty).toHaveTextContent('It cannot delete an issue, edit or delete a case')
  })

  it('marks an expired and a revoked credential, and dashes what is not known', async () => {
    serve({
      initial: [
        aCiCredential({ id: 'old', name: 'old', ownerId: 'u-gone', expiresAt: '2020-01-01T00:00:00Z' }),
        aCiCredential({
          id: 'dead',
          name: 'dead',
          revokedAt: '2026-01-02T00:00:00Z',
          lastUsedAt: '2026-01-01T00:00:00Z',
        }),
      ],
    })
    renderPage()

    const rows = within(await screen.findByTestId('CiCredentials.Table')).getAllByTestId(
      'CiCredentials.Table.Row',
    )
    expect(within(rows[0]!).getByTestId('CiCredentials.Table.Row.Expired')).toBeInTheDocument()
    expect(rows[0]).toHaveTextContent('—')
    expect(within(rows[1]!).getByTestId('CiCredentials.Table.Row.Revoked')).toBeInTheDocument()
    expect(within(rows[1]!).queryByTestId('CiCredentials.Table.Row.Revoke')).not.toBeInTheDocument()
  })

  it('AC17: refuses a Member without reading the list', async () => {
    const { get } = serve({ keys: MEMBER_KEYS })
    renderPage()

    expect(await screen.findByTestId('CiCredentials.Refused')).toHaveTextContent(
      'Needs Manage project members, held by Manager and Company Admin.',
    )
    expect(screen.queryByTestId('CiCredentials.CreateButton')).not.toBeInTheDocument()
    expect(get.mock.calls.map(([path]) => path)).not.toContain('/projects/p1/ci-credentials')
  })

  it('keeps the revoke dialog open and says why when the revoke fails', async () => {
    drivingAFailedWrite()
    const { del } = serve({ initial: [aCiCredential()] })
    del.mockRejectedValue(new ApiError(503, 'down'))
    renderPage()

    await userEvent.click(await screen.findByTestId('CiCredentials.Table.Row.Revoke'))
    await userEvent.click(screen.getByTestId('CiCredentials.Revoke.Confirm'))

    expect(await screen.findByTestId('CiCredentials.Revoke.Error')).toBeInTheDocument()
    await userEvent.click(screen.getByTestId('CiCredentials.Revoke.Cancel'))
    expect(screen.queryByTestId('CiCredentials.Revoke')).not.toBeInTheDocument()
    await waitFor(() =>
      expect(screen.getByTestId('CiCredentials.Table.Row.Revoke')).toHaveFocus(),
    )
  })

  it('shows the list as failed, with a retry', async () => {
    drivingAFailedRead()
    const { get } = serve()
    const served = get.getMockImplementation()!
    get.mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      if (/\/ci-credentials$/.test(path)) throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('CiCredentials.List.Retry'))
    expect(screen.queryByTestId('CiCredentials.Table')).not.toBeInTheDocument()
  })
})
