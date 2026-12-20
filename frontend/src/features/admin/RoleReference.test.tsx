import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Role } from '../../api/types'
import { allPermissions } from '../../lib/permissions'
import { aRole } from '../../test/fixtures'
import { RoleReference } from './RoleReference'

const role = (name: Role['name'], extra: Partial<Role> = {}) =>
  aRole({ id: `r-${name}`, name, description: `About ${name}.`, ...extra })

const CATALOGUE = [
  role('Automation Service', { assignable: false }),
  role('Agent', { assignable: false }),
  role('Instance Admin', { scope: 'SYSTEM' }),
  role('Finance', { scope: 'COMPANY' }),
  role('Account Manager', { scope: 'COMPANY' }),
  role('Company Admin', { scope: 'COMPANY' }),
  role('Member', { permissions: ['project:read', 'case:create'] }),
  role('Manager', { permissions: ['project:members'] }),
]

describe('RoleReference', () => {
  it('TP-051 (AC15): lists the six roles, then the two credential kinds, under their own names', () => {
    render(<RoleReference roles={CATALOGUE} testId="Roles" />)

    const items = screen.getAllByTestId('Roles.Item')
    expect(items.map((item) => within(item).getByRole('heading').textContent)).toEqual([
      'Manager',
      'Member',
      'Company Admin',
      'Account Manager',
      'Finance',
      'Instance Admin',
      'Assistant',
      'CI credential',
    ])
    expect(within(items[6]!).getByText('credential')).toBeInTheDocument()
    expect(within(items[0]!).getByText('project')).toBeInTheDocument()
  })

  it('TP-051: words what each can do from the catalogue, never as keys', () => {
    render(<RoleReference roles={[CATALOGUE[6]!]} testId="Roles" />)

    const permissions = screen.getByTestId('Roles.Permissions')
    expect(permissions).toHaveTextContent(/open this project/)
    expect(permissions).not.toHaveTextContent('case:create')
  })

  it('flags a role that holds the whole catalogue rather than listing it', () => {
    render(
      <RoleReference roles={[role('Instance Admin', { permissions: allPermissions })]} testId="Roles" />,
    )

    expect(screen.getByTestId('Roles.AllPermissions')).toBeInTheDocument()
    expect(screen.queryByTestId('Roles.Permissions')).not.toBeInTheDocument()
  })
})
