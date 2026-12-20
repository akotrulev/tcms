import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as client from '../../api/client'
import type { Attachment, IssueComment, PermissionKey } from '../../api/types'
import { formatDateTime } from '../../lib/format'
import { dropFiles, holdUploads, pasteFiles } from '../../test/files'
import { aUserRef, anAttachment, anIssueComment } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { CommentFeed } from './CommentFeed'

const AUTHOR = 'user-1'
const OTHER = 'user-2'
const EDITED = '2026-09-02T08:30:00Z'

const file = (id: string, filename: string, contentType = 'image/png'): Attachment =>
  anAttachment({
    id,
    filename,
    contentType,
    url: `/api/v1/issues/PRJ-1/attachments/${id}/content`,
    uploadedBy: aUserRef({ id: AUTHOR, displayName: 'Milo' }),
    commentId: 'c1',
  })

const shot = file('at1', 'shot.png')
const logs = file('at2', 'logs.zip', 'application/zip')

const comment = (overrides: Partial<IssueComment> = {}): IssueComment =>
  anIssueComment({
    id: 'c1',
    body: 'It breaks here',
    author: aUserRef({ id: AUTHOR, displayName: 'Milo' }),
    ...overrides,
  })

interface Server {
  comments: IssueComment[]
  /** From now on a read of the comments never answers, so what shows is what the screen did. */
  holdReads: boolean
}

function show(comments: IssueComment[], { keys = MEMBER_KEYS, userId = AUTHOR } = {}): Server {
  const server: Server = { comments, holdReads: false }
  vi.spyOn(client.api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (path === '/issues/PRJ-1/comments') {
      return server.holdReads ? new Promise(() => {}) : server.comments
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  render(
    <TestProviders client={createTestQueryClient()} userId={userId}>
      <CommentFeed issueKey="PRJ-1" projectId="p1" />
    </TestProviders>,
  )
  return server
}

const items = () => screen.findAllByTestId('Issue.Comments.Item')
const composer = () => screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'Write a comment' })
const postButton = () => screen.getByTestId('Issue.Comments.Post')
const editButton = () => screen.findByRole('button', { name: /^Edit comment by Milo/ })
const deleteButton = () => screen.findByRole('button', { name: /^Delete comment by Milo/ })

async function startEditing(user: ReturnType<typeof userEvent.setup>) {
  await user.click(await editButton())
  return screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'Edit your comment' })
}

beforeEach(() => {
  vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:shown')
  vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
  vi.spyOn(client, 'fetchArtifact').mockResolvedValue({ blob: new Blob(['x']), filename: null })
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('J1: paste into a comment (035 AC1, AC2, AC5, TP-001)', () => {
  it('uploads, posts, and shows the picture where it was put', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    const server = show([])
    const body = 'Steps\n![screen.png](attachment:at1)'
    const post = vi.spyOn(client.api, 'post').mockImplementation((async () => {
      const posted = comment({ body, attachments: [file('at1', 'screen.png')] })
      server.comments = [posted]
      return posted
    }) as never)

    await user.type(composer(), 'Steps')
    await pasteFiles(composer(), [new File(['x'], 'screen.png', { type: 'image/png' })])
    expect(screen.getByTestId('Upload.Placeholder')).toHaveTextContent('screen.png')
    expect(postButton()).toBeDisabled()

    await act(async () => held[0].stored(anAttachment({ id: 'at1', filename: 'screen.png', url: '' })))
    await waitFor(() => expect(postButton()).toBeEnabled())
    await user.click(postButton())

    expect(post).toHaveBeenCalledWith('/issues/PRJ-1/comments', { body }, expect.anything())
    const [posted] = await items()
    expect(await within(posted).findByRole('img', { name: 'screen.png' })).toHaveAttribute('src', 'blob:shown')
    expect(composer()).toHaveValue('')
  })

  it('shows a player for a recording the comment names', async () => {
    show([
      comment({ body: '![run](attachment:at3)', attachments: [file('at3', 'run.mp4', 'video/mp4')] }),
    ])

    expect(await screen.findByRole('button', { name: 'Play run.mp4' })).toBeInTheDocument()
  })

  it('lists under Files what the text does not name (035 AC8)', async () => {
    show([comment({ attachments: [logs] })])

    const files = await screen.findByTestId('Comment.Files')
    expect(files).toHaveTextContent('logs.zip')
  })

  it('takes a picked file and a dropped file in the new comment box (035 AC2, TP-040)', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    show([])

    await user.upload(screen.getByTestId('Comment.Input'), new File(['x'], 'picked.zip'))
    await dropFiles(composer(), [new File(['x'], 'dropped.zip')])

    expect(held.map((upload) => upload.file.name)).toEqual(['picked.zip', 'dropped.zip'])
    expect(held[0].path).toBe('/projects/p1/uploads')
  })

  it('holds Comment while a failed file is in the box, and frees it once removed (TP-041)', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    const held = holdUploads()
    show([])

    await user.type(composer(), 'Words')
    await dropFiles(composer(), [new File(['x'], 'big.zip')])
    await act(async () => held[0].fail(new client.ApiError(507, 'full')))

    expect(await screen.findByRole('alert')).toHaveTextContent('disk is nearly full')
    expect(postButton()).toBeDisabled()
    await user.click(screen.getByTestId('Upload.Remove'))
    expect(postButton()).toBeEnabled()
    expect(composer()).toHaveValue('Words')
  })

  it('keeps the words and says why when the post fails', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    show([])
    vi.spyOn(client.api, 'post').mockRejectedValue(new client.ApiError(500, 'boom'))

    await user.type(composer(), 'Words')
    await user.click(postButton())

    expect(await screen.findByRole('alert')).toHaveTextContent('Try again')
    expect(composer()).toHaveValue('Words')
  })

  it('posts nothing from an empty box', async () => {
    const user = userEvent.setup()
    show([])
    const post = vi.spyOn(client.api, 'post')

    await user.type(composer(), '   ')
    await waitFor(() => expect(postButton()).toBeEnabled())
    await user.click(postButton())

    expect(post).not.toHaveBeenCalled()
  })
})

describe('J3: edit my comment (035 AC10, TP-003)', () => {
  it('saves the change with the dropped file and shows "edited · time"', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    const server = show([comment()])
    const saved = comment({
      body: 'It breaks here, see\n![more.png](attachment:at1)',
      attachments: [file('at1', 'more.png')],
      editedAt: EDITED,
    })
    const patch = vi.spyOn(client.api, 'patch').mockImplementation((async () => {
      server.comments = [saved]
      return saved
    }) as never)

    const text = await startEditing(user)
    expect(text).toHaveFocus()
    expect(text).toHaveValue('It breaks here')
    await user.type(text, ', see')
    await dropFiles(text, [new File(['x'], 'more.png', { type: 'image/png' })])
    expect(screen.getByTestId('Comment.Edit.Save')).toBeDisabled()
    await act(async () => held[0].stored(anAttachment({ id: 'at1', filename: 'more.png', url: '' })))
    await user.click(screen.getByTestId('Comment.Edit.Save'))

    expect(patch).toHaveBeenCalledWith(
      '/issues/PRJ-1/comments/c1',
      { body: saved.body },
      expect.anything(),
    )
    expect(await screen.findByRole('img', { name: 'more.png' })).toBeInTheDocument()
    expect(screen.getByTestId('Comment.Edited')).toHaveTextContent(`edited · ${formatDateTime(EDITED)}`)
    expect(screen.queryByRole('textbox', { name: 'Edit your comment' })).toBeNull()
    expect(await editButton()).toHaveFocus()
  })

  it('takes a picked file in the edit editor (035 AC2, TP-040)', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    show([comment()])

    await startEditing(user)
    await user.upload(screen.getByTestId('Comment.Edit.Input'), new File(['x'], 'picked.zip'))

    expect(held.map((upload) => upload.file.name)).toEqual(['picked.zip'])
  })

  it('marks nothing edited when nothing changed', async () => {
    const user = userEvent.setup()
    show([comment()])
    const patch = vi.spyOn(client.api, 'patch')

    await startEditing(user)
    await user.click(screen.getByTestId('Comment.Edit.Save'))

    expect(patch).not.toHaveBeenCalled()
    expect(screen.queryByTestId('Comment.Edited')).toBeNull()
    expect(await editButton()).toHaveFocus()
  })

  it('cancel keeps what was there', async () => {
    const user = userEvent.setup()
    show([comment()])
    const patch = vi.spyOn(client.api, 'patch')

    await user.type(await startEditing(user), ' changed')
    await user.click(screen.getByTestId('Comment.Edit.Cancel'))

    expect(screen.getByTestId('Markdown.Text')).toHaveTextContent(/^It breaks here$/)
    expect(patch).not.toHaveBeenCalled()
  })

  it('will not save a comment emptied of its words', async () => {
    const user = userEvent.setup()
    show([comment()])

    await user.clear(await startEditing(user))

    expect(screen.getByTestId('Comment.Edit.Save')).toBeDisabled()
  })

  it('keeps the words and says why when the save is refused', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    show([comment()])
    vi.spyOn(client.api, 'patch').mockRejectedValue(
      new client.ApiError(403, 'Only the person who wrote a comment can edit it.'),
    )

    await user.type(await startEditing(user), ' more')
    await user.click(screen.getByTestId('Comment.Edit.Save'))

    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Edit your comment' })).toHaveValue('It breaks here more')
  })
})

describe('J4: remove a comment’s file (035 AC8, AC9, TP-004)', () => {
  const withBoth = comment({ body: '![s](attachment:at1)', attachments: [shot, logs] })

  it.each([
    ['its uploader', { keys: MEMBER_KEYS, userId: AUTHOR }],
    ['a Manager', { keys: MANAGER_KEYS, userId: OTHER }],
  ])('%s removes it after confirming, and the text says "File removed"', async (_who, caller) => {
    const user = userEvent.setup()
    const server = show([withBoth], caller)
    let answer = () => {}
    const del = vi.spyOn(client.api, 'del').mockImplementation(
      (() => new Promise<void>((resolve) => (answer = resolve))) as never,
    )

    await user.click(await screen.findByRole('button', { name: 'Remove shot.png' }))
    await user.click(screen.getByTestId('Comment.Remove.Confirm'))

    // Before the server answers.
    expect(await screen.findByTestId('Markdown.FileRemoved')).toHaveTextContent('File removed')
    expect(del).toHaveBeenCalledWith('/issues/PRJ-1/attachments/at1', expect.anything())
    server.comments = [comment({ body: '![s](attachment:at1)', attachments: [logs] })]
    await act(async () => answer())
    expect(screen.getByTestId('Markdown.FileRemoved')).toBeInTheDocument()
    expect(screen.getByTestId('Comment.Files')).toHaveTextContent('logs.zip')
  })

  it.each([
    ['in the text', 'Remove shot.png', 'Comment.Remove.Confirm'],
    ['under Files', 'Remove logs.zip', 'Comment.Files.Remove.Confirm'],
  ])('keeps the focus on the comment after removing a file %s', async (_where, name, confirm) => {
    const user = userEvent.setup()
    const server = show([withBoth])
    vi.spyOn(client.api, 'del').mockImplementation((async () => {
      server.comments = [comment({ body: '![s](attachment:at1)', attachments: [] })]
    }) as never)

    await user.click(await screen.findByRole('button', { name }))
    await user.click(screen.getByTestId(confirm))

    await waitFor(() => expect(screen.getByTestId('Issue.Comments.Item')).toHaveFocus())
  })

  it('takes a listed file off the list', async () => {
    const user = userEvent.setup()
    const server = show([withBoth])
    vi.spyOn(client.api, 'del').mockImplementation((async () => {
      server.comments = [comment({ body: '![s](attachment:at1)', attachments: [shot] })]
    }) as never)

    await user.click(await screen.findByRole('button', { name: 'Remove logs.zip' }))
    await user.click(screen.getByTestId('Comment.Files.Remove.Confirm'))

    await waitFor(() => expect(screen.queryByTestId('Comment.Files')).toBeNull())
  })

  it('offers another Member no removal', async () => {
    show([withBoth], { userId: OTHER })

    expect(await screen.findByRole('button', { name: 'Download logs.zip' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Remove / })).toBeNull()
  })

  it('puts the file back when the server refuses', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    const server = show([withBoth])
    let refuse = (_error: unknown) => {}
    vi.spyOn(client.api, 'del').mockImplementation(
      (() => new Promise<void>((_resolve, reject) => (refuse = reject))) as never,
    )

    await user.click(await screen.findByRole('button', { name: 'Remove logs.zip' }))
    server.holdReads = true
    await user.click(screen.getByTestId('Comment.Files.Remove.Confirm'))
    await waitFor(() => expect(screen.queryByTestId('Comment.Files')).toBeNull())
    await act(async () => refuse(new client.ApiError(403, 'no')))

    expect(await screen.findByTestId('Comment.Files')).toHaveTextContent('logs.zip')
  })
})

describe('who is offered Edit and Delete (035 AC10, AC11, TP-045)', () => {
  const noContribute: PermissionKey[] = ['project:read', 'issue:write']

  it.each([
    ['the author', MEMBER_KEYS, AUTHOR, true, true],
    ['another Member', MEMBER_KEYS, OTHER, false, false],
    ['a Manager who did not write it', MANAGER_KEYS, OTHER, false, true],
    ['a Manager who wrote it', MANAGER_KEYS, AUTHOR, true, true],
    ['the author without project:contribute', noContribute, AUTHOR, true, false],
  ])('%s', async (_who, keys, userId, edit, del) => {
    show([comment({ attachments: [logs] })], { keys, userId })

    await items()
    await waitFor(() => {
      expect(screen.queryByTestId('Comment.Edit') !== null).toBe(edit)
      expect(screen.queryByTestId('Comment.Delete') !== null).toBe(del)
    })
  })

  it('offers nobody the edit of a comment with no author', async () => {
    show([comment({ author: null, externalAuthor: 'j.arnold@old-vendor.test' })], { keys: MANAGER_KEYS })

    expect(
      await screen.findByRole('button', { name: /^Delete comment by j\.arnold/ }),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('Comment.Edit')).toBeNull()
  })
})

describe('deleting a comment (035 AC11, TP-045)', () => {
  const withFiles = comment({ attachments: [logs] })

  it('asks by name and time, and cancel keeps the comment', async () => {
    const user = userEvent.setup()
    show([withFiles])
    const del = vi.spyOn(client.api, 'del')

    await user.click(await deleteButton())
    const dialog = screen.getByRole('dialog', { name: 'Delete your comment?' })
    expect(dialog).toHaveTextContent(formatDateTime(withFiles.createdAt))
    expect(dialog).toHaveTextContent('Its 1 file will be deleted with it.')
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(del).not.toHaveBeenCalled()
    await waitFor(async () => expect(await deleteButton()).toHaveFocus())
  })

  it('names somebody else’s comment as theirs', async () => {
    const user = userEvent.setup()
    show([comment()], { keys: MANAGER_KEYS, userId: OTHER })

    await user.click(await deleteButton())

    const dialog = screen.getByRole('dialog', { name: 'Delete Milo’s comment?' })
    expect(dialog).not.toHaveTextContent('deleted with it')
  })

  it('removes the row at once and moves the focus to the comments', async () => {
    const user = userEvent.setup()
    const server = show([withFiles])
    const del = vi.spyOn(client.api, 'del').mockImplementation((async () => {
      server.comments = []
    }) as never)

    await user.click(await deleteButton())
    await user.click(screen.getByTestId('Comment.Delete.Confirm'))

    expect(await screen.findByTestId('Issue.Comments.List.Empty')).toBeInTheDocument()
    expect(del).toHaveBeenCalledWith('/issues/PRJ-1/comments/c1', expect.anything())
    await waitFor(() => expect(screen.getByRole('group', { name: 'Posted comments' })).toHaveFocus())
  })

  it('puts the comment back when the server refuses', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    const server = show([withFiles])
    let refuse = (_error: unknown) => {}
    vi.spyOn(client.api, 'del').mockImplementation(
      (() => new Promise<void>((_resolve, reject) => (refuse = reject))) as never,
    )

    await user.click(await deleteButton())
    server.holdReads = true
    await user.click(screen.getByTestId('Comment.Delete.Confirm'))
    await waitFor(() => expect(screen.queryByTestId('Issue.Comments.Item')).toBeNull())
    await act(async () => refuse(new client.ApiError(403, 'no')))

    expect(await items()).toHaveLength(1)
  })

  it('treats a comment somebody else already deleted as gone', async () => {
    const user = userEvent.setup()
    const server = show([withFiles])
    vi.spyOn(client.api, 'del').mockImplementation((async () => {
      throw new client.ApiError(404, 'gone')
    }) as never)

    await user.click(await deleteButton())
    server.holdReads = true
    await user.click(screen.getByTestId('Comment.Delete.Confirm'))

    expect(await screen.findByTestId('Issue.Comments.List.Empty')).toBeInTheDocument()
    expect(screen.queryByTestId('Issue.Comments.Item')).toBeNull()
  })
})
