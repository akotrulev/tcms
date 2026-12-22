import { render, screen, waitFor } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { PermissionKey } from '../../api/types'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { SettingsSubnav } from './SettingsSubnav'
import { anAssistStatus } from '../../test/fixtures'

function renderSubnav(permissions: PermissionKey[], route: string, aiOn = false) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus(aiOn ? {} : { enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return render(
    <TestProviders client={createTestQueryClient()} userId="user-1" route={route}>
      <Routes>
        <Route path="/projects/:projectId/*" element={<SettingsSubnav projectId="p1" />} />
      </Routes>
    </TestProviders>,
  )
}

describe('SettingsSubnav', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('marks the section the route is on', async () => {
    renderSubnav(['project:read'], '/projects/p1/settings/workflow')

    const current = await screen.findByTestId('Settings.Subnav.Workflow')
    expect(current).toHaveAttribute('aria-current', 'page')
    expect(screen.getByTestId('Settings.Subnav.General')).not.toHaveAttribute('aria-current')
  })

  it('lists a gated section only for a caller who holds its key', async () => {
    renderSubnav(['project:read'], '/projects/p1/settings/general')
    await screen.findByTestId('Settings.Subnav.General')
    expect(screen.queryByTestId('Settings.Subnav.Imports')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Settings.Subnav.Projectaudit')).not.toBeInTheDocument()
  })

  it('lists it when the key is held', async () => {
    renderSubnav(['project:read', 'project:contribute', 'project:audit'], '/projects/p1/settings/general')
    await waitFor(() => expect(screen.getByTestId('Settings.Subnav.Imports')).toBeInTheDocument())
    expect(screen.getByTestId('Settings.Subnav.Projectaudit')).toBeInTheDocument()
  })

  it.each([
    ['a Member', MEMBER_KEYS, false],
    ['a Manager', MANAGER_KEYS, true],
  ] as const)('lists the Manager sections for %s only when they are theirs', async (_who, keys, offered) => {
    renderSubnav([...keys], '/projects/p1/settings/general')

    // Imports is a Member's, so its arrival is the proof the permission answer is in.
    await screen.findByTestId('Settings.Subnav.Imports')
    for (const section of ['Stacks', 'Notifications', 'Issuetracker', 'Projectaudit']) {
      expect(screen.queryByTestId(`Settings.Subnav.${section}`) !== null).toBe(offered)
    }
  })

  it.each([
    ['a Member', MEMBER_KEYS, false],
    ['a Manager', MANAGER_KEYS, true],
  ] as const)('TP-052 (AC17, AC13): offers %s People, and CI credentials only to a Manager', async (_who, keys, offered) => {
    renderSubnav([...keys], '/projects/p1/settings/people')

    await screen.findByTestId('Settings.Subnav.Imports')
    expect(screen.getByTestId('Settings.Subnav.People')).toHaveAttribute('aria-current', 'page')
    expect(screen.queryByTestId('Settings.Subnav.CIcredentials') !== null).toBe(offered)
  })

  it.each([
    ['a Manager', MANAGER_KEYS, true, true],
    ['a Manager with AI off', MANAGER_KEYS, false, false],
    ['a Member', MEMBER_KEYS, true, false],
  ] as const)('AC8 AC24 TP-182 TP-205: Server agent for %s', async (_who, keys, aiOn, offered) => {
    renderSubnav([...keys], '/projects/p1/settings/general', aiOn)

    await screen.findByTestId('Settings.Subnav.Imports')
    await waitFor(() => expect(screen.queryByTestId('Settings.Subnav.Serveragent') !== null).toBe(offered))
  })
})
