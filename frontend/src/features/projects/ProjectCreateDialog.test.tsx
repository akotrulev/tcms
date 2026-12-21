import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useNavigate } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ProjectInput, RoleAssignment, User } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { anAssistStatus, aProject, aRole, aRoleAssignment, aUser, aUserRef } from '../../test/fixtures'
import { MANAGER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { PeopleSettingsPage } from '../settings/PeopleSettingsPage'
import { ProjectCreateDialog } from './ProjectCreateDialog'

/** The first-Manager picker of plan 034, and journey J5. */

const ADA = aUser({ id: 'u-ada', displayName: 'Ada', email: 'ada@acme.test' })
const GRACE = aUser({ id: 'u-grace', displayName: 'Grace', email: 'grace@acme.test' })
const GONE = aUser({ id: 'u-gone', displayName: 'Gone', status: 'DEACTIVATED' })
const MANAGER = aRole({ id: 'r-manager', name: 'Manager', permissions: MANAGER_KEYS })

let grants: RoleAssignment[]

function serve(users: User[] = [ADA, GRACE, GONE]) {
  grants = []
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(MANAGER_KEYS, {}, 'p-new')
    if (path === '/clients') return []
    if (path === '/users') return users
    if (path === '/teams') return []
    if (path === '/roles') return [MANAGER]
    if (path === '/role-assignments') return grants
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p-new', name: 'Storefront' })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string, body: unknown) => {
    expect(path).toBe('/projects')
    const chosen = users.find((user) => user.id === (body as ProjectInput).firstManagerId)
    if (chosen) {
      grants = [
        aRoleAssignment({
          role: MANAGER,
          projectId: 'p-new',
          projectName: 'Storefront',
          user: aUserRef({ id: chosen.id, displayName: chosen.displayName }),
        }),
      ]
    }
    return aProject({ id: 'p-new', name: 'Storefront' })
  }) as never)
  return { get, post }
}

function Dialog() {
  const navigate = useNavigate()
  return (
    <ProjectCreateDialog
      open
      onClose={() => {}}
      onCreated={(project) => void navigate(`/projects/${project.id}`)}
    />
  )
}

function renderDialog() {
  return render(
    <TestProviders client={createTestQueryClient()} userId="u-ada" route="/projects">
      <Routes>
        <Route path="/projects" element={<Dialog />} />
        <Route path="/projects/:projectId" element={<PeopleSettingsPage />} />
      </Routes>
    </TestProviders>,
  )
}

async function fillAndCreate() {
  await userEvent.type(screen.getByTestId('Projects.Create.Name'), 'Storefront')
  await userEvent.type(screen.getByTestId('Projects.Create.Key'), 'STORE')
  await userEvent.click(screen.getByTestId('Projects.Create.Submit'))
}

const picker = () => screen.findByTestId('ProjectCreate.FirstManager')

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('New project — the first Manager', () => {
  it('J5 (TP-005, AC8): prefills the caller, and People lists them as Manager', async () => {
    const { post } = serve()
    renderDialog()

    const select = await picker()
    await waitFor(() => expect(select).toHaveValue('u-ada'))
    await fillAndCreate()

    expect(post.mock.calls[0]?.[1]).toMatchObject({ firstManagerId: 'u-ada' })
    const table = await screen.findByTestId('People.Table')
    expect(within(table).getByTestId('People.Table.Row')).toHaveTextContent('Ada')
    expect(within(table).getByTestId('People.Table.Row.Role')).toHaveTextContent('Manager')
  })

  it('J5 (TP-005, AC8): sends somebody else when they are chosen', async () => {
    const { post } = serve()
    renderDialog()

    const select = await picker()
    await within(select).findByRole('option', { name: 'Grace' })
    expect(within(select).queryByRole('option', { name: 'Gone' })).not.toBeInTheDocument()
    await userEvent.selectOptions(select, 'u-grace')
    await fillAndCreate()

    expect(post.mock.calls[0]?.[1]).toMatchObject({ firstManagerId: 'u-grace' })
  })

  it('leaves the field out for a caller who is no member of the company', async () => {
    const { post } = serve([GRACE])
    renderDialog()

    const select = await picker()
    await within(select).findByRole('option', { name: 'Grace' })
    expect(select).toHaveValue('')
    await fillAndCreate()

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0]?.[1]).not.toHaveProperty('firstManagerId')
  })

  it('TP-057: puts the server’s refusal on the picker', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      new ApiError(400, 'Invalid.', { firstManagerId: ['Choose a member of this company.'] }),
    )
    renderDialog()

    const select = await picker()
    await waitFor(() => expect(select).toHaveValue('u-ada'))
    await fillAndCreate()

    await waitFor(() =>
      expect(select).toHaveAccessibleDescription('Choose a member of this company.'),
    )
  })

  it('still creates when the people cannot be read, and says who will manage', async () => {
    drivingAFailedRead()
    const { get, post } = serve()
    const served = get.getMockImplementation()!
    get.mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      if (path === '/users') throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    renderDialog()

    const select = await picker()
    await waitFor(() =>
      expect(select).toHaveAccessibleDescription(/you will be its first Manager/),
    )
    expect(select).toBeDisabled()
    await fillAndCreate()

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0]?.[1]).not.toHaveProperty('firstManagerId')
  })
})
