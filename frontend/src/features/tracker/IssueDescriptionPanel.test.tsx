import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as client from '../../api/client'
import { useIssue } from '../../api/queries'
import type { Attachment, Issue, PermissionKey } from '../../api/types'
import { holdUploads, pasteFiles } from '../../test/files'
import { aUserRef, anAttachment, anIssue } from '../../test/fixtures'
import { heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { IssueDescriptionPanel } from './IssueDescriptionPanel'

const MEMBER: PermissionKey[] = ['project:read', 'issue:write', 'project:contribute']
const MANAGER: PermissionKey[] = [...MEMBER, 'project:settings']

const file = (id: string, filename: string, overrides: Partial<Attachment> = {}): Attachment =>
  anAttachment({
    id,
    filename,
    contentType: filename.endsWith('.png') ? 'image/png' : 'application/zip',
    url: `/api/v1/issues/PRJ-1/attachments/${id}/content`,
    uploadedBy: aUserRef({ id: 'user-1', displayName: 'Milo' }),
    ...overrides,
  })

const shot = file('at1', 'shot.png')
const logs = file('at2', 'logs.zip')

/** The issue as the screen holds it: read through the cache, so a save or a removal shows. */
function Loaded() {
  const issue = useIssue('PRJ-1')
  return issue.data ? (
    <IssueDescriptionPanel issue={issue.data} testId="Task.Description" empty="No description." />
  ) : null
}

function show(issue: Issue, { keys = MEMBER, userId = 'user-1' } = {}) {
  let held = issue
  vi.spyOn(client.api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (path === '/issues/PRJ-1') return held
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  render(
    <TestProviders client={createTestQueryClient()} userId={userId}>
      <Loaded />
    </TestProviders>,
  )
  return {
    /** What the server holds from now on. */
    becomes: (next: Issue) => {
      held = next
    },
  }
}

const editButton = () => screen.findByRole('button', { name: 'Edit description' })

async function startEditing(user: ReturnType<typeof userEvent.setup>) {
  await waitFor(async () => expect(await editButton()).toBeEnabled())
  await user.click(await editButton())
  return screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'Description' })
}

beforeEach(() => {
  vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:shown')
  vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
  vi.spyOn(client, 'fetchArtifact').mockResolvedValue({ blob: new Blob(['x']), filename: null })
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('reading a description', () => {
  it('shows the picture where the text names it (035 AC1)', async () => {
    show(anIssue({ description: 'Before\n![the screen](attachment:at1)', attachments: [shot] }))

    expect(await screen.findByRole('img', { name: 'the screen' })).toHaveAttribute('src', 'blob:shown')
    expect(screen.queryByTestId('Issue.Files')).toBeNull()
  })

  it('lists under Files what the text does not name, and not a comment’s files (035 AC8)', async () => {
    const commented = file('at3', 'comment.zip', { commentId: 'c1' })
    show(anIssue({ description: 'Words only', attachments: [logs, commented] }))

    const files = await screen.findByTestId('Issue.Files')
    expect(files).toHaveTextContent('logs.zip')
    expect(files).not.toHaveTextContent('comment.zip')
  })

  it('says so when there is nothing written', async () => {
    show(anIssue({ description: null }))

    expect(await screen.findByTestId('Task.Description.Empty')).toHaveTextContent('No description.')
  })

  it('offers no editing to somebody who may not write', async () => {
    show(anIssue({ description: 'Words' }), { keys: ['project:read'] })

    await waitFor(async () => expect(await editButton()).toBeDisabled())
  })
})

describe('editing a description (035 AC1, AC2)', () => {
  it('saves the pasted screenshot where it was pasted, and shows it', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    const saved = anIssue({
      description: 'Steps\n![screen.png](attachment:at1)',
      attachments: [file('at1', 'screen.png')],
    })
    const view = show(anIssue({ description: 'Steps' }))
    const patch = vi.spyOn(client.api, 'patch').mockImplementation((async () => {
      view.becomes(saved)
      return saved
    }) as never)

    const text = await startEditing(user)
    expect(text).toHaveFocus()
    await pasteFiles(text, [new File(['x'], 'screen.png', { type: 'image/png' })])
    expect(screen.getByTestId('Issue.Description.Save')).toBeDisabled()
    await act(async () => held[0].stored(anAttachment({ id: 'at1', filename: 'screen.png', url: '' })))
    await user.click(screen.getByTestId('Issue.Description.Save'))

    expect(patch).toHaveBeenCalledWith(
      '/issues/PRJ-1',
      { description: 'Steps\n![screen.png](attachment:at1)' },
      expect.anything(),
    )
    expect(await screen.findByRole('img', { name: 'screen.png' })).toBeInTheDocument()
    expect(await editButton()).toHaveFocus()
  })

  it('cancel keeps what was there', async () => {
    const user = userEvent.setup()
    show(anIssue({ description: 'Kept' }))
    const patch = vi.spyOn(client.api, 'patch')

    await user.type(await startEditing(user), ' changed')
    await user.click(screen.getByTestId('Issue.Description.Cancel'))

    expect(screen.getByTestId('Markdown.Text')).toHaveTextContent(/^Kept$/)
    expect(patch).not.toHaveBeenCalled()
  })

  it('starts an empty description from an empty text', async () => {
    const user = userEvent.setup()
    show(anIssue({ description: null }))

    expect(await startEditing(user)).toHaveValue('')
  })

  it('keeps the words and says why when the save fails', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    show(anIssue({ description: 'Kept' }))
    vi.spyOn(client.api, 'patch').mockRejectedValue(new client.ApiError(500, 'boom'))

    await user.type(await startEditing(user), ' more')
    await user.click(screen.getByTestId('Issue.Description.Save'))

    expect(await screen.findByTestId('Issue.Description.Failed')).toHaveTextContent('Try again')
    expect(screen.getByRole('textbox', { name: 'Description' })).toHaveValue('Kept more')
  })
})

describe('removing a file (035 AC8, AC9)', () => {
  const withBoth = anIssue({ description: '![s](attachment:at1)', attachments: [shot, logs] })

  it.each([
    ['its uploader', { keys: MEMBER, userId: 'user-1' }],
    ['a Manager', { keys: MANAGER, userId: 'user-2' }],
  ])('is offered to %s, in the text and under Files', async (_who, caller) => {
    show(withBoth, caller)

    expect(await screen.findByRole('button', { name: 'Remove shot.png' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Remove logs.zip' })).toBeInTheDocument()
  })

  it.each([
    ['another Member', { keys: MEMBER, userId: 'user-2' }],
    ['the uploader without project:contribute', { keys: ['project:read'] as PermissionKey[], userId: 'user-1' }],
  ])('is not offered to %s, who can still download', async (_who, caller) => {
    show(withBoth, caller)

    expect(await screen.findByRole('button', { name: 'Download logs.zip' })).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Remove logs.zip' })).toBeNull())
    expect(screen.queryByRole('button', { name: 'Remove shot.png' })).toBeNull()
  })

  it.each([
    ['in the text', 'Remove shot.png', 'Issue.Description.Remove.Confirm'],
    ['under Files', 'Remove logs.zip', 'Issue.Files.Remove.Confirm'],
  ])('keeps the focus on the description after removing a file %s', async (_where, name, confirm) => {
    const user = userEvent.setup()
    const view = show(withBoth)
    vi.spyOn(client.api, 'del').mockImplementation((async () => {
      view.becomes(anIssue({ description: '![s](attachment:at1)', attachments: [] }))
    }) as never)

    await user.click(await screen.findByRole('button', { name }))
    await user.click(screen.getByTestId(confirm))

    await waitFor(() => expect(screen.getByRole('group', { name: 'Description' })).toHaveFocus())
  })

  it('asks by name, and nothing is removed on cancel', async () => {
    const user = userEvent.setup()
    show(withBoth)
    const del = vi.spyOn(client.api, 'del')

    await user.click(await screen.findByRole('button', { name: 'Remove logs.zip' }))
    const dialog = screen.getByRole('dialog', { name: 'Remove logs.zip?' })
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    expect(del).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: 'Remove logs.zip' })).toHaveFocus()
  })

  it('shows “File removed” at once where a removed picture stood', async () => {
    const user = userEvent.setup()
    const view = show(withBoth)
    const del = vi.spyOn(client.api, 'del').mockImplementation((async () => {
      view.becomes({ ...withBoth, attachments: [logs] })
    }) as never)

    await user.click(await screen.findByRole('button', { name: 'Remove shot.png' }))
    await user.click(screen.getByTestId('Issue.Description.Remove.Confirm'))

    expect(await screen.findByTestId('Markdown.FileRemoved')).toBeInTheDocument()
    expect(screen.queryByRole('img')).toBeNull()
    expect(del).toHaveBeenCalledWith('/issues/PRJ-1/attachments/at1', expect.anything())
  })

  it('puts the file back when the removal is refused', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    show(withBoth)
    let refuse: () => void = () => {}
    vi.spyOn(client.api, 'del').mockImplementation(
      (() =>
        new Promise((_resolve, reject) => {
          refuse = () => reject(new client.ApiError(403, 'no'))
        })) as never,
    )

    await user.click(await screen.findByRole('button', { name: 'Remove logs.zip' }))
    await user.click(screen.getByTestId('Issue.Files.Remove.Confirm'))
    await waitFor(() => expect(screen.queryByTestId('Issue.Files')).toBeNull())
    await act(async () => refuse())

    expect(await screen.findByRole('button', { name: 'Download logs.zip' })).toBeInTheDocument()
  })
})
