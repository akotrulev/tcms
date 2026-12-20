import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { accessToken } from '../auth/accessToken'
import { uploadFailureSentence } from '../lib/describeError'
import { ApiError, TimeoutError, api, fetchArtifact } from './client'

/**
 * The upload that reports progress (035 FE1) is sent by `XMLHttpRequest`, which neither a `fetch`
 * double nor the contract check over one can see. The contract half is held at `api.upload`; this
 * holds the transport: the credential, the multipart boundary, cancel, the budget and the same
 * problem parsing `fetch` gets.
 */
class FakeXhr {
  static sent: FakeXhr
  upload: { onprogress: ((event: ProgressEvent) => void) | null } = { onprogress: null }
  onload: (() => void) | null = null
  onerror: (() => void) | null = null
  onabort: (() => void) | null = null
  status = 0
  statusText = ''
  responseText = ''
  method = ''
  url = ''
  body: unknown = null
  aborted = false
  headers: Record<string, string> = {}
  replyHeaders: Record<string, string> = {}

  constructor() {
    FakeXhr.sent = this
  }

  open(method: string, url: string) {
    this.method = method
    this.url = url
  }

  setRequestHeader(name: string, value: string) {
    this.headers[name] = value
  }

  getResponseHeader(name: string) {
    return this.replyHeaders[name] ?? null
  }

  send(body: unknown) {
    this.body = body
  }

  abort() {
    this.aborted = true
    this.onabort?.()
  }

  answer(status: number, body = '') {
    this.status = status
    this.responseText = body
    this.onload?.()
  }
}

const form = () => {
  const body = new FormData()
  body.append('file', new File(['x'], 'a.txt'))
  return body
}

const send = (options: { signal?: AbortSignal; onProgress?: (fraction: number) => void } = {}) =>
  api.upload<{ id: string }>('/projects/p1/uploads', form(), { onProgress: () => {}, ...options })

beforeEach(() => {
  vi.stubGlobal('XMLHttpRequest', FakeXhr)
  vi.spyOn(accessToken, 'get').mockReturnValue('session-token')
})

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('an upload that reports progress', () => {
  it('posts the form with the session and no hand-set Content-Type', async () => {
    const sent = send()
    FakeXhr.sent.answer(201, '{"id":"at1"}')

    await expect(sent).resolves.toEqual({ id: 'at1' })
    expect(FakeXhr.sent.method).toBe('POST')
    expect(FakeXhr.sent.url).toBe('/api/v1/projects/p1/uploads')
    expect(FakeXhr.sent.headers).toEqual({ Authorization: 'Bearer session-token' })
    expect(FakeXhr.sent.body).toBeInstanceOf(FormData)
  })

  it('reports the share sent, and nothing while the size is unknown', async () => {
    const seen: number[] = []
    const sent = send({ onProgress: (fraction) => seen.push(fraction) })

    FakeXhr.sent.upload.onprogress?.({ lengthComputable: false, loaded: 1, total: 0 } as ProgressEvent)
    FakeXhr.sent.upload.onprogress?.({ lengthComputable: true, loaded: 1, total: 4 } as ProgressEvent)
    FakeXhr.sent.answer(201, '{"id":"at1"}')
    await sent

    expect(seen).toEqual([0.25])
  })

  it('turns a refusal into the same error a fetch would', async () => {
    const sent = send()
    FakeXhr.sent.replyHeaders = { 'x-correlation-id': 'abc', 'retry-after': '5' }
    FakeXhr.sent.answer(507, '{"type":"disk-nearly-full","detail":"No room."}')

    await expect(sent).rejects.toMatchObject({
      status: 507,
      problemType: 'disk-nearly-full',
      correlationId: 'abc',
      retryAfter: '5',
    })
  })

  it('reads an answer with no body', async () => {
    const sent = send()
    FakeXhr.sent.answer(204)

    await expect(sent).resolves.toBeUndefined()
  })

  // The lab proxy answers a send it cut off for being slow with an empty 200 (035 D50).
  it('fails on a success that carries no draft', async () => {
    const sent = send()
    FakeXhr.sent.answer(200)

    await expect(sent).rejects.toBeInstanceOf(SyntaxError)
    expect(uploadFailureSentence(new SyntaxError())).toBe('Check your connection and try again.')
  })

  it('fails when the request never arrives', async () => {
    const sent = send()
    FakeXhr.sent.onerror?.()

    await expect(sent).rejects.toBeInstanceOf(TypeError)
  })

  it('can be cancelled', async () => {
    const controller = new AbortController()
    const sent = send({ signal: controller.signal })
    controller.abort()

    await expect(sent).rejects.toMatchObject({ name: 'AbortError' })
    expect(FakeXhr.sent.aborted).toBe(true)
  })

  it('is not sent at all when it was cancelled before it started', async () => {
    const controller = new AbortController()
    controller.abort()
    FakeXhr.sent = undefined as unknown as FakeXhr

    await expect(send({ signal: controller.signal })).rejects.toMatchObject({ name: 'AbortError' })
    expect(FakeXhr.sent).toBeUndefined()
  })

  it('has ten minutes, not the ordinary budget (035 TP-062)', async () => {
    const budget = vi.spyOn(AbortSignal, 'timeout')
    const sent = send()
    FakeXhr.sent.answer(201, '{"id":"at1"}')
    await sent

    expect(budget).toHaveBeenCalledWith(600_000)
  })
})

describe('reading a file', () => {
  it('has ten minutes too (035 TP-062)', async () => {
    const budget = vi.spyOn(AbortSignal, 'timeout')
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response('bytes'))

    await fetchArtifact('/api/v1/issues/PRJ-1/attachments/at1/content')

    expect(budget).toHaveBeenCalledWith(600_000)
  })

  it.each([
    ['attachment; filename="_.png"; filename*=UTF-8\'\'%D1%81%D0%BD%D0%B8%D0%BC%D0%BA%D0%B0.png', 'снимка.png'],
    ['attachment; filename="_.png"; filename*=UTF-8\'\'%E0%A4%A.png', '_.png'],
  ])('names a download as the server’s real name says: %s', async (header, name) => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response('bytes', { headers: { 'Content-Disposition': header } }),
    )

    const { filename } = await fetchArtifact('/api/v1/issues/PRJ-1/attachments/at1/content')

    expect(filename).toBe(name)
  })

  it('reports a budget that runs out while the body arrives as a timeout', async () => {
    const response = new Response('bytes')
    vi.spyOn(response, 'blob').mockRejectedValue(new DOMException('slow', 'TimeoutError'))
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(response)

    await expect(fetchArtifact('/api/v1/x')).rejects.toBeInstanceOf(TimeoutError)
  })

  it('passes any other failure of the body through', async () => {
    const response = new Response('bytes')
    vi.spyOn(response, 'blob').mockRejectedValue(new DOMException('stop', 'AbortError'))
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(response)

    await expect(fetchArtifact('/api/v1/x')).rejects.toMatchObject({ name: 'AbortError' })
  })
})

describe('why a file did not upload', () => {
  it('says the limit for a 413 (035 AC4)', () => {
    expect(uploadFailureSentence(new ApiError(413, 'Payload Too Large'))).toBe(
      'Files can be up to 100 MB.',
    )
  })

  it('says the disk for a 507 (035 AC13)', () => {
    expect(uploadFailureSentence(new ApiError(507, 'No room.'))).toBe(
      "The server's disk is nearly full — ask your administrator.",
    )
  })
})
