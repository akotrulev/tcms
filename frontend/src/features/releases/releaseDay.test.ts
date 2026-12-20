import { describe, expect, it } from 'vitest'
import { releaseDay } from './releaseDay'

describe('releaseDay', () => {
  it('is the target date while open, and null without one', () => {
    expect(releaseDay({ status: 'OPEN', targetDate: '2026-09-18', cutAt: null, closedAt: null })).toBe('2026-09-18')
    expect(releaseDay({ status: 'OPEN', targetDate: null, cutAt: null, closedAt: null })).toBeNull()
  })

  it('is the cut day once cut, whatever the old target date was', () => {
    expect(
      releaseDay({ status: 'CUT', targetDate: '2026-09-01', cutAt: '2026-09-09T22:00:00Z', closedAt: null }),
    ).toBe('2026-09-09')
  })

  it('is the closed day once closed', () => {
    expect(
      releaseDay({ status: 'CLOSED', targetDate: null, cutAt: '2026-09-09T22:00:00Z', closedAt: '2026-09-12T08:00:00Z' }),
    ).toBe('2026-09-12')
  })

  it('is null for a frozen release whose date is missing', () => {
    expect(releaseDay({ status: 'CUT', cutAt: null, closedAt: null })).toBeNull()
    expect(releaseDay({ status: 'CLOSED', cutAt: null, closedAt: null })).toBeNull()
  })
})
