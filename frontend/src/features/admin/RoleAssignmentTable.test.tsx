import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, RoleAssignment } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { aRole, aRoleAssignment, aUserRef } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { RoleAssignmentTable } from './RoleAssignmentTable'

/**
 * The company screen lists every grant the caller may read, which since 034 is more than they may
 * revoke (D17) — so the gate is asked row by row.
 */

const person = (id: string, displayName: string) => aUserRef({ id, displayName })

const OWN: RoleAssignment = aRoleAssignment({
  id: 'ra-own',
  user: person('u1', 'Ada'),
  projectId: 'p1',
  projectName: 'Alpha',
  grantedBy: person('u9', 'Olga'),
})
const OTHERS: RoleAssignment = aRoleAssignment({
  id: 'ra-other',
  user: person('u2', 'Grace'),
  projectId: 'p2',
  projectName: 'Beta',
})
const EVERYWHERE: RoleAssignment = aRoleAssignment({
  id: 'ra-everywhere',
  user: person('u3', 'Lin'),
  projectId: null,
  projectName: null,
})
const ADMIN: RoleAssignment = aRoleAssignment({
  id: 'ra-admin',
  role: aRole({ name: 'Company Admin', scope: 'COMPANY' }),
  user: null,
  team: { id: 't1', name: 'QA' },
  projectId: null,
  projectName: null,
})

/** A Manager of p1: nothing on p2, nothing company-wide. */
function serve(company: PermissionKey[] = ['company:read']) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/me/permissions?projectId=p1') return heldPermissions(MANAGER_KEYS, {}, 'p1')
    if (path === '/me/permissions?projectId=p2') return heldPermissions(MEMBER_KEYS, {}, 'p2')
    if (path === '/me/permissions') return heldPermissions(company, {}, null)
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderTable(rows: RoleAssignment[]) {
  return render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <RoleAssignmentTable rows={rows} testId="Admin.Assignments" />
    </TestProviders>,
  )
}

async function revokeButtonOf(who: string) {
  const row = (await screen.findAllByTestId('Admin.Assignments.Row')).find((candidate) =>
    candidate.textContent?.startsWith(who),
  )!
  return within(row).getByTestId('Admin.Assignments.Row.Revoke')
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('RoleAssignmentTable — actions per row', () => {
  it('AC17: offers Revoke on the project the caller manages, and on no other row', async () => {
    serve()
    renderTable([OWN, OTHERS, EVERYWHERE])

    await waitFor(async () => expect(await revokeButtonOf('Ada')).toBeEnabled())
    expect(await revokeButtonOf('Grace')).toBeDisabled()
    expect(await revokeButtonOf('Lin')).toBeDisabled()
  })

  it('AC9: says which rows are every project and which are the company, and who granted', async () => {
    serve(['company:members'])
    renderTable([EVERYWHERE, ADMIN, OWN])

    expect(await screen.findByText('Every project')).toBeInTheDocument()
    expect(screen.getByText('Company-wide')).toBeInTheDocument()
    expect(screen.getByText('QA (team)')).toBeInTheDocument()
    expect(screen.getByTestId('Admin.Assignments.Row.GrantedBy')).toHaveTextContent('by Olga')
  })

  it('AC6: shows the last-Manager refusal on the row that drew it', async () => {
    drivingAFailedWrite()
    serve()
    const sentence = "Ada is this project's only Manager. Make someone else Manager first."
    vi.spyOn(api, 'del').mockRejectedValue(
      new ApiError(
        409, sentence, null, null, null,
        'A project needs a Manager', null, null, null, 'last-manager',
      ),
    )
    renderTable([OWN])

    await waitFor(async () => expect(await revokeButtonOf('Ada')).toBeEnabled())
    await userEvent.click(await revokeButtonOf('Ada'))

    expect(await screen.findByTestId('Admin.Assignments.Row.Error')).toHaveTextContent(sentence)
  })

  it('shows the refusal to revoke one’s own right to revoke', async () => {
    drivingAFailedWrite()
    serve()
    vi.spyOn(api, 'del').mockRejectedValue(
      new ApiError(400, 'Invalid.', { assignmentId: ['You cannot revoke your own access.'] }),
    )
    renderTable([OWN])

    await waitFor(async () => expect(await revokeButtonOf('Ada')).toBeEnabled())
    await userEvent.click(await revokeButtonOf('Ada'))

    expect(await screen.findByTestId('Admin.Assignments.Row.Error')).toHaveTextContent(
      'You cannot revoke your own access.',
    )
  })
})
