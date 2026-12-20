import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import * as client from '../api/client'
import type { Attachment } from '../api/types'
import * as download from '../lib/download'
import { anAttachment } from '../test/fixtures'
import { createTestQueryClient } from '../test/queryClient'
import { drivingAFailedRead } from '../test/renderFailures'
import { TestProviders } from '../test/TestProviders'
import { MarkdownText } from './MarkdownText'

const url = (id: string) => `/api/v1/issues/PRJ-1/attachments/${id}/content`

const stored = (id: string, filename: string, contentType: string, sizeBytes = 2048): Attachment =>
  anAttachment({ id, filename, contentType, sizeBytes, url: url(id) })

function show(text: string, attachments: Attachment[] = []) {
  return render(
    <TestProviders client={createTestQueryClient()}>
      <MarkdownText text={text} attachments={attachments} />
    </TestProviders>,
  )
}

function serveBytes() {
  return vi
    .spyOn(client, 'fetchArtifact')
    .mockResolvedValue({ blob: new Blob(['bytes']), filename: null })
}

beforeEach(() => {
  vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:shown')
  vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('Markdown (035 AC7)', () => {
  it('renders headings below the panel’s own, lists, code and tables', () => {
    show(
      [
        '# Steps',
        '## Then',
        '### And',
        '#### Deeper',
        '##### Deeper still',
        '###### Deepest',
        '',
        '- first',
        '- second',
        '',
        '`inline`',
        '',
        '| a | b |',
        '| - | - |',
        '| 1 | 2 |',
      ].join('\n'),
    )

    expect(screen.getByRole('heading', { level: 3, name: 'Steps' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 4, name: 'Then' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 5, name: 'And' })).toBeInTheDocument()
    expect(screen.getAllByRole('heading', { level: 6 })).toHaveLength(3)
    expect(screen.getAllByRole('listitem').map((item) => item.textContent)).toEqual(['first', 'second'])
    expect(screen.getByText('inline')).toBeInTheDocument()
    expect(within(screen.getByRole('table')).getByRole('cell', { name: '2' })).toBeInTheDocument()
  })

  it.each([
    ['[site](https://example.test/a)', 'https://example.test/a'],
    ['[site](http://example.test/a)', 'http://example.test/a'],
    ['[site](mailto:ops@acme.test)', 'mailto:ops@acme.test'],
  ])('links %s with no opener', (text, href) => {
    show(text)

    expect(screen.getByRole('link', { name: 'site' })).toHaveAttribute('href', href)
    expect(screen.getByRole('link', { name: 'site' })).toHaveAttribute('rel', 'noopener noreferrer')
  })

  it.each([
    '[site](javascript:alert(1))',
    '[site](data:text/html,x)',
    '[site](/admin/storage)',
    '[site](//evil.test/x)',
  ])('leaves %s as words', (text) => {
    show(text)

    expect(screen.queryByRole('link')).toBeNull()
    expect(screen.getByText('site')).toBeInTheDocument()
  })

  it('shows typed HTML as text and builds none of it', () => {
    show('<img src=x onerror="alert(1)">\n\n<script>alert(2)</script>')

    expect(screen.getByTestId('Markdown.Text')).toHaveTextContent('<img src=x onerror="alert(1)">')
    expect(screen.getByTestId('Markdown.Text')).toHaveTextContent('<script>alert(2)</script>')
    expect(screen.queryByRole('img')).toBeNull()
  })

  it.each([
    ['![a chart](https://example.test/c.png)', 'a chart'],
    ['![](https://example.test/c.png)', 'https://example.test/c.png'],
  ])('offers an outside picture %s as a link and requests nothing', (text, name) => {
    const read = serveBytes()
    show(text)

    expect(screen.getByRole('link', { name })).toHaveAttribute('href', 'https://example.test/c.png')
    expect(screen.queryByRole('img')).toBeNull()
    expect(read).not.toHaveBeenCalled()
  })

  it('keeps the words of a picture whose address is not allowed', () => {
    show('![proof](javascript:alert(1))')

    expect(screen.getByText('proof')).toBeInTheDocument()
    expect(screen.queryByRole('img')).toBeNull()
  })

  it('puts the link after a picture that was wrapped in one', async () => {
    serveBytes()
    show('[![shot](attachment:at1)](https://example.test/full)', [
      stored('at1', 'shot.png', 'image/png'),
    ])

    expect(await screen.findByRole('img', { name: 'shot' })).toBeInTheDocument()
    const link = screen.getByRole('link', { name: 'https://example.test/full' })
    expect(within(link).queryByRole('button')).toBeNull()
  })
})

describe('stored files (035 AC5)', () => {
  it.each(['image/png', 'image/jpeg', 'image/gif', 'image/webp'])(
    'shows a %s as a picture read with the session, never from the API address',
    async (contentType) => {
      const read = serveBytes()
      show('Before\n![the screen](attachment:at1)\nAfter', [stored('at1', 'shot', contentType)])

      const picture = await screen.findByRole('img', { name: 'the screen' })
      expect(picture).toHaveAttribute('src', 'blob:shown')
      expect(picture).toHaveAttribute('loading', 'lazy')
      expect(read).toHaveBeenCalledWith(url('at1'), expect.anything())
    },
  )

  it('opens a picture at full size', async () => {
    const user = userEvent.setup()
    serveBytes()
    show('![](attachment:at1)', [stored('at1', 'shot.png', 'image/png')])

    await user.click(await screen.findByRole('button', { name: 'Open shot.png full size' }))

    const viewer = screen.getByTestId('Image.FullSize')
    expect(within(viewer).getByRole('img', { name: 'shot.png' })).toHaveAttribute('src', 'blob:shown')
    await user.click(within(viewer).getByTestId('Image.FullSize.Close'))
    expect(screen.queryByTestId('Image.FullSize')).toBeNull()
  })

  it('holds one box for a picture while it loads and after', async () => {
    serveBytes()
    show('![x](attachment:at1)', [stored('at1', 'shot.png', 'image/png')])

    const box = screen.getByLabelText('Loading shot.png').parentElement
    expect(box).toHaveClass('h-60')
    expect((await screen.findByRole('img', { name: 'x' })).closest('.h-60')).toBe(box)
  })

  it('does not read a picture until it is near the screen', async () => {
    let arrive: (entries: { isIntersecting: boolean }[]) => void = () => {}
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        constructor(callback: typeof arrive) {
          arrive = callback
        }
        observe() {}
        disconnect() {}
      },
    )
    const read = serveBytes()
    show('![x](attachment:at1)', [stored('at1', 'shot.png', 'image/png')])

    act(() => arrive([{ isIntersecting: false }]))
    expect(read).not.toHaveBeenCalled()

    act(() => arrive([{ isIntersecting: true }]))
    expect(await screen.findByRole('img', { name: 'x' })).toBeInTheDocument()
  })

  it('says why a picture did not load, keeps its download, and tries again', async () => {
    drivingAFailedRead()
    const user = userEvent.setup()
    const read = vi
      .spyOn(client, 'fetchArtifact')
      .mockRejectedValueOnce(new client.ApiError(404, 'Gone'))
      .mockResolvedValue({ blob: new Blob(['bytes']), filename: null })
    show('![x](attachment:at1)', [stored('at1', 'shot.png', 'image/png')])

    expect(await screen.findByRole('alert')).toHaveTextContent('may have been deleted')
    expect(screen.getByRole('button', { name: 'Download shot.png' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('img', { name: 'x' })).toBeInTheDocument()
    expect(read).toHaveBeenCalledTimes(2)
  })

  it.each(['video/mp4', 'video/webm'])('plays a %s in place once asked', async (contentType) => {
    const user = userEvent.setup()
    const read = serveBytes()
    show('![rec](attachment:at1)', [stored('at1', 'rec', contentType)])

    expect(read).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: 'Play rec' }))

    const player = await screen.findByLabelText('rec')
    expect(player).toHaveAttribute('src', 'blob:shown')
    expect(player).toHaveAttribute('controls')
  })

  it('offers a recording this browser cannot play as a card to download', async () => {
    const user = userEvent.setup()
    serveBytes()
    show('![rec](attachment:at1)', [stored('at1', 'rec.mp4', 'video/mp4')])

    await user.click(screen.getByRole('button', { name: 'Play rec.mp4' }))
    fireEvent.error(await screen.findByLabelText('rec.mp4'))

    expect(screen.getByTestId('Markdown.FileCard')).toHaveTextContent('rec.mp4')
    expect(screen.getByRole('button', { name: 'Download rec.mp4' })).toBeInTheDocument()
    expect(screen.queryByTestId('Markdown.Video')).toBeNull()
  })

  it('can stop a recording that is still arriving', async () => {
    const user = userEvent.setup()
    const signals: AbortSignal[] = []
    vi.spyOn(client, 'fetchArtifact').mockImplementation((_url, options) => {
      signals.push(options?.signal as AbortSignal)
      return new Promise(() => {})
    })
    show('![rec](attachment:at1)', [stored('at1', 'rec.mp4', 'video/mp4')])

    await user.click(screen.getByRole('button', { name: 'Play rec.mp4' }))
    expect(screen.getByRole('status')).toHaveTextContent('Loading rec.mp4')
    await user.click(screen.getByTestId('Markdown.Video.Cancel'))

    expect(await screen.findByRole('button', { name: 'Play rec.mp4' })).toBeInTheDocument()
    expect(signals[0].aborted).toBe(true)
  })

  it('says why a recording did not load and tries again', async () => {
    drivingAFailedRead()
    const user = userEvent.setup()
    vi.spyOn(client, 'fetchArtifact')
      .mockRejectedValueOnce(new client.ApiError(404, 'Gone'))
      .mockResolvedValue({ blob: new Blob(['bytes']), filename: null })
    show('![rec](attachment:at1)', [stored('at1', 'rec.mp4', 'video/mp4')])

    await user.click(screen.getByRole('button', { name: 'Play rec.mp4' }))
    await user.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByLabelText('rec.mp4')).toHaveAttribute('src', 'blob:shown')
  })

  it.each([
    ['rec.mov', 'video/quicktime'],
    ['spec.pdf', 'application/pdf'],
    ['logs.zip', 'application/zip'],
  ])('shows %s as a card with its name, size and a download', async (filename, contentType) => {
    const user = userEvent.setup()
    const read = serveBytes()
    const save = vi.spyOn(download, 'saveBlob').mockImplementation(() => {})
    show(`![f](attachment:at1)`, [stored('at1', filename, contentType)])

    const card = screen.getByTestId('Markdown.FileCard')
    expect(card).toHaveTextContent(filename)
    expect(card).toHaveTextContent('2.0 kB')
    expect(read).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: `Download ${filename}` }))

    await waitFor(() => expect(save).toHaveBeenCalledWith(expect.any(Blob), filename))
  })

  it.each([
    ['page.html', 'text/html'],
    ['x.svg', 'image/svg+xml'],
    ['data.xml', 'application/xml'],
    ['x.svg', 'image/png'],
    ['x.png', 'text/html'],
  ])('only ever saves %s sent as %s (035 AC6)', async (filename, contentType) => {
    const user = userEvent.setup()
    const read = serveBytes()
    const save = vi.spyOn(download, 'saveBlob').mockImplementation(() => {})
    show('![f](attachment:at1)', [stored('at1', filename, contentType)])

    expect(screen.queryByRole('img')).toBeNull()
    expect(screen.queryByRole('link')).toBeNull()
    expect(read).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: `Download ${filename}` }))

    await waitFor(() => expect(save).toHaveBeenCalled())
    expect(URL.createObjectURL).not.toHaveBeenCalled()
  })

  it('can stop a download, and says nothing about it', async () => {
    const user = userEvent.setup()
    vi.spyOn(client, 'fetchArtifact').mockImplementation(
      (_url, options) =>
        new Promise((_resolve, reject) => {
          options?.signal?.addEventListener('abort', () =>
            reject(new DOMException('cancelled', 'AbortError')),
          )
        }),
    )
    show('![f](attachment:at1)', [stored('at1', 'logs.zip', 'application/zip')])

    await user.click(screen.getByRole('button', { name: 'Download logs.zip' }))
    await user.click(screen.getByRole('button', { name: 'Cancel the download of logs.zip' }))

    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Download logs.zip' })).toBeEnabled(),
    )
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('shows a link to a stored file as its card', () => {
    show('See [the log](attachment:at1).', [stored('at1', 'logs.zip', 'application/zip')])

    expect(screen.getByTestId('Markdown.FileCard')).toHaveTextContent('logs.zip')
    expect(screen.queryByRole('link')).toBeNull()
  })

  it.each(['![gone](attachment:nobody)', '[gone](attachment:nobody)'])(
    'says “File removed” for %s, which the owner does not list (035 AC9)',
    (text) => {
      const read = serveBytes()
      show(text, [stored('at1', 'shot.png', 'image/png')])

      expect(screen.getByTestId('Markdown.FileRemoved')).toHaveTextContent('File removed')
      expect(screen.queryByRole('img')).toBeNull()
      expect(read).not.toHaveBeenCalled()
    },
  )

  it('leaves a reference quoted in code as the text it is', () => {
    show('`![x](attachment:at1)`', [stored('at1', 'shot.png', 'image/png')])

    expect(screen.getByText('![x](attachment:at1)')).toBeInTheDocument()
    expect(screen.queryByTestId('Markdown.Image')).toBeNull()
  })

  it('offers what the surface adds on each file', () => {
    render(
      <TestProviders client={createTestQueryClient()}>
        <MarkdownText
          text="![f](attachment:at1)"
          attachments={[stored('at1', 'logs.zip', 'application/zip')]}
          actions={(file) => <button type="button">Keep {file.filename}</button>}
        />
      </TestProviders>,
    )

    expect(screen.getByRole('button', { name: 'Keep logs.zip' })).toBeInTheDocument()
  })
})
