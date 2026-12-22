import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, RoleAssignment, RoleAssignmentInput, Team, User } from '../../api/types'
import { toast } from '../../notifications/toast'
import { TestProviders } from '../../test/TestProviders'
import {
  anAssistStatus,
  aProject,
  aProjectInvitation,
  aRole,
  aRoleAssignment,
  aTeam,
  aUser,
  aUserRef,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { PeopleSettingsPage } from './PeopleSettingsPage'

vi.mock('../../notifications/toast', () => ({ toast: vi.fn() }))

/** S1–S3 of plan 034, and journeys J1–J3, against a server whose grants change as it is written to. */

const MANAGER = aRole({ id: 'r-manager', name: 'Manager', permissions: MANAGER_KEYS })
const MEMBER = aRole({ id: 'r-member', name: 'Member', permissions: MEMBER_KEYS })
const COMPANY_ADMIN = aRole({
  id: 'r-admin',
  name: 'Company Admin',
  scope: 'COMPANY',
  permissions: MANAGER_KEYS,
})
const FINANCE = aRole({ id: 'r-finance', name: 'Finance', scope: 'COMPANY', permissions: [] })
const ROLES = [MANAGER, MEMBER, COMPANY_ADMIN, FINANCE]

const person = (id: string, displayName: string, status: User['status'] = 'ACTIVE') =>
  aUser({ id, displayName, email: `${id}@acme.test`, status })

const ADA = person('u-ada', 'Ada')
const GRACE = person('u-grace', 'Grace')
const LIN = person('u-lin', 'Lin')
const OLGA = person('u-olga', 'Olga')
const GONE = person('u-gone', 'Gone', 'DEACTIVATED')

const QA: Team = aTeam({
  id: 't-qa',
  name: 'QA Chapter',
  members: [aUserRef({ id: LIN.id, displayName: LIN.displayName })],
})

const ref = (user: User) =>
  aUserRef({ id: user.id, displayName: user.displayName, email: user.email })

const onProject = (id: string, user: User, role = MEMBER): RoleAssignment =>
  aRoleAssignment({ id, role, user: ref(user), projectId: 'p1', projectName: 'Storefront' })

const companyWide = (id: string, user: User, role = MEMBER): RoleAssignment =>
  aRoleAssignment({ id, role, user: ref(user), projectId: null, projectName: null })

const ADA_MANAGES = onProject('ra-ada', ADA, MANAGER)

let grants: RoleAssignment[]
let users: User[]

function serve({
  keys = MANAGER_KEYS,
  initial = [ADA_MANAGES],
  teams = [QA],
  roster = [ADA, GRACE, LIN, OLGA, GONE],
}: {
  keys?: PermissionKey[]
  initial?: RoleAssignment[]
  teams?: Team[]
  roster?: User[]
} = {}) {
  grants = [...initial]
  users = [...roster]
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p1', name: 'Storefront' })
    if (path === '/role-assignments') return grants
    if (path === '/teams') return teams
    if (path === '/users') return users
    if (path === '/roles') return ROLES
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string, body: unknown) => {
    if (path === '/role-assignments') {
      const input = body as RoleAssignmentInput
      const added = onProject(
        'ra-new',
        users.find((user) => user.id === input.userId) ?? GRACE,
        ROLES.find((role) => role.id === input.roleId),
      )
      grants = [...grants, added]
      return added
    }
    throw new Error(`unmocked write: ${path}`)
  }) as never)
  const patch = vi.spyOn(api, 'patch').mockImplementation((async (path: string, body: unknown) => {
    const id = path.split('/').pop()
    const roleId = (body as { roleId: string }).roleId
    grants = grants.map((grant) =>
      grant.id === id ? { ...grant, role: ROLES.find((role) => role.id === roleId)! } : grant,
    )
    return grants.find((grant) => grant.id === id)
  }) as never)
  const del = vi.spyOn(api, 'del').mockImplementation((async (path: string) => {
    grants = grants.filter((grant) => grant.id !== path.split('/').pop())
  }) as never)
  return { get, post, patch, del }
}

function renderPeople() {
  return render(
    <TestProviders client={createTestQueryClient()} userId="u-ada" route="/projects/p1/settings/people">
      <Routes>
        <Route path="/projects/:projectId/settings/people" element={<PeopleSettingsPage />} />
      </Routes>
    </TestProviders>,
  )
}

/** The row naming somebody. Waits, because the list is four reads. */
async function rowOf(name: string) {
  const table = await screen.findByTestId('People.Table')
  return waitFor(() => {
    const row = within(table)
      .getAllByTestId('People.Table.Row')
      .find((candidate) => candidate.querySelector('td')?.textContent?.startsWith(name))
    expect(row, `no row for ${name}`).toBeDefined()
    return row!
  })
}

const roleOf = (row: HTMLElement) => within(row).getByTestId('People.Table.Row.Role')

async function openMenu(name: string) {
  const row = await rowOf(name)
  await userEvent.click(await within(row).findByTestId('People.RowMenu'))
}

async function pick(select: HTMLElement, label: RegExp) {
  await userEvent.selectOptions(select, await within(select).findByRole('option', { name: label }))
}

beforeEach(() => {
  vi.restoreAllMocks()
  vi.mocked(toast).mockClear()
})

describe('People — the journeys', () => {
  it('J1 (TP-001, AC4, AC3): a Manager adds a person, then makes them Manager', async () => {
    const { post, patch } = serve()
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /Grace/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    expect(post).toHaveBeenCalledWith('/role-assignments', {
      roleId: 'r-member',
      projectId: 'p1',
      userId: 'u-grace',
      teamId: null,
    })
    await waitFor(() => expect(screen.queryByTestId('AddPeople')).not.toBeInTheDocument())
    expect(roleOf(await rowOf('Grace'))).toHaveTextContent('Member')

    await openMenu('Grace')
    await userEvent.click(await screen.findByTestId('People.RowMenu.MakeManager'))

    expect(patch.mock.calls[0]?.slice(0, 2)).toEqual([
      '/role-assignments/ra-new',
      { roleId: 'r-manager' },
    ])
    await waitFor(async () => expect(roleOf(await rowOf('Grace'))).toHaveTextContent('Manager'))
  })

  it('J1 (TP-001): the dialog says which role somebody already holds', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      new ApiError(
        409, 'Already on this project as Member.', null, null, null,
        'Already on this project', null, null, null, 'already-on-project',
      ),
    )
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /Grace/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    expect(await screen.findByTestId('AddPeople.Error')).toHaveTextContent(
      'Already on this project as Member.',
    )
  })

  it('J2 (TP-002, AC5): a Manager invites by email, and the row reads Member, Invited', async () => {
    const { post } = serve()
    post.mockImplementation((async (path: string, body: unknown) => {
      expect(path).toBe('/projects/p1/invitations')
      const { email, displayName } = body as { email: string; displayName: string }
      const nina = aUser({ id: 'u-nina', displayName, email, status: 'INVITED' })
      const invited = onProject('ra-nina', nina)
      users = [...users, nina]
      grants = [...grants, invited]
      return aProjectInvitation({ ...invited, projectId: 'p1', projectName: 'Storefront', team: null, user: ref(nina) })
    }) as never)
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.InviteButton'))
    await userEvent.type(screen.getByTestId('InvitePerson.Email'), 'nina@acme.test')
    await userEvent.type(screen.getByTestId('InvitePerson.Name'), 'Nina')
    await userEvent.click(screen.getByTestId('InvitePerson.Submit'))

    expect(post.mock.calls[0]?.[1]).toEqual({ email: 'nina@acme.test', displayName: 'Nina' })
    const row = await rowOf('Nina')
    expect(roleOf(row)).toHaveTextContent('Member')
    expect(within(row).getByTestId('People.Table.Row.Status')).toHaveTextContent('Invited')
    expect(screen.queryByTestId('InvitePerson')).not.toBeInTheDocument()
    expect(toast).toHaveBeenCalledWith('Nina is invited, as Member.', { variant: 'success' })
  })

  it('J3 (TP-003, AC6): demoting the only Manager is refused on the row, and nothing changes', async () => {
    drivingAFailedWrite()
    const sentence = "Ada is this project's only Manager. Make someone else Manager first."
    const { patch } = serve()
    patch.mockRejectedValue(
      new ApiError(
        409, sentence, null, null, null,
        'A project needs a Manager', null, null, null, 'last-manager',
      ),
    )
    renderPeople()

    await openMenu('Ada')
    await userEvent.click(await screen.findByTestId('People.RowMenu.MakeMember'))

    const row = await rowOf('Ada')
    expect(await within(row).findByTestId('People.Table.Row.Error')).toHaveTextContent(sentence)
    expect(roleOf(row)).toHaveTextContent('Manager')
  })
})

describe('People — who sees what', () => {
  it('TP-047 (AC17, AC2): a Member reads every person and role, and is offered no control', async () => {
    serve({
      keys: MEMBER_KEYS,
      initial: [ADA_MANAGES, onProject('ra-grace', GRACE)],
    })
    renderPeople()

    expect(roleOf(await rowOf('Ada'))).toHaveTextContent('Manager')
    expect(roleOf(await rowOf('Grace'))).toHaveTextContent('Member')
    // Imports is a Member's, so its arrival proves the permission answer is in.
    await screen.findByTestId('Settings.Subnav.Imports')
    expect(screen.queryByTestId('People.AddButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('People.InviteButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('People.RowMenu')).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Actions' })).not.toBeInTheDocument()
  })

  it.each([
    ['only company grants', [companyWide('ra-ca', OLGA, COMPANY_ADMIN)]],
    ['a company-wide Member', [companyWide('ra-cm', GRACE)]],
    ['a Member on the project', [onProject('ra-grace', GRACE)]],
  ])('TP-048 (AC7): says the project has no Manager with %s', async (_what, initial) => {
    serve({ initial })
    renderPeople()

    expect(await screen.findByTestId('People.NoManagerBanner')).toHaveTextContent(
      'This project has no Manager. A Company Admin can make someone Manager.',
    )
  })

  it('TP-048 (AC7): says nothing when a person holds Manager on the project', async () => {
    serve()
    renderPeople()

    await rowOf('Ada')
    await screen.findByTestId('People.AddButton')
    expect(screen.queryByTestId('People.NoManagerBanner')).not.toBeInTheDocument()
  })

  it('TP-048: says nothing to a reader who cannot read the project', async () => {
    serve({ keys: [], initial: [companyWide('ra-ca', OLGA, COMPANY_ADMIN)] })
    renderPeople()

    await rowOf('Olga')
    expect(screen.queryByTestId('People.NoManagerBanner')).not.toBeInTheDocument()
  })

  it('lists where each row comes from, and leaves out roles that reach no project', async () => {
    serve({
      initial: [
        companyWide('ra-ca', OLGA, COMPANY_ADMIN),
        companyWide('ra-fin', LIN, FINANCE),
        companyWide('ra-cm', GRACE),
        aRoleAssignment({
          id: 'ra-qa',
          role: MEMBER,
          user: null,
          team: { id: QA.id, name: QA.name },
          projectId: 'p1',
          projectName: 'Storefront',
        }),
        ADA_MANAGES,
        aRoleAssignment({ id: 'ra-else', role: MANAGER, user: ref(LIN), projectId: 'p2', projectName: 'Other' }),
      ],
    })
    renderPeople()

    await rowOf('Ada')
    const froms = screen.getAllByTestId('People.Table.Row.From').map((cell) => cell.textContent)
    expect(froms).toEqual(['Direct', 'Team QA Chapter', 'The company', 'Company Admin'])
    // A team row names its people, so each person's role can be read.
    expect(within(await rowOf('QA Chapter')).getByText('Lin')).toBeInTheDocument()
    expect(screen.queryByTestId('People.OnlyAdmins')).not.toBeInTheDocument()
  })

  it('says nobody has been added when only Company Admins reach the project', async () => {
    serve({ initial: [companyWide('ra-ca', OLGA, COMPANY_ADMIN)] })
    renderPeople()

    expect(await screen.findByTestId('People.OnlyAdmins')).toBeInTheDocument()
  })

  it('TP-049 (AC9): rows from the company have no actions, and that person can be made Manager here', async () => {
    const { patch } = serve({ initial: [ADA_MANAGES, companyWide('ra-cm', GRACE)] })
    renderPeople()

    const inherited = await rowOf('Grace')
    expect(within(inherited).getByTestId('People.Table.Row.From')).toHaveTextContent('The company')
    await screen.findByTestId('People.AddButton')
    expect(within(inherited).queryByTestId('People.RowMenu')).not.toBeInTheDocument()

    await userEvent.click(screen.getByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /Grace/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    await waitFor(() => expect(screen.queryByTestId('AddPeople')).not.toBeInTheDocument())
    await waitFor(() =>
      expect(screen.getByTestId('People.Table.Row.Replaced')).toBeInTheDocument(),
    )
    await openMenu('Grace')
    await userEvent.click(await screen.findByTestId('People.RowMenu.MakeManager'))
    expect(patch.mock.calls[0]?.[0]).toBe('/role-assignments/ra-new')
  })

  it('shows the region as failed, with a retry, when the people cannot be read', async () => {
    drivingAFailedRead()
    const { get } = serve()
    const served = get.getMockImplementation()!
    get.mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      if (path === '/users') throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.List.Retry'))
    expect(screen.queryByTestId('People.Table')).not.toBeInTheDocument()
  })
})

describe('People — removing and changing', () => {
  const TEAM_GRANT = aRoleAssignment({
    id: 'ra-qa',
    role: MEMBER,
    user: null,
    team: { id: QA.id, name: QA.name },
    projectId: 'p1',
    projectName: 'Storefront',
  })

  it('AC4: removes a team after naming it, and offers a team no Manager (TP-050, AC10)', async () => {
    const { del } = serve({ initial: [ADA_MANAGES, TEAM_GRANT] })
    renderPeople()

    await openMenu('QA Chapter')
    expect(screen.queryByTestId('People.RowMenu.MakeManager')).not.toBeInTheDocument()
    await userEvent.click(await screen.findByTestId('People.RowMenu.Remove'))
    expect(await screen.findByTestId('People.Remove')).toHaveTextContent(
      'Remove QA Chapter from Storefront?',
    )
    await userEvent.click(screen.getByTestId('People.Remove.Confirm'))

    expect(del).toHaveBeenCalledWith('/role-assignments/ra-qa')
    await waitFor(() => expect(screen.queryByText('QA Chapter')).not.toBeInTheDocument())
  })

  it('keeps the menu’s items off, and its button focused, while a change is saving', async () => {
    const { patch } = serve({ initial: [ADA_MANAGES, onProject('ra-grace', GRACE)] })
    patch.mockImplementation((() => new Promise(() => {})) as never)
    renderPeople()

    await openMenu('Grace')
    await userEvent.click(await screen.findByTestId('People.RowMenu.MakeManager'))

    const trigger = within(await rowOf('Grace')).getByTestId('People.RowMenu')
    await waitFor(() => expect(trigger).toHaveAttribute('aria-busy', 'true'))
    await waitFor(() => expect(trigger).toHaveFocus())
    await userEvent.click(trigger)
    expect(await screen.findByTestId('People.RowMenu.Remove')).toHaveAttribute('aria-disabled', 'true')
  })

  it('AC4: cancelling leaves the person there', async () => {
    const { del } = serve({ initial: [ADA_MANAGES, onProject('ra-grace', GRACE)] })
    renderPeople()

    await openMenu('Grace')
    await userEvent.click(await screen.findByTestId('People.RowMenu.Remove'))
    await userEvent.click(await screen.findByTestId('People.Remove.Cancel'))

    await waitFor(async () =>
      expect(within(await rowOf('Grace')).getByTestId('People.RowMenu')).toHaveFocus(),
    )
    expect(del).not.toHaveBeenCalled()
    expect(await rowOf('Grace')).toBeInTheDocument()
  })

  it('AC4: makes a second Manager a Member again', async () => {
    const { patch } = serve({ initial: [ADA_MANAGES, onProject('ra-grace', GRACE, MANAGER)] })
    renderPeople()

    await openMenu('Grace')
    await userEvent.click(await screen.findByTestId('People.RowMenu.MakeMember'))

    expect(patch.mock.calls[0]?.[1]).toEqual({ roleId: 'r-member' })
    await waitFor(async () => expect(roleOf(await rowOf('Grace'))).toHaveTextContent('Member'))
  })

  it("shows the server's sentence when a caller removes their own right to remove", async () => {
    drivingAFailedWrite()
    const { del } = serve({ initial: [ADA_MANAGES, onProject('ra-grace', GRACE, MANAGER)] })
    del.mockRejectedValue(
      new ApiError(400, 'Invalid.', { assignmentId: ['You cannot revoke your own access.'] }),
    )
    renderPeople()

    await openMenu('Ada')
    await userEvent.click(await screen.findByTestId('People.RowMenu.Remove'))
    await userEvent.click(await screen.findByTestId('People.Remove.Confirm'))

    expect(await screen.findByTestId('People.Table.Row.Error')).toHaveTextContent(
      'You cannot revoke your own access.',
    )
  })
})

describe('AddPeople', () => {
  it('offers nobody who is on the project already, and no deactivated account', async () => {
    serve({ initial: [ADA_MANAGES] })
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    const picker = await screen.findByTestId('AddPeople.Picker')
    await within(picker).findByRole('option', { name: /Grace/ })
    const offered = within(picker).getAllByRole('option').map((option) => option.textContent)
    expect(offered).toEqual([
      'Choose a person or a team',
      'Grace — u-grace@acme.test',
      'Lin — u-lin@acme.test',
      'Olga — u-olga@acme.test',
      'QA Chapter (team)',
    ])
  })

  it('adds a team', async () => {
    const { post } = serve()
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /QA Chapter/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    expect(post.mock.calls[0]?.[1]).toMatchObject({ teamId: 't-qa', userId: null })
  })

  it('says so when there is nobody left to add', async () => {
    serve({ roster: [ADA], teams: [] })
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))

    expect(
      await screen.findByRole('option', { name: 'Everybody is on this project already' }),
    ).toBeInTheDocument()
    expect(screen.getByTestId('AddPeople.Submit')).toBeDisabled()
  })

  it('TP-057: puts a server field error on the picker', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      new ApiError(400, 'Invalid.', { userId: ['Choose a member of this company.'] }),
    )
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /Grace/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Choose a member of this company.')
    expect(screen.getByTestId('AddPeople.Picker')).toHaveAccessibleDescription(
      'Choose a member of this company.',
    )
  })

  it('closes on Cancel, and on Escape', async () => {
    serve()
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await userEvent.click(screen.getByTestId('AddPeople.Cancel'))
    expect(screen.queryByTestId('AddPeople')).not.toBeInTheDocument()

    await userEvent.click(screen.getByTestId('People.AddButton'))
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByTestId('AddPeople')).not.toBeInTheDocument()
    await waitFor(() => expect(screen.getByTestId('People.AddButton')).toHaveFocus())
  })

  it('says when the picker cannot be filled, and offers a retry', async () => {
    drivingAFailedRead()
    const { get } = serve()
    const served = get.getMockImplementation()!
    let down = false
    get.mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      if (down && path === '/users') throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    const client = createTestQueryClient()
    render(
      <TestProviders client={client} userId="u-ada" route="/projects/p1/settings/people">
        <Routes>
          <Route path="/projects/:projectId/settings/people" element={<PeopleSettingsPage />} />
        </Routes>
      </TestProviders>,
    )
    await userEvent.click(await screen.findByTestId('People.AddButton'))
    down = true
    await client.refetchQueries({ queryKey: ['users'] })

    expect(await screen.findByTestId('AddPeople.LoadError')).toBeInTheDocument()
    expect(screen.getByTestId('AddPeople.Picker')).toBeDisabled()

    down = false
    await userEvent.click(screen.getByTestId('AddPeople.Retry'))
    await waitFor(() => expect(screen.queryByTestId('AddPeople.LoadError')).not.toBeInTheDocument())
  })

  it('says it is adding while the write is in flight, and shows a refusal no field owns', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    let fail = (_error: Error) => {}
    post.mockImplementation((() => new Promise((_resolve, reject) => (fail = reject))) as never)
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.AddButton'))
    await pick(await screen.findByTestId('AddPeople.Picker'), /Grace/)
    await userEvent.click(screen.getByTestId('AddPeople.Submit'))

    await waitFor(() => expect(screen.getByTestId('AddPeople.Submit')).toHaveTextContent('Adding…'))
    expect(screen.getByTestId('AddPeople.Submit')).toBeDisabled()

    fail(new ApiError(503, 'down'))
    expect(await screen.findByTestId('AddPeople.Error')).toBeInTheDocument()
  })
})

describe('InvitePerson', () => {
  async function fill(email: string, name: string) {
    await userEvent.click(await screen.findByTestId('People.InviteButton'))
    if (email) await userEvent.type(screen.getByTestId('InvitePerson.Email'), email)
    if (name) await userEvent.type(screen.getByTestId('InvitePerson.Name'), name)
    await userEvent.click(screen.getByTestId('InvitePerson.Submit'))
  }

  it('refuses a malformed address and an empty name before sending', async () => {
    const { post } = serve()
    renderPeople()

    await fill('nina', '')

    expect(await screen.findByText('Enter a valid email address.')).toBeInTheDocument()
    expect(screen.getByText('Enter the name to show for this person.')).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('TP-057: puts each server field error on its field', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      new ApiError(400, 'Invalid.', { email: ['Too long.'], displayName: ['Taken.'] }),
    )
    renderPeople()

    await fill('nina@acme.test', 'Nina')

    await waitFor(() =>
      expect(screen.getByTestId('InvitePerson.Email')).toHaveAccessibleDescription('Too long.'),
    )
    expect(screen.getByTestId('InvitePerson.Name')).toHaveAccessibleDescription('Taken.')
    expect(screen.queryByTestId('InvitePerson.Error')).not.toBeInTheDocument()
  })

  it('shows a refusal no field owns above the form, and keeps what was typed', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(new ApiError(503, 'down'))
    renderPeople()

    await fill('nina@acme.test', 'Nina')

    expect(await screen.findByTestId('InvitePerson.Error')).toBeInTheDocument()
    expect(screen.getByTestId('InvitePerson.Email')).toHaveValue('nina@acme.test')
  })

  it('AC5: names the role when an existing member is answered', async () => {
    const { post } = serve()
    post.mockResolvedValue(
      aProjectInvitation({ role: MANAGER, status: 'ACTIVE', user: ref(ADA) }) as never,
    )
    renderPeople()

    await fill('u-ada@acme.test', 'Ada')

    await waitFor(() =>
      expect(toast).toHaveBeenCalledWith('Ada is on this project as Manager.', { variant: 'success' }),
    )
  })

  it('closes on Cancel, and on Escape', async () => {
    serve()
    renderPeople()

    await userEvent.click(await screen.findByTestId('People.InviteButton'))
    await userEvent.click(screen.getByTestId('InvitePerson.Cancel'))
    expect(screen.queryByTestId('InvitePerson')).not.toBeInTheDocument()

    await userEvent.click(screen.getByTestId('People.InviteButton'))
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByTestId('InvitePerson')).not.toBeInTheDocument()
  })

  it('says it is sending while the write is in flight', async () => {
    const { post } = serve()
    post.mockImplementation((() => new Promise(() => {})) as never)
    renderPeople()

    await fill('nina@acme.test', 'Nina')

    await waitFor(() =>
      expect(screen.getByTestId('InvitePerson.Submit')).toHaveTextContent('Sending…'),
    )
    expect(screen.getByTestId('InvitePerson.Submit')).toBeDisabled()
  })
})
