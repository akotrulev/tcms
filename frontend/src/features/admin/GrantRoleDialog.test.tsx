import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { GrantRoleDialog } from './GrantRoleDialog'
import { aRoleAssignment, aTeam } from '../../test/fixtures'
import { heldPermissions } from '../../test/permissions'
import type { PermissionKey } from '../../api/types'
import { drivingAFailedWrite } from '../../test/renderFailures'

/**
 * The company-wide grant dialog (034): company roles and Member on every project, and nothing else.
 *
 *   1. **The exact set of role options.** Manager is for a person on one project, so it is offered
 *      to nobody here, team or person; the two credential ceilings and the operator's role are
 *      never offered. A dialog that offered one would offer a `400`.
 *   2. **Every grant made here names no project.** A role on one project is granted on that
 *      project's People screen.
 *   3. **Grant is gated on `company:members`**, disabled with the gate's own sentence.
 */

const roles = [
  {
    id: 'role-instance',
    name: 'Instance Admin',
    scope: 'SYSTEM',
    builtIn: true,
    assignable: true,
    description: 'The operator.',
    permissions: [],
  },
  {
    id: 'role-company',
    name: 'Company Admin',
    scope: 'COMPANY',
    builtIn: true,
    assignable: true,
    description: 'Everything in this company.',
    permissions: [],
  },
  {
    id: 'role-member',
    name: 'Member',
    scope: 'PROJECT',
    builtIn: true,
    assignable: true,
    description: 'Tests and runs.',
    permissions: ['project:read'],
  },
  {
    id: 'role-manager',
    name: 'Manager',
    scope: 'PROJECT',
    builtIn: true,
    assignable: true,
    description: 'Runs one project.',
    permissions: ['project:read', 'project:members'],
  },
  {
    id: 'role-agent',
    name: 'Agent',
    scope: 'PROJECT',
    builtIn: true,
    // PROJECT-scope, so only `assignable` keeps it out. The server refuses every grant of it.
    assignable: false,
    description: 'Carried by an agent.',
    permissions: [],
  },
]

const users = [
  { id: 'user-1', displayName: 'Ana Petrova', email: 'ana@example.com', avatarUrl: null, status: 'ACTIVE', lastLoginAt: null, teams: [] },
]

const teams = [aTeam({ id: 'team-qa', name: 'QA Chapter' })]

/** One mock for every read the dialog and its gate make, routed by path. */
function mockReads({ company }: { company: PermissionKey[] }) {
  const read = async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(company, {}, null)
    if (path === '/roles') return roles
    if (path === '/users') return users
    if (path === '/teams') return teams
    throw new Error(`unmocked read: ${path}`)
  }
  vi.spyOn(api, 'get').mockImplementation(read as never)
}

function renderDialog(onGranted = () => {}) {
  return render(
    <TestProviders client={createTestQueryClient()}>
      <GrantRoleDialog open onClose={() => {}} onGranted={onGranted} />
    </TestProviders>,
  )
}

/**
 * ~~MUI renders a select's options into a portal, so the listbox is found on the document.~~ →
 * **superseded (007 T15).** All three fields here are native selects, so the options are the box's
 * own children. Only these two helpers and one `closest()` in the assertion below changed; no
 * expectation in this file moved.
 */
async function chooseFrom(testId: string, optionName: string | RegExp) {
  const select = await screen.findByTestId(testId)
  await userEvent.selectOptions(
    select,
    await within(select).findByRole('option', { name: optionName }),
  )
}

/**
 * Awaited, not snapshotted. Every list here is served by a query, so the box paints with its
 * placeholder alone and fills in a tick later — a synchronous read returns `[]` for a control that
 * is about to be correct. Under MUI the click that opened the portal supplied that wait for free.
 */
async function optionNames(testId: string) {
  const select = await screen.findByTestId(testId)
  await waitFor(() => {
    expect(within(select).getAllByRole('option').length).toBeGreaterThan(1)
  })
  return within(select)
    .getAllByRole('option')
    .map((option) => option.textContent)
    .filter((name) => name !== 'Choose a role' && name !== 'Choose a person or a team')
}

describe('GrantRoleDialog', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('TP-050 (AC10, AC15): offers the company roles and Member on every project, nothing else', async () => {
    mockReads({ company: ['company:members'] })
    renderDialog()
    await screen.findByTestId('Admin.Grant')

    expect(await optionNames('Admin.Grant.Role')).toEqual([
      'Company Admin',
      'Member (on every project)',
    ])
    expect(screen.queryByTestId('Admin.Grant.Scope')).not.toBeInTheDocument()
  })

  it.each([
    ['a person', 'Ana Petrova', { userId: 'user-1', teamId: null }],
    ['a team', 'QA Chapter (team)', { userId: null, teamId: 'team-qa' }],
  ])('AC10: grants Member on every project to %s, naming no project', async (_who, subject, ids) => {
    mockReads({ company: ['company:members'] })
    const post = vi.spyOn(api, 'post').mockResolvedValue(aRoleAssignment())
    const onGranted = vi.fn()
    renderDialog(onGranted)
    await screen.findByTestId('Admin.Grant')

    await chooseFrom('Admin.Grant.Role', 'Member (on every project)')
    await chooseFrom('Admin.Grant.Subject', subject)
    await userEvent.click(screen.getByTestId('Admin.Grant.Submit'))

    expect(post).toHaveBeenCalledWith('/role-assignments', {
      roleId: 'role-member',
      projectId: null,
      ...ids,
    })
    await waitFor(() => expect(onGranted).toHaveBeenCalled())
  })

  it('says what a company-wide Member reaches', async () => {
    mockReads({ company: ['company:members'] })
    renderDialog()
    await screen.findByTestId('Admin.Grant')

    await chooseFrom('Admin.Grant.Role', 'Member (on every project)')

    expect(screen.getByTestId('Admin.Grant.Role')).toHaveAccessibleDescription(
      /every project, including ones created later/i,
    )
  })

  it('disables Grant with a reason for a caller without company:members', async () => {
    mockReads({ company: ['company:read'] })
    renderDialog()

    const grant = await screen.findByTestId('Admin.Grant.Submit')
    await waitFor(() => expect(grant).toBeDisabled())
    await userEvent.hover(grant.parentElement!)
    expect(await screen.findByRole('tooltip')).toHaveTextContent(
      'Needs Manage company members, held by Company Admin.',
    )
  })

  it('lands a server field error on the control that caused it', async () => {
    // The refused write is the subject: this asserts where its field error lands.
    drivingAFailedWrite()
    mockReads({ company: ['company:members'] })
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(400, 'Check the highlighted fields.', {
        userId: ['That person is not a member of this company.'],
      }),
    )
    renderDialog()
    await screen.findByTestId('Admin.Grant')

    await chooseFrom('Admin.Grant.Role', 'Company Admin')
    await chooseFrom('Admin.Grant.Subject', 'Ana Petrova')
    await userEvent.click(screen.getByTestId('Admin.Grant.Submit'))

    expect(
      await screen.findByText('That person is not a member of this company.'),
    ).toBeInTheDocument()
  })

  it('shows a refusal no field owns above the form', async () => {
    drivingAFailedWrite()
    mockReads({ company: ['company:members'] })
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(503, 'down'))
    renderDialog()
    await screen.findByTestId('Admin.Grant')

    await chooseFrom('Admin.Grant.Role', 'Company Admin')
    await chooseFrom('Admin.Grant.Subject', 'Ana Petrova')
    await userEvent.click(screen.getByTestId('Admin.Grant.Submit'))

    expect(await screen.findByTestId('Admin.Grant.Error')).toBeInTheDocument()
  })
})
