import { render, screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { aCiCredential, aStack, aUserRef } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { SettingsLandingPage } from './SettingsLandingPage'

/** The two cards plan 034 added. Every other card's read is refused here, and is not the subject. */
function renderLanding(keys: PermissionKey[]) {
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (/^\/projects\/[^/]+\/members$/.test(path)) {
      return [aUserRef({ id: 'u1' }), aUserRef({ id: 'u2' })]
    }
    if (/^\/projects\/[^/]+\/stacks(\?.*)?$/.test(path)) {
      return [aStack({ id: 'a' }), aStack({ id: 'b', name: 'Frontend' })]
    }
    if (/^\/projects\/[^/]+\/ci-credentials$/.test(path)) {
      return [
        aCiCredential({ id: 'live' }),
        aCiCredential({ id: 'dead', revokedAt: '2026-01-02T00:00:00Z' }),
      ]
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  render(
    <TestProviders client={createTestQueryClient()} userId="u1" route="/projects/p1/settings">
      <Routes>
        <Route path="/projects/:projectId/settings" element={<SettingsLandingPage />} />
      </Routes>
    </TestProviders>,
  )
  return get
}

beforeEach(() => {
  vi.restoreAllMocks()
  drivingAFailedRead()
})

describe('SettingsLandingPage — People and CI credentials', () => {
  it('AC13: counts the people, and the credentials that are not revoked', async () => {
    renderLanding(MANAGER_KEYS)

    expect(await screen.findByText('2 members')).toBeInTheDocument()
    expect(await screen.findByText('1 live credential')).toBeInTheDocument()
  })

  it('AC17: shows a Member the people, and asks for no credentials', async () => {
    const get = renderLanding(MEMBER_KEYS)

    expect(await screen.findByText('2 members')).toBeInTheDocument()
    expect(screen.queryByText(/live credential/)).not.toBeInTheDocument()
    expect(get.mock.calls.map(([path]) => path)).not.toContain('/projects/p1/ci-credentials')
  })
})

describe('SettingsLandingPage — Stacks (plan 036)', () => {
  it('counts the active stacks for a Manager', async () => {
    renderLanding(MANAGER_KEYS)

    expect(await screen.findByText('2 active stacks')).toBeInTheDocument()
  })

  it('lists no Stacks card for a Member, and reads no stacks for it', async () => {
    const get = renderLanding(MEMBER_KEYS)

    await screen.findByText('2 members')
    expect(screen.queryByTestId('Settings.Fact.Stacks')).toBeNull()
    expect(get.mock.calls.map(([path]) => String(path)).some((path) => path.includes('/stacks'))).toBe(false)
  })
})
