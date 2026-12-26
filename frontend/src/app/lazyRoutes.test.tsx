/**
 * A deploy under an open tab: the chunk of a split page is gone. The public routes have no shell, so
 * theirs reaches the root boundary; `/projects` keeps the shell around it.
 */
import { render, screen } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import { AuthContext, type AuthValue } from '../auth/authContextValue'
import { RootErrorBoundary } from '../components/ErrorBoundaries'
import { BUILD_ID } from '../lib/reportClientError'
import { NotificationsProvider } from '../notifications/NotificationsProvider'
import { aCurrentUser } from '../test/fixtures'
import { createTestQueryClient } from '../test/queryClient'
import { renderingIntoAnErrorBoundary } from '../test/renderFailures'
import { TestProviders } from '../test/TestProviders'
import { ColorSchemeProvider } from './colorScheme'
import { AppRouter } from './router'

const gone = vi.hoisted(
  () => () => new TypeError('Failed to fetch dynamically imported module: /assets/Page-old.js'),
)

vi.mock('../features/auth/LoginPage', () => ({
  get LoginPage(): never {
    throw gone()
  },
}))
vi.mock('../features/auth/AcceptInvitationPage', () => ({
  get AcceptInvitationPage(): never {
    throw gone()
  },
}))
vi.mock('../features/projects/ProjectsPage', () => ({
  get ProjectsPage(): never {
    throw gone()
  },
}))

function open(route: string, user: AuthValue['user'], children: ReactNode = <AppRouter />) {
  const session: AuthValue = {
    user,
    status: 'ready',
    login: async () => aCurrentUser(),
    adoptSession: async () => aCurrentUser(),
    logout: () => {},
  }
  return render(
    <RootErrorBoundary>
      <TestProviders client={createTestQueryClient()} route={route}>
        <AuthContext value={session}>
          <ColorSchemeProvider>
            <NotificationsProvider>{children}</NotificationsProvider>
          </ColorSchemeProvider>
        </AuthContext>
      </TestProviders>
    </RootErrorBoundary>,
  )
}

beforeEach(() => {
  renderingIntoAnErrorBoundary() // the failed chunk is the subject
  // The one automatic reload is spent, so the fallback stays on screen to be read.
  sessionStorage.setItem('tcms.skewReloadAttempted', BUILD_ID)
  vi.spyOn(api, 'get').mockImplementation(() => new Promise(() => {}))
})

describe('a split page whose chunk is gone', () => {
  it.each(['/login', '/accept-invitation?token=t'])('offers a reload on %s', async (route) => {
    open(route, null)

    expect(await screen.findByTestId('Root.Skew')).toHaveTextContent('A newer version is available')
    expect(screen.getByRole('button', { name: 'Reload' })).toBeInTheDocument()
  })

  it('offers a reload inside the shell on /projects', async () => {
    open('/projects', aCurrentUser())

    expect(await screen.findByTestId('Route.Skew')).toHaveTextContent('A newer version is available')
    expect(screen.getByTestId('Nav.Wordmark')).toBeInTheDocument()
  })
})
