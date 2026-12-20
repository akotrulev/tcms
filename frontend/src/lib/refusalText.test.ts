import { describe, expect, it } from 'vitest'
import { ApiError } from '../api/client'
import { refusalText } from './refusalText'

describe('refusalText', () => {
  it.each([409, 422])('reads the server’s own sentence from a %s', (status) => {
    expect(refusalText(new ApiError(status, 'Backend 2.4.0 holds 3 issues.'))).toBe(
      'Backend 2.4.0 holds 3 issues.',
    )
  })

  it('falls through to the shared words for any other failure', () => {
    const text = refusalText(new ApiError(500, 'stack trace the user must not see'))

    expect(text).not.toContain('stack trace')
    expect(text.length).toBeGreaterThan(0)
  })

  it('falls through for a failure that is not an ApiError at all', () => {
    expect(refusalText(new Error('boom'))).not.toContain('boom')
  })
})
