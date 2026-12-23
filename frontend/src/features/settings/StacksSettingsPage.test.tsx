import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import type { PermissionKey, ProjectSettings, Stack } from '../../api/types'
import { anAssistStatus, aProject, aStack, projectSettings } from '../../test/fixtures'
import { heldPermissions, MANAGER_KEYS, MEMBER_KEYS } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { StacksSettingsPage } from './StacksSettingsPage'

/**
 * Settings → Stacks (plan 036, S1) — J1, the empty state, and that a Member gets no page.
 *
 * The doubles answer from one mutable list, the way the server's stack list moves, so a write is
 * seen in the redraw rather than asserted only as a call.
 */

let stacks: Stack[]
let settings: ProjectSettings

const open = (version: string, id = 'rel') => ({ id, version, targetDate: null, status: 'OPEN' as const })
const backend = () => aStack({ id: 'st-be', name: 'Backend', position: 0, openRelease: open('2.4.0', 'r-be'), issueCount: 3 })
const frontend = () => aStack({ id: 'st-fe', name: 'Frontend', position: 1, openRelease: open('1.0.0', 'r-fe'), issueCount: 0 })
const mobile = () =>
  aStack({ id: 'st-mo', name: 'Mobile', position: 2, archivedAt: '2026-12-01T00:00:00Z', openRelease: null, issueCount: 0 })

function mockReads(permissions: PermissionKey[] = MANAGER_KEYS) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    if (/^\/projects\/[^/]+\/stacks(\?.*)?$/.test(path)) return stacks
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p1', name: 'Acme Storefront' })
    if (/^\/projects\/[^/]+\/settings$/.test(path)) return settings
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function renderPage() {
  return render(
    <SessionRecoveryContext.Provider value={sessionRecovery}>
      <TestProviders client={createTestQueryClient()} userId="u1" route="/projects/p1/settings/stacks">
        <Routes>
          <Route path="/projects/:projectId/settings/stacks" element={<StacksSettingsPage />} />
        </Routes>
      </TestProviders>
    </SessionRecoveryContext.Provider>,
  )
}

const names = () => screen.getAllByTestId('Stacks.Row.Name').map((node) => node.textContent)

beforeEach(() => {
  vi.restoreAllMocks()
  stacks = [backend(), frontend(), mobile()]
  settings = projectSettings()
})

describe('J1 — set up stacks', () => {
  it('lists the stacks in order with release, count and state, archived ones apart', async () => {
    mockReads()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    expect(names()).toEqual(['Backend', 'Frontend'])
    expect(screen.getAllByTestId('Stacks.Row.Release')[0]).toHaveTextContent('Open release 2.4.0')
    expect(screen.getAllByTestId('Stacks.Row.Count')[0]).toHaveTextContent('3 issues')
    expect(screen.getAllByTestId('Stacks.Row.State')[0]).toHaveTextContent('Active')
    expect(screen.getByTestId('Stacks.ArchivedRow.Name')).toHaveTextContent('Mobile')
  })

  it('adds a stack with its first version, defaulting to 1.0.0', async () => {
    stacks = []
    mockReads()
    const post = vi.spyOn(api, 'post').mockImplementation((async (_path: string, body: { name: string; firstVersion: string }) => {
      const made = aStack({ id: 'st-new', name: body.name, position: stacks.length, openRelease: open(body.firstVersion) })
      stacks = [...stacks, made]
      return made
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    expect(screen.getByTestId('Stacks.Add.Version')).toHaveValue('1.0.0')
    await user.type(screen.getByTestId('Stacks.Add.Name'), 'Backend')
    await user.clear(screen.getByTestId('Stacks.Add.Version'))
    await user.type(screen.getByTestId('Stacks.Add.Version'), '2.4.0')
    await user.click(screen.getByTestId('Stacks.Add.Save'))

    expect(post).toHaveBeenCalledWith(
      '/projects/p1/stacks',
      { name: 'Backend', firstVersion: '2.4.0' },
      expect.anything(),
    )
    expect(await screen.findByTestId('Stacks.Row.Name')).toHaveTextContent('Backend')
    expect(screen.queryByTestId('Stacks.Add.Save')).toBeNull()
  })

  it('sends a null first version when the field is cleared, leaving the default to the server', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(aStack() as never)
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    await user.type(screen.getByTestId('Stacks.Add.Name'), 'Docs')
    await user.clear(screen.getByTestId('Stacks.Add.Version'))
    await user.click(screen.getByTestId('Stacks.Add.Save'))

    expect(post).toHaveBeenCalledWith(
      '/projects/p1/stacks',
      { name: 'Docs', firstVersion: null },
      expect.anything(),
    )
  })

  it('asks for a name before sending anything', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post')
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    await user.click(screen.getByTestId('Stacks.Add.Save'))

    expect(await screen.findByText('Give the stack a name.')).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('shows the server’s sentence when the name is taken, and keeps the dialog open', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(409, 'A stack named "backend" already exists.', null, null, null, null, null, null, null, 'stack-name-taken'),
    )
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    await user.type(screen.getByTestId('Stacks.Add.Name'), 'backend')
    await user.click(screen.getByTestId('Stacks.Add.Save'))

    expect(await screen.findByTestId('Stacks.Add.Error')).toHaveTextContent(
      'A stack named "backend" already exists.',
    )
  })

  it('moves Frontend above Backend with the up button and saves the whole order', async () => {
    mockReads()
    const put = vi.spyOn(api, 'put').mockImplementation((async (_path: string, body: { stackIds: string[] }) => {
      stacks = body.stackIds.flatMap((id) => stacks.find((stack) => stack.id === id) ?? [])
        .concat(stacks.filter((stack) => !body.stackIds.includes(stack.id)))
      return stacks
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    await user.click(screen.getAllByTestId('Stacks.Row.Up')[1])

    expect(put).toHaveBeenCalledWith(
      '/projects/p1/stacks/order',
      { stackIds: ['st-fe', 'st-be'] },
      expect.anything(),
    )
    await waitFor(() => expect(names()).toEqual(['Frontend', 'Backend']))
  })

  it('moves a stack down with the down button, and offers neither end a move off the list', async () => {
    mockReads()
    const put = vi.spyOn(api, 'put').mockResolvedValue([] as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    expect(screen.getAllByTestId('Stacks.Row.Up')[0]).toBeDisabled()
    expect(screen.getAllByTestId('Stacks.Row.Down')[1]).toBeDisabled()
    await user.click(screen.getAllByTestId('Stacks.Row.Down')[0])

    expect(put).toHaveBeenCalledWith(
      '/projects/p1/stacks/order',
      { stackIds: ['st-fe', 'st-be'] },
      expect.anything(),
    )
  })

  it('rolls the order back and says why when the order is refused', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'put').mockRejectedValue(
      new ApiError(409, 'The order must name every active stack.', null, null, null, null, null, null, null, 'stack-order-incomplete'),
    )
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    await user.click(screen.getAllByTestId('Stacks.Row.Up')[1])

    expect(await screen.findByTestId('Stacks.Reorder.Error')).toHaveTextContent(
      'The order must name every active stack.',
    )
    await waitFor(() => expect(names()).toEqual(['Backend', 'Frontend']))
  })

  it('has a drag handle labelled with the stack for pointer users', async () => {
    mockReads()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    expect(screen.getByRole('button', { name: 'Drag Backend' })).toBeInTheDocument()
  })
})

describe('rename, archive, unarchive and delete', () => {
  async function openMenu(user: ReturnType<typeof userEvent.setup>, row: number) {
    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    await user.click(screen.getAllByTestId('Stacks.Row.Menu')[row])
  }

  it('warns that CI results naming the old name stop matching, then renames', async () => {
    mockReads()
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(aStack() as never)
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 0)
    await user.click(await screen.findByTestId('Stacks.Row.Rename'))

    expect(screen.getByTestId('Stacks.Rename.Warning')).toHaveTextContent(
      'CI results that name Backend stop matching this stack until your CI is changed',
    )
    await user.clear(screen.getByTestId('Stacks.Rename.Name'))
    await user.type(screen.getByTestId('Stacks.Rename.Name'), 'Server')
    await user.click(screen.getByTestId('Stacks.Rename.Save'))

    expect(patch).toHaveBeenCalledWith('/stacks/st-be', { name: 'Server' }, expect.anything())
  })

  it('refuses an empty rename before sending', async () => {
    mockReads()
    const patch = vi.spyOn(api, 'patch')
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 0)
    await user.click(await screen.findByTestId('Stacks.Row.Rename'))
    await user.clear(screen.getByTestId('Stacks.Rename.Name'))
    await user.click(screen.getByTestId('Stacks.Rename.Save'))

    expect(await screen.findByText('Give the stack a name.')).toBeInTheDocument()
    expect(patch).not.toHaveBeenCalled()
  })

  it('shows a refused rename as the server’s sentence', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'patch').mockRejectedValue(
      new ApiError(409, 'A stack named "Frontend" already exists.', null, null, null, null, null, null, null, 'stack-name-taken'),
    )
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 0)
    await user.click(await screen.findByTestId('Stacks.Row.Rename'))
    await user.clear(screen.getByTestId('Stacks.Rename.Name'))
    await user.type(screen.getByTestId('Stacks.Rename.Name'), 'Frontend')
    await user.click(screen.getByTestId('Stacks.Rename.Save'))

    expect(await screen.findByTestId('Stacks.Rename.Error')).toHaveTextContent('already exists')
  })

  it('archives after naming the stack, and a stack in use shows the refusal inline', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(409, 'Backend 2.4.0 holds 3 issues.', null, null, null, null, null, null, null, 'stack-in-use'),
    )
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 0)
    await user.click(await screen.findByTestId('Stacks.Row.Archive'))
    expect(screen.getByRole('heading', { name: 'Archive Backend?' })).toBeInTheDocument()
    await user.click(screen.getByTestId('Stacks.Archive.Confirm'))

    expect(await screen.findByTestId('Stacks.Archive.Error')).toHaveTextContent('holds 3 issues')
  })

  it('archives an empty stack and moves it to the archived list', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      stacks = [backend(), { ...frontend(), archivedAt: '2026-12-20T00:00:00Z', openRelease: null }, mobile()]
      return stacks[1]
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 1)
    await user.click(await screen.findByTestId('Stacks.Row.Archive'))
    await user.click(screen.getByTestId('Stacks.Archive.Confirm'))

    expect(post).toHaveBeenCalledWith('/stacks/st-fe/archive', {}, expect.anything())
    await waitFor(() => expect(screen.getAllByTestId('Stacks.ArchivedRow')).toHaveLength(2))
    expect(names()).toEqual(['Backend'])
  })

  it('unarchives from the archived list', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      stacks = [backend(), frontend(), { ...mobile(), archivedAt: null, openRelease: open('1.1.0') }]
      return stacks[2]
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.ArchivedRow.Unarchive'))

    expect(post).toHaveBeenCalledWith('/stacks/st-mo/unarchive', {}, expect.anything())
    await waitFor(() => expect(names()).toEqual(['Backend', 'Frontend', 'Mobile']))
  })

  it('shows a refused unarchive inline', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(409, 'No version is free.', null, null, null, null, null, null, null, 'release-version-taken'),
    )
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.ArchivedRow.Unarchive'))

    expect(await screen.findByTestId('Stacks.ArchivedRow.Error')).toHaveTextContent('No version is free.')
  })

  it('offers Delete only for a stack no issue is on', async () => {
    mockReads()
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 0)
    await screen.findByTestId('Stacks.Row.Rename')
    expect(screen.queryByTestId('Stacks.Row.Delete')).toBeNull()
  })

  it('deletes an empty stack after naming it', async () => {
    mockReads()
    const del = vi.spyOn(api, 'del').mockImplementation((async () => {
      stacks = [backend(), mobile()]
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 1)
    await user.click(await screen.findByTestId('Stacks.Row.Delete'))
    expect(screen.getByRole('heading', { name: 'Delete Frontend?' })).toBeInTheDocument()
    await user.click(screen.getByTestId('Stacks.Delete.Confirm'))

    expect(del).toHaveBeenCalledWith('/stacks/st-fe', expect.anything())
    await waitFor(() => expect(names()).toEqual(['Backend']))
  })

  it('shows stack-has-history as the dialog’s sentence', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'del').mockRejectedValue(
      new ApiError(409, 'Issues have carried Frontend. Archive it instead.', null, null, null, null, null, null, null, 'stack-has-history'),
    )
    const user = userEvent.setup()
    renderPage()

    await openMenu(user, 1)
    await user.click(await screen.findByTestId('Stacks.Row.Delete'))
    await user.click(screen.getByTestId('Stacks.Delete.Confirm'))

    expect(await screen.findByTestId('Stacks.Delete.Error')).toHaveTextContent('Archive it instead.')
  })

  it('deletes an archived stack from its own row', async () => {
    mockReads()
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.ArchivedRow.Delete'))
    await user.click(screen.getByTestId('Stacks.Delete.Confirm'))

    expect(del).toHaveBeenCalledWith('/stacks/st-mo', expect.anything())
  })
})

describe('the states around the list', () => {
  it('says there are no stacks and offers the first one', async () => {
    stacks = []
    mockReads()
    renderPage()

    const empty = await screen.findByTestId('Stacks.Empty')
    expect(empty).toHaveTextContent('No stacks yet')
    expect(within(empty).getByRole('button', { name: 'Add one' })).toBeInTheDocument()
  })

  it('says when every stack is archived', async () => {
    stacks = [mobile()]
    mockReads()
    renderPage()

    expect(await screen.findByTestId('Stacks.NoneActive')).toBeInTheDocument()
    expect(screen.getByTestId('Stacks.ArchivedRow')).toBeInTheDocument()
  })

  it('shows a Member no page: a sentence naming who can, no list and no read', async () => {
    const get = mockReads(MEMBER_KEYS)
    renderPage()

    expect(await screen.findByTestId('Stacks.Refused')).toHaveTextContent('Only a Manager can change the stacks')
    expect(screen.queryByTestId('Stacks.Add')).toBeNull()
    expect(screen.queryByTestId('Stacks.Row')).toBeNull()
    expect(get.mock.calls.map(([path]) => path).some((path) => String(path).includes('/stacks'))).toBe(false)
  })

  it('holds the refusal back while the permission answer is pending', async () => {
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)
    renderPage()

    await screen.findByTestId('Stacks.Header')
    expect(screen.queryByTestId('Stacks.Refused')).toBeNull()
  })

  it('shows a failed read as a failure, not as an empty list', async () => {
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      if (path.startsWith('/me/permissions')) return heldPermissions(MANAGER_KEYS)
      if (/\/stacks/.test(path)) throw new ApiError(500, 'boom')
      if (/\/settings$/.test(path)) return projectSettings()
      return aProject({ id: 'p1' })
    }) as never)
    drivingAFailedRead()
    renderPage()

    expect(await screen.findByTestId('Stacks.Region.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('Stacks.Empty')).toBeNull()
  })
})

describe('closing a dialog without saving', () => {
  it.each([
    ['Add', 'Stacks.Add', 'Stacks.Add.Cancel'],
    ['Rename', 'Stacks.Row.Rename', 'Stacks.Rename.Cancel'],
    ['Archive', 'Stacks.Row.Archive', 'Stacks.Archive.Cancel'],
    ['Delete', 'Stacks.Row.Delete', 'Stacks.Delete.Cancel'],
  ] as const)('%s closes on Cancel and sends nothing', async (_name, opener, cancel) => {
    mockReads()
    const post = vi.spyOn(api, 'post')
    const patch = vi.spyOn(api, 'patch')
    const del = vi.spyOn(api, 'del')
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getAllByTestId('Stacks.Row')).toHaveLength(2))
    if (opener === 'Stacks.Add') await user.click(screen.getByTestId(opener))
    else {
      // Frontend has no issues, so it is the row that offers all three menu items.
      await user.click(screen.getAllByTestId('Stacks.Row.Menu')[1])
      await user.click(await screen.findByTestId(opener))
    }
    await user.click(await screen.findByTestId(cancel))

    await waitFor(() => expect(screen.queryByTestId(cancel)).toBeNull())
    expect(post).not.toHaveBeenCalled()
    expect(patch).not.toHaveBeenCalled()
    expect(del).not.toHaveBeenCalled()
  })

  it('closes a dialog on Escape', async () => {
    mockReads()
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    await user.keyboard('{Escape}')

    await waitFor(() => expect(screen.queryByTestId('Stacks.Add.Save')).toBeNull())
  })

  it('falls back to the shared words when an add fails for a reason that is not a refusal', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(500, 'internal detail'))
    const user = userEvent.setup()
    renderPage()

    await user.click(await screen.findByTestId('Stacks.Add'))
    await user.type(screen.getByTestId('Stacks.Add.Name'), 'Docs')
    await user.click(screen.getByTestId('Stacks.Add.Save'))

    const error = await screen.findByTestId('Stacks.Add.Error')
    expect(error).not.toHaveTextContent('internal detail')
  })
})

describe('the large-area limit (041, S4)', () => {
  const input = () => screen.findByTestId('Stacks.AreaLimitInput')
  const never = () => screen.getByTestId('Stacks.NeverSplitCheckbox')
  const save = () => screen.getByTestId('Stacks.AreaLimitSave')

  /** A `PUT` that moves the stored settings the way the server's would. */
  const storing = () =>
    vi.spyOn(api, 'put').mockImplementation((async (_path: string, body: Partial<ProjectSettings>) => {
      settings = { ...settings, ...body }
      return settings
    }) as never)

  it('saves a new limit with the rest of the settings as they stand', async () => {
    settings = projectSettings({ requiredPeerReviews: 2, trackTime: false })
    mockReads()
    const put = storing()
    const user = userEvent.setup()
    renderPage()

    expect(await input()).toHaveValue(9)
    expect(save()).toBeDisabled()
    await user.clear(await input())
    await user.type(await input(), '12')
    await user.click(save())

    await waitFor(() => expect(save()).toBeDisabled())
    expect(await input()).toHaveValue(12)
    expect(put).toHaveBeenCalledWith(
      '/projects/p1/settings',
      expect.objectContaining({ releaseAreaLimit: 12, requiredPeerReviews: 2, trackTime: false }),
    )
  })

  it('sends null for Never split, with the number greyed out', async () => {
    mockReads()
    const put = storing()
    const user = userEvent.setup()
    renderPage()

    await input()
    await user.click(never())

    expect(await input()).toBeDisabled()
    await user.click(save())
    await waitFor(() => expect(put).toHaveBeenCalled())
    expect(put.mock.calls[0][1]).toMatchObject({ releaseAreaLimit: null })
  })

  it('starts a project that never splits from 9 when it is unticked', async () => {
    settings = projectSettings({ releaseAreaLimit: null })
    mockReads()
    const user = userEvent.setup()
    renderPage()

    await input()
    expect(never()).toBeChecked()
    await user.click(never())

    expect(await input()).toHaveValue(9)
    expect(save()).toBeEnabled()
  })

  it.each(['0', '101', '1.5', ''])('refuses %j before sending it', async (typed) => {
    mockReads()
    const put = storing()
    const user = userEvent.setup()
    renderPage()

    await user.clear(await input())
    if (typed !== '') await user.type(await input(), typed)

    expect(await input()).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByRole('alert')).toHaveTextContent('from 1 to 100')
    expect(save()).toBeDisabled()
    expect(put).not.toHaveBeenCalled()
  })

  it('keeps what was typed and says why when the save is refused', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'put').mockRejectedValue(new ApiError(422, 'The project is archived.'))
    const user = userEvent.setup()
    renderPage()

    await user.clear(await input())
    await user.type(await input(), '5')
    await user.click(save())

    expect(await screen.findByTestId('Stacks.AreaLimit.Error')).toHaveTextContent('The project is archived.')
    expect(await input()).toHaveValue(5)
  })
})

describe('the test procedure (044, S3)', () => {
  const editor = (name: string) => screen.findByRole('textbox', { name: `Test procedure for ${name}` })
  const save = (name: string) =>
    screen.getByRole('button', { name: `Save the test procedure for ${name}` })

  it('gives each active stack its own editor, and the default while it has none', async () => {
    stacks = [aStack({ ...backend(), testProcedure: 'Run `make check`.' }), frontend(), mobile()]
    mockReads()
    renderPage()

    expect(await editor('Backend')).toHaveValue('Run `make check`.')
    expect(await editor('Frontend')).toHaveValue('')
    expect(screen.queryByRole('textbox', { name: 'Test procedure for Mobile' })).not.toBeInTheDocument()
    expect(screen.getByTestId('StackSettings.DefaultProcedure')).toHaveTextContent(
      'Finish: evidence-only issues, assumptions with the tester\'s answers, deviations, what stays changed.',
    )
    expect(save('Backend')).toBeDisabled()
  })

  it('saves a blanked procedure as none', async () => {
    stacks = [aStack({ ...backend(), testProcedure: 'Run `make check`.' })]
    mockReads()
    const patch = vi.spyOn(api, 'patch').mockImplementation((async () => {
      stacks = [backend()]
      return stacks[0]
    }) as never)
    const user = userEvent.setup()
    renderPage()

    await user.clear(await editor('Backend'))
    await user.click(save('Backend'))

    await waitFor(() =>
      expect(screen.getByTestId('StackSettings.DefaultProcedure')).toBeInTheDocument(),
    )
    expect(patch).toHaveBeenCalledWith(
      '/stacks/st-be',
      { name: 'Backend', testProcedure: null },
      expect.anything(),
    )
  })

  it('keeps what was typed and says why when the save is refused', async () => {
    drivingAFailedWrite()
    stacks = [backend()]
    mockReads()
    vi.spyOn(api, 'patch').mockRejectedValue(new ApiError(403, 'Only a person may set this.') as never)
    const user = userEvent.setup()
    renderPage()

    await user.type(await editor('Backend'), 'Follow the wiki.')
    await user.click(save('Backend'))

    expect(await screen.findByTestId('StackSettings.ProcedureError')).toHaveTextContent(/.+/)
    expect(await editor('Backend')).toHaveValue('Follow the wiki.')
  })
})
