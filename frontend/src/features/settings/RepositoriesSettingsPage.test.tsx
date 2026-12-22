import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { GithubConnection, PermissionKey, Stack } from '../../api/types'
import {
  anAssistStatus,
  aGithubConnection,
  aGithubConnectionSecret,
  aProject,
  aProjectRepository,
  aStack,
} from '../../test/fixtures'
import { heldPermissions } from '../../test/permissions'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { RepositoriesSettingsPage } from './RepositoriesSettingsPage'

/**
 * `settings-repositories.html`.
 *
 * Three properties, and the first two are the ones a naive port gets wrong. **`primary` is the
 * server's**, computed from `position` — so the badge is asserted from the payload rather than
 * from the row index, which is what would silently disagree the day a reorder lands. **The empty
 * state says the project is not degraded**, because a blank list on a settings page otherwise
 * reads as something half-configured. And the writes are gated on `project:settings` while the
 * list is not, which is §31 read-only rather than a refusal on arrival.
 */

const PROJECT_ID = 'p1'

function mockReads(
  rows: unknown[],
  permissions: PermissionKey[] = ['project:read', 'project:settings'],
  stacks: Stack[] = [aStack({ id: 'st1', name: 'Backend' }), aStack({ id: 'st2', name: 'Frontend' })],
  connections: GithubConnection[] | Error = [],
) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    if (/^\/projects\/[^/]+\/repositories$/.test(path)) return rows
    if (/^\/projects\/[^/]+$/.test(path)) {
      return aProject({ id: PROJECT_ID, key: 'ACME', name: 'Acme Storefront' })
    }
    if (/^\/projects\/[^/]+\/stacks(\?.*)?$/.test(path)) return stacks
    if (/^\/projects\/[^/]+\/github-connections$/.test(path)) {
      if (connections instanceof Error) throw connections
      return connections
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderPage() {
  return render(
    <TestProviders
      client={createTestQueryClient()}
      userId="user-1"
      route={`/projects/${PROJECT_ID}/settings/repositories`}
    >
      <Routes>
        <Route
          path="/projects/:projectId/settings/repositories"
          element={<RepositoriesSettingsPage />}
        />
      </Routes>
    </TestProviders>,
  )
}

describe('A project’s repositories', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('marks primary from the payload, on the row the server said', async () => {
    mockReads([
      aProjectRepository({ id: 'r1', name: 'acme-storefront', position: 0, primary: true }),
      aProjectRepository({
        id: 'r2',
        name: 'acme-checkout-service',
        defaultBranch: 'develop',
        subdirectory: '/services/checkout',
        buildCommand: './gradlew build',
        position: 1,
        primary: false,
      }),
    ])
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Repositories.Row')).toHaveLength(2))
    const badges = screen.getAllByTestId('Repositories.Row.Primary')
    expect(badges).toHaveLength(1)
    expect(screen.getAllByTestId('Repositories.Row.Name')[0]).toHaveTextContent('acme-storefront')
  })

  it('says a project with none is not degraded, rather than leaving a blank panel', async () => {
    mockReads([])
    renderPage()

    const empty = await screen.findByTestId('Repositories.Empty')
    expect(empty).toHaveTextContent('Nothing else in this project changes')
  })

  it('sends all five values on an add, because the write is a full replacement', async () => {
    mockReads([])
    const post = vi.spyOn(api, 'post').mockResolvedValue(aProjectRepository() as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.Add'))
    await userEvent.type(screen.getByTestId('Repositories.Dialog.Name'), 'acme-storefront')
    await userEvent.type(screen.getByTestId('Repositories.Dialog.Url'), 'git@example.test:a/b.git')
    await userEvent.type(screen.getByTestId('Repositories.Dialog.Build'), 'npm test')
    await userEvent.click(screen.getByTestId('Repositories.Dialog.Save'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        `/projects/${PROJECT_ID}/repositories`,
        {
          name: 'acme-storefront',
          url: 'git@example.test:a/b.git',
          // The two defaults the form seeds rather than making a reader think about a monorepo
          // before they can save.
          defaultBranch: 'main',
          subdirectory: '/',
          buildCommand: 'npm test',
        },
        expect.anything(),
      ),
    )
  })

  it('shows the list to a reader who cannot change it, with no controls', async () => {
    mockReads([aProjectRepository()], ['project:read'])
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Repositories.Row')).toBeInTheDocument())
    expect(screen.queryByTestId('Repositories.Add')).toBeNull()
    expect(screen.queryByTestId('Repositories.Row.Edit')).toBeNull()
  })

  it('picks a stack for a repository, sending the five values with the new stackId', async () => {
    mockReads([aProjectRepository({ id: 'r1', name: 'acme-storefront' })])
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(aProjectRepository() as never)
    renderPage()

    await screen.findByRole('option', { name: 'Frontend' })
    await userEvent.selectOptions(screen.getByTestId('Repositories.Row.Stack'), 'st2')

    expect(patch).toHaveBeenCalledWith(
      `/projects/${PROJECT_ID}/repositories/r1`,
      {
        name: 'acme-storefront',
        url: 'git@github.com:northwind/acme-storefront.git',
        defaultBranch: 'main',
        subdirectory: '/',
        buildCommand: 'npm ci && npm run build && npm test',
        stackId: 'st2',
      },
      expect.anything(),
    )
  })

  it('sends an explicit null for "none", because an absent stackId would leave the old one', async () => {
    mockReads([aProjectRepository({ id: 'r1', stackId: 'st1' })])
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(aProjectRepository() as never)
    renderPage()

    await screen.findByRole('option', { name: 'Backend' })
    await userEvent.selectOptions(screen.getByTestId('Repositories.Row.Stack'), '')

    expect(patch.mock.calls[0][1]).toMatchObject({ stackId: null })
  })

  it('shows the stack’s name read-only to a reader who cannot change it', async () => {
    mockReads([aProjectRepository({ stackId: 'st1' })], ['project:read'])
    renderPage()

    expect(await screen.findByTestId('Repositories.Row.StackName')).toHaveTextContent('Backend')
    expect(screen.queryByTestId('Repositories.Row.Stack')).toBeNull()
  })

  it('keeps an archived stack visible on its repository, but not offered', async () => {
    mockReads(
      [aProjectRepository({ stackId: 'st9' })],
      undefined,
      [aStack({ id: 'st1', name: 'Backend' }), aStack({ id: 'st9', name: 'Mobile', archivedAt: '2026-12-01T00:00:00Z', openRelease: null })],
    )
    renderPage()

    expect(await screen.findByRole('option', { name: 'Mobile (archived)' })).toBeDisabled()
  })

  it('does not send a stackId when a repository is edited in its dialog', async () => {
    mockReads([aProjectRepository({ id: 'r1', stackId: 'st1' })])
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(aProjectRepository() as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.Row.Edit'))
    await userEvent.click(screen.getByTestId('Repositories.Dialog.Save'))

    await waitFor(() => expect(patch).toHaveBeenCalled())
    expect(patch.mock.calls[0][1]).not.toHaveProperty('stackId')
  })
})

describe('Connecting a repository to GitHub (J1, AC1)', () => {
  const REPO = aProjectRepository({ id: 'repo1', name: 'acme-storefront' })

  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('offers Connect on a repository with no connection, and shows the secret once, in the dialog', async () => {
    mockReads([REPO])
    const post = vi.spyOn(api, 'post').mockResolvedValue(aGithubConnectionSecret() as never)
    const client = createTestQueryClient()
    render(
      <TestProviders client={client} userId="user-1" route={`/projects/${PROJECT_ID}/settings/repositories`}>
        <Routes>
          <Route path="/projects/:projectId/settings/repositories" element={<RepositoriesSettingsPage />} />
        </Routes>
      </TestProviders>,
    )

    const cell = await screen.findByTestId('Repositories.GitHub.repo1')
    await waitFor(() => expect(within(cell).getByTestId('Repositories.GitHub.State')).toHaveTextContent('Not connected'))
    await userEvent.click(within(cell).getByTestId('Repositories.GitHub.Connect'))

    expect(post).toHaveBeenCalledWith(
      `/projects/${PROJECT_ID}/repositories/repo1/github-connection`,
      undefined,
      expect.anything(),
    )
    const dialog = await screen.findByTestId('GitHubSetup.Dialog')
    expect(within(dialog).getByTestId('GitHubSetup.Address.Value')).toHaveTextContent(
      'https://tcms.example.com/api/v1/hooks/github/Zk3q0b1v8Xw2n5Yd',
    )
    expect(within(dialog).getByTestId('GitHubSetup.Secret.Value')).toHaveTextContent('k3J8mQ0fT9xYb2LwA7dNcE5uPzR1sHvG')
    expect(dialog).toHaveTextContent('application/json')
    expect(dialog).toHaveTextContent('Pull requests')
    expect(dialog).toHaveTextContent('only time the secret is shown')

    for (const query of client.getQueryCache().getAll()) {
      expect(JSON.stringify(query.queryKey)).not.toContain('k3J8mQ')
      expect(JSON.stringify(query.state.data ?? null)).not.toContain('k3J8mQ')
    }

    await userEvent.keyboard('{Escape}')
    fireEvent.pointerDown(document.body)
    expect(screen.getByTestId('GitHubSetup.Dialog')).toBeInTheDocument()

    await userEvent.click(screen.getByTestId('GitHubSetup.Done'))
    await waitFor(() => expect(screen.queryByTestId('GitHubSetup.Dialog')).toBeNull())
    expect(document.body).not.toHaveTextContent('k3J8mQ')
    expect(client.getMutationCache().getAll().some((mutation) => JSON.stringify(mutation.state.data ?? null).includes('k3J8mQ'))).toBe(false)
  })

  it('says it is waiting for the first delivery, then how long ago the last one came', async () => {
    mockReads([REPO], undefined, undefined, [aGithubConnection()])
    const { unmount } = renderPage()
    expect(await screen.findByText('Waiting for the first delivery')).toBeInTheDocument()
    unmount()

    vi.restoreAllMocks()
    const delivered = new Date(Date.now() - 2 * 60_000).toISOString()
    mockReads([REPO], undefined, undefined, [aGithubConnection({ lastDeliveryAt: delivered })])
    renderPage()
    expect(await screen.findByText('Connected — 2m ago')).toBeInTheDocument()
    expect(screen.queryByTestId('Repositories.GitHub.Refused')).toBeNull()
  })

  it('says a delivery was refused when the refusal is the newer thing, and not when a delivery is', async () => {
    const earlier = new Date(Date.now() - 60 * 60_000).toISOString()
    const later = new Date(Date.now() - 5 * 60_000).toISOString()
    mockReads([REPO], undefined, undefined, [aGithubConnection({ lastDeliveryAt: earlier, lastRefusedAt: later })])
    const { unmount } = renderPage()
    expect(await screen.findByTestId('Repositories.GitHub.Refused')).toHaveTextContent(
      'A delivery was refused 5m ago: check the secret',
    )
    unmount()

    vi.restoreAllMocks()
    mockReads([REPO], undefined, undefined, [aGithubConnection({ lastDeliveryAt: later, lastRefusedAt: earlier })])
    renderPage()
    await screen.findByText('Connected — 5m ago')
    expect(screen.queryByTestId('Repositories.GitHub.Refused')).toBeNull()

    vi.restoreAllMocks()
    mockReads([REPO], undefined, undefined, [aGithubConnection({ lastRefusedAt: later })])
    renderPage()
    expect(await screen.findAllByTestId('Repositories.GitHub.Refused')).not.toHaveLength(0)
  })

  it('shows Setup details with the address and no secret', async () => {
    mockReads([REPO], undefined, undefined, [aGithubConnection()])
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Menu'))
    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Setup'))

    const dialog = await screen.findByTestId('GitHubSetup.Dialog')
    expect(within(dialog).getByTestId('GitHubSetup.Address.Value')).toHaveTextContent('/hooks/github/Zk3q0b1v8Xw2n5Yd')
    expect(within(dialog).queryByTestId('GitHubSetup.Secret.Value')).toBeNull()
    expect(within(dialog).getByTestId('GitHubSetup.NoSecret')).toBeInTheDocument()

    await userEvent.keyboard('{Escape}')
    await waitFor(() => expect(screen.queryByTestId('GitHubSetup.Dialog')).toBeNull())
  })

  it('asks before replacing the secret, then shows the new one once', async () => {
    mockReads([REPO], undefined, undefined, [aGithubConnection()])
    const post = vi
      .spyOn(api, 'post')
      .mockResolvedValue(aGithubConnectionSecret({ secret: 'NEW-SECRET-VALUE' }) as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Menu'))
    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Rotate'))
    const confirm = await screen.findByTestId('Repositories.GitHub.Confirm')
    expect(confirm).toHaveTextContent('old secret stops working')
    expect(post).not.toHaveBeenCalled()

    await userEvent.click(within(confirm).getByTestId('Repositories.GitHub.Confirm.Submit'))

    expect(await screen.findByTestId('GitHubSetup.Secret.Value')).toHaveTextContent('NEW-SECRET-VALUE')
    expect(screen.queryByTestId('Repositories.GitHub.Confirm')).toBeNull()
  })

  it('disconnects after a confirmation that names the repository', async () => {
    mockReads([REPO], undefined, undefined, [aGithubConnection()])
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Menu'))
    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Disconnect'))
    const confirm = await screen.findByTestId('Repositories.GitHub.Confirm')
    expect(confirm).toHaveTextContent('Disconnect acme-storefront from GitHub?')

    await userEvent.click(within(confirm).getByTestId('Repositories.GitHub.Confirm.Cancel'))
    expect(del).not.toHaveBeenCalled()

    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Menu'))
    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Disconnect'))
    await userEvent.click(within(await screen.findByTestId('Repositories.GitHub.Confirm')).getByTestId('Repositories.GitHub.Confirm.Submit'))

    await waitFor(() =>
      expect(del).toHaveBeenCalledWith(
        `/projects/${PROJECT_ID}/repositories/repo1/github-connection`,
        expect.anything(),
      ),
    )
    await waitFor(() => expect(screen.queryByTestId('Repositories.GitHub.Confirm')).toBeNull())
  })

  it('keeps a refused connect on the row, in words', async () => {
    mockReads([REPO])
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(403, 'You may not change this project.'))
    drivingAFailedWrite()
    renderPage()

    await userEvent.click(await screen.findByTestId('Repositories.GitHub.Connect'))

    expect(await screen.findByTestId('Repositories.GitHub.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('GitHubSetup.Dialog')).toBeNull()
  })

  it('shows a failed read in the cell, with a retry, and the rest of the row stays', async () => {
    mockReads([REPO], undefined, undefined, new Error('boom'))
    drivingAFailedRead()
    renderPage()

    expect(await screen.findByTestId('Repositories.GitHub.Failed')).toBeInTheDocument()
    expect(screen.getByTestId('Repositories.Row.Name')).toHaveTextContent('acme-storefront')
    await userEvent.click(screen.getByTestId('Repositories.GitHub.Retry'))
  })

  it('shows no GitHub cell, and reads no connections, to someone who cannot change the project', async () => {
    mockReads([REPO], ['project:read'])
    const get = api.get as unknown as { mock: { calls: unknown[][] } }
    renderPage()

    await screen.findByTestId('Repositories.Row')
    expect(screen.queryByTestId('Repositories.GitHub.repo1')).toBeNull()
    expect(get.mock.calls.some(([path]) => String(path).includes('github-connections'))).toBe(false)
  })
})
