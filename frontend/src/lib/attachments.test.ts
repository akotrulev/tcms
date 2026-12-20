import { describe, expect, it, vi } from 'vitest'
import {
  MAX_UPLOAD_BYTES,
  altText,
  attachmentReference,
  fileKind,
  isReferenced,
  namedForPaste,
  uploadRefusal,
} from './attachments'

/**
 * The one rule every upload control in the product shares.
 *
 * Worth its own unit test for the reason `impactSummary` and `stepOutcome` are: the two refusals it
 * returns are about **different failures with the same appearance**, and both of them are reachable
 * only by picking a file — which no component test does cheaply and no browser pass does at all
 * without a 100 MB fixture on disk.
 */
describe('uploadRefusal', () => {
  const file = (name: string, size: number) => ({ name, size })

  it('accepts an ordinary file', () => {
    expect(uploadRefusal(file('screenshot.png', 184_320))).toBeNull()
  })

  it('accepts a file of exactly 100 MiB, the largest the server takes (035 AC4, TP-042)', () => {
    // The boundary is `>`, not `>=`: the server's `MaxFileBytes` is inclusive, so a client refusing
    // the largest acceptable file would enforce a limit more strictly than it documents.
    expect(MAX_UPLOAD_BYTES).toBe(104_857_600)
    expect(uploadRefusal(file('exact.bin', 104_857_600))).toBeNull()
  })

  it('refuses one byte over the limit', () => {
    expect(uploadRefusal(file('huge.mov', 104_857_601))).toContain('Files can be up to 100 MB')
  })

  it('names both numbers, not just the file', () => {
    // Both sides of the comparison, or the user is left halving the file to find the limit. The
    // two are formatted by the same function so they can be compared by reading them.
    const refusal = uploadRefusal(file('demo.mov', 125 * 1024 * 1024))

    expect(refusal).toContain('demo.mov')
    expect(refusal).toContain('131 MB')
    expect(refusal).toContain('100 MB')
  })

  it('refuses an empty file, and not as "too big"', () => {
    // A genuinely different failure. `ArtifactFileController` answers a zero-byte part with a 400
    // naming the field, while the case and page endpoints happily store an attachment whose
    // download is a zero-length file — a row that looks attached and opens to nothing.
    const refusal = uploadRefusal(file('empty.txt', 0))

    expect(refusal).toContain('empty.txt')
    expect(refusal).toMatch(/empty/i)
    expect(refusal).not.toMatch(/up to/i)
  })
})

describe('fileKind', () => {
  it.each([
    ['image/png', 'a.png', 'image'],
    ['image/jpeg', 'a.jpg', 'image'],
    ['image/gif', 'a.gif', 'image'],
    ['IMAGE/WEBP', 'a.webp', 'image'],
    ['video/mp4', 'a.mp4', 'video'],
    ['video/webm; codecs=vp9', 'a.webm', 'video'],
    ['video/quicktime', 'a.mov', 'file'],
    ['application/pdf', 'a.pdf', 'file'],
    ['image/tiff', 'a.tiff', 'file'],
  ])('shows %s named %s as %s (035 AC5)', (contentType, filename, kind) => {
    expect(fileKind({ contentType, filename })).toBe(kind)
  })

  it.each([
    ['text/html', 'page'],
    ['image/svg+xml', 'x'],
    ['application/xml', 'x'],
    ['text/xml; charset=utf-8', 'x'],
    ['APPLICATION/XHTML+XML', 'x'],
    ['image/png', 'x.svg'],
    ['image/png', 'x.HTML'],
    ['video/mp4', 'x.htm'],
    ['image/gif', 'x.xml'],
    ['image/webp', 'x.xhtml'],
  ])('never shows %s named %s: the type or the name alone decides (035 AC6)', (contentType, filename) => {
    expect(fileKind({ contentType, filename })).toBe('file')
  })
})

describe('the reference form', () => {
  it('writes the name as alt text and the id as the address', () => {
    expect(attachmentReference({ id: 'at1', filename: 'shot.png' })).toBe('![shot.png](attachment:at1)')
  })

  it('escapes the brackets that would end the alt text early', () => {
    expect(altText('a [1].png')).toBe('a \\[1\\].png')
  })

  it('knows whether a text names a file (035 AC8)', () => {
    expect(isReferenced('see ![x](attachment:at1)', 'at1')).toBe(true)
    expect(isReferenced('see at1', 'at1')).toBe(false)
  })
})

describe('namedForPaste', () => {
  const bitmap = (name: string, type = 'image/png') => new File(['x'], name, { type })

  it.each(['image.png', ''])('names a pasted bitmap called “%s” after the moment (035 AC1)', (name) => {
    expect(namedForPaste(bitmap(name)).name).toMatch(/^screenshot-\d{4}-\d{2}-\d{2}-\d{6}\.png$/)
  })

  it('takes the time from the reader’s clock', () => {
    vi.useFakeTimers({ now: new Date(2026, 0, 5, 7, 8, 9) })

    expect(namedForPaste(bitmap('image.png')).name).toBe('screenshot-2026-01-05-070809.png')
  })

  it('keeps the name of a file that has one', () => {
    expect(namedForPaste(bitmap('diagram.png')).name).toBe('diagram.png')
  })

  it('leaves anything that is not a picture alone', () => {
    expect(namedForPaste(bitmap('', 'text/plain')).name).toBe('')
  })
})
