import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../api/client'
import { aFile, dropFiles, holdUploads, pasteFiles } from '../test/files'
import { anAttachment } from '../test/fixtures'
import { heldPermissions } from '../test/permissions'
import { createTestQueryClient } from '../test/queryClient'
import { drivingAFailedWrite } from '../test/renderFailures'
import { TestProviders } from '../test/TestProviders'
import { MarkdownEditor } from './MarkdownEditor'

const draft = (id: string, filename: string) => anAttachment({ id, filename, url: '' })

/** The editor with what an owner keeps: the text, and whether it may save. */
function Owner({ initial }: { initial: string }) {
  const [value, setValue] = useState(initial)
  const [busy, setBusy] = useState(false)
  return (
    <>
      <MarkdownEditor
        value={value}
        onChange={setValue}
        onBusyChange={setBusy}
        projectId="p1"
        testId="Issue.Description"
        label="Description"
      />
      <button type="button" disabled={busy}>
        Save
      </button>
    </>
  )
}

function open(initial = '') {
  const view = render(
    <TestProviders client={createTestQueryClient()}>
      <Owner initial={initial} />
    </TestProviders>,
  )
  return { ...view, text: screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'Description' }) }
}

const save = () => screen.getByRole('button', { name: 'Save' })

beforeEach(() => {
  vi.spyOn(api, 'get').mockResolvedValue(heldPermissions(['issue:write']) as never)
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('a pasted screenshot (035 AC1, AC2)', () => {
  it('uploads as a draft under the time it was taken and lands at the cursor', async () => {
    const held = holdUploads()
    const { text } = open('beforeafter')
    text.setSelectionRange(6, 6)

    await pasteFiles(text, [aFile('image.png')])

    expect(held).toHaveLength(1)
    expect(held[0].path).toBe('/projects/p1/uploads')
    expect(held[0].file.name).toMatch(/^screenshot-\d{4}-\d{2}-\d{2}-\d{6}\.png$/)
    expect(text.value).toBe(`before\n![Uploading ${held[0].file.name}…](upload:1)\nafter`)

    await act(async () => held[0].stored(draft('at1', 'shot.png')))

    expect(text.value).toBe('before\n![shot.png](attachment:at1)\nafter')
    expect(screen.queryByTestId('Upload.Placeholder')).toBeNull()
  })

  it('shows how far it has got and holds the save until it lands (TP-041)', async () => {
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('diagram.png')])
    act(() => held[0].progress(0.5))

    expect(screen.getByRole('progressbar', { name: 'Uploading diagram.png' })).toHaveAttribute('value', '0.5')
    expect(save()).toBeDisabled()

    await act(async () => held[0].stored(draft('at1', 'diagram.png')))

    expect(save()).toBeEnabled()
  })

  it('leaves the caret with what was typed while the file was on its way', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png')])
    await user.click(text)
    await user.type(text, '{End} seen here')
    await act(async () => held[0].stored(draft('0000-long-identifier', 'a.png')))

    expect(text.value).toBe('![a.png](attachment:0000-long-identifier) seen here')
    expect(text.selectionStart).toBe(text.value.length)
  })

  it('leaves the caret alone when it stands before the placeholder', async () => {
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png')])
    text.setSelectionRange(0, 0)
    await act(async () => held[0].stored(draft('at1', 'a.png')))

    expect(text.selectionStart).toBe(0)
  })

  it('names the file at the end when its placeholder was typed over', async () => {
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png')])
    fireEvent.change(text, { target: { value: 'rewritten' } })
    await act(async () => held[0].stored(draft('at1', 'a.png')))

    expect(text.value).toBe('rewritten\n![a.png](attachment:at1)')
  })

  it('names it alone when everything else was deleted', async () => {
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png')])
    fireEvent.change(text, { target: { value: '' } })
    await act(async () => held[0].stored(draft('at1', 'a.png')))

    expect(text.value).toBe('![a.png](attachment:at1)')
  })

  it('takes pasted words as words', async () => {
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [])

    expect(held).toHaveLength(0)
    expect(screen.queryByTestId('Upload.Placeholder')).toBeNull()
  })
})

describe('dropping and picking (035 AC2, TP-039)', () => {
  it('uploads dropped files and keeps their names', async () => {
    const held = holdUploads()
    const { text } = open('Log:')

    await dropFiles(text, [aFile('logs.zip', 'application/zip'), aFile('rec.mp4', 'video/mp4')])

    expect(held.map((upload) => upload.file.name)).toEqual(['logs.zip', 'rec.mp4'])
    await act(async () => held[1].stored(draft('at2', 'rec.mp4')))
    await act(async () => held[0].stored(draft('at1', 'logs.zip')))
    expect(text.value).toBe('Log:\n![logs.zip](attachment:at1)\n![rec.mp4](attachment:at2)')
  })

  describe('where it lands', () => {
    /** The browser's answer to "which character is under the pointer"; jsdom has none. */
    const pointAt = (offsetNode: Node, offset: number) =>
      Object.defineProperty(document, 'caretPositionFromPoint', {
        configurable: true,
        value: () => ({ offsetNode, offset }),
      })

    afterEach(() => {
      Reflect.deleteProperty(document, 'caretPositionFromPoint')
    })

    it.each([
      ['where it was dropped, not at the cursor', false, 'A \n![spec.pdf](attachment:at1)\nB'],
      ['at the cursor when the point is not in the text', true, 'A B\n![spec.pdf](attachment:at1)'],
    ])('lands %s', async (_where, outside, expected) => {
      const held = holdUploads()
      const { text } = open('A B')
      text.setSelectionRange(3, 3)
      pointAt(outside ? document.body : text, 2)

      await dropFiles(text, [aFile('spec.pdf', 'application/pdf')])
      await act(async () => held[0].stored(draft('at1', 'spec.pdf')))

      expect(text.value).toBe(expected)
    })
  })

  it('claims a drag of files, so the browser does not open them', () => {
    const { text } = open()

    expect(fireEvent.dragOver(text, { dataTransfer: { types: ['Files'] } })).toBe(false)
    expect(fireEvent.dragOver(text, { dataTransfer: { types: ['text/plain'] } })).toBe(true)
  })

  it('leaves dragged words to the textarea', async () => {
    const held = holdUploads()
    const { text } = open()

    await dropFiles(text, [])

    expect(held).toHaveLength(0)
  })

  it('offers no button to somebody who may not write', async () => {
    vi.spyOn(api, 'get').mockResolvedValue(heldPermissions(['project:read']) as never)
    open()

    await waitFor(() =>
      expect(screen.getByTestId('Issue.Description.AttachButton')).toBeDisabled(),
    )
  })

  it('uploads a picked file, after the text already there', async () => {
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open('Seen:')
    const picker = screen.getByTestId('Issue.Description.Input')
    const opened = vi.spyOn(picker, 'click')

    await waitFor(() => expect(screen.getByTestId('Issue.Description.AttachButton')).toBeEnabled())
    await user.click(screen.getByTestId('Issue.Description.AttachButton'))
    await user.upload(picker, aFile('a.png'))
    await waitFor(() => expect(held).toHaveLength(1))
    await act(async () => held[0].stored(draft('at1', 'a.png')))

    expect(opened).toHaveBeenCalled()
    expect(text.value).toBe('Seen:\n![a.png](attachment:at1)')
  })
})

describe('cancel and failure (035 TP-041)', () => {
  it.each([
    ['at the end', 'before', 6],
    ['in the middle of a line', 'beforeafter', 6],
    ['into an empty text', '', 0],
  ])('cancel %s leaves the text as it was', async (_where, initial, at) => {
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open(initial)
    text.setSelectionRange(at, at)

    await pasteFiles(text, [aFile('a.png')])
    await user.click(screen.getByRole('button', { name: 'Cancel a.png' }))

    expect(text.value).toBe(initial)
    expect(held[0].signal.aborted).toBe(true)
    expect(screen.queryByTestId('Upload.Placeholder')).toBeNull()
    expect(save()).toBeEnabled()
  })

  it.each([
    ['first', 'a.png', '![Uploading b.png…](upload:2)'],
    ['second', 'b.png', '![Uploading a.png…](upload:1)'],
  ])('cancelling the %s of two keeps the other’s line', async (_which, name, remaining) => {
    const user = userEvent.setup()
    holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png'), aFile('b.png')])
    await user.click(screen.getByRole('button', { name: `Cancel ${name}` }))

    expect(text.value).toBe(remaining)
  })

  it.each([
    [new ApiError(413, 'Payload Too Large'), 'Files can be up to 100 MB.'],
    [new ApiError(507, 'No room.'), "The server's disk is nearly full — ask your administrator."],
    [new TypeError('offline'), 'Check your connection and try again.'],
  ])('keeps the placeholder and says why: %s (AC4, AC13)', async (error, sentence) => {
    drivingAFailedWrite()
    const held = holdUploads()
    const { text } = open()

    await pasteFiles(text, [aFile('a.png')])
    await act(async () => held[0].fail(error))

    expect(screen.getByRole('alert')).toHaveTextContent(sentence)
    expect(screen.getByRole('button', { name: 'Retry a.png' })).toBeInTheDocument()
    expect(save()).toBeDisabled()
  })

  it('retries into the same place', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open('Log:')

    await dropFiles(text, [aFile('logs.zip', 'application/zip')])
    await act(async () => held[0].fail(new TypeError('offline')))
    await user.click(screen.getByRole('button', { name: 'Retry logs.zip' }))
    await act(async () => held[1].stored(draft('at1', 'logs.zip')))

    expect(text.value).toBe('Log:\n![logs.zip](attachment:at1)')
    expect(save()).toBeEnabled()
  })

  it('remove takes a failed file out of the text', async () => {
    drivingAFailedWrite()
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open('Look')

    await pasteFiles(text, [aFile('a.png')])
    await act(async () => held[0].fail(new ApiError(507, 'No room.')))
    await user.click(screen.getByRole('button', { name: 'Remove a.png' }))

    expect(text.value).toBe('Look')
    expect(save()).toBeEnabled()
  })

  it.each(['Cancel a.png', 'Retry a.png', 'Remove a.png'])(
    'puts the focus back in the text when %s takes its button away',
    async (name) => {
      drivingAFailedWrite()
      const user = userEvent.setup()
      const held = holdUploads()
      const { text } = open()

      await pasteFiles(text, [aFile('a.png')])
      if (!name.startsWith('Cancel')) await act(async () => held[0].fail(new TypeError('offline')))
      await user.click(screen.getByRole('button', { name }))

      expect(text).toHaveFocus()
    },
  )

  it.each([
    [aFile('huge.mov', 'video/quicktime', 104_857_601), 'Files can be up to 100 MB'],
    [aFile('empty.txt', 'text/plain', 0), 'empty.txt is empty'],
  ])('refuses %# before sending it, and writes nothing into the text', async (file, sentence) => {
    const user = userEvent.setup()
    const held = holdUploads()
    const { text } = open('Kept')

    await dropFiles(text, [file])

    expect(held).toHaveLength(0)
    expect(text.value).toBe('Kept')
    expect(screen.getByRole('alert')).toHaveTextContent(sentence)
    expect(screen.queryByTestId('Upload.Retry')).toBeNull()
    await user.click(screen.getByTestId('Upload.Remove'))
    expect(save()).toBeEnabled()
  })

  it('sends a file of exactly 100 MiB (035 AC4)', async () => {
    const held = holdUploads()
    const { text } = open()

    await dropFiles(text, [aFile('exact.bin', 'application/octet-stream', 104_857_600)])

    expect(held).toHaveLength(1)
  })

  it('tells the owner as it is when the file lands, not as it was when the upload began', async () => {
    const held = holdUploads()
    const first = vi.fn()
    const second = vi.fn()
    const editor = (onChange: (value: string) => void) => (
      <TestProviders client={client}>
        <MarkdownEditor
          value=""
          onChange={onChange}
          onBusyChange={() => {}}
          projectId="p1"
          testId="Issue.Description"
          label="Description"
        />
      </TestProviders>
    )
    const client = createTestQueryClient()
    const { rerender } = render(editor(first))

    await dropFiles(screen.getByRole('textbox', { name: 'Description' }), [aFile('a.png')])
    rerender(editor(second))
    first.mockClear()
    await act(async () => held[0].stored(draft('at1', 'a.png')))

    expect(first).not.toHaveBeenCalled()
    expect(second).toHaveBeenLastCalledWith('![a.png](attachment:at1)')
  })

  it('stops what is still uploading when it is closed', async () => {
    const held = holdUploads()
    const { text, unmount } = open()

    await pasteFiles(text, [aFile('a.png')])
    unmount()

    await waitFor(() => expect(held[0].signal.aborted).toBe(true))
  })
})
