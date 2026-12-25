import { describe, expect, it } from 'vitest'
import { targetLine, workingDaysLeft } from './releaseDates'

/** A Friday. */
const NOW = Date.parse('2026-12-25T09:00:00Z')

describe('workingDaysLeft', () => {
  it.each([
    ['2026-12-30', 3],
    ['2026-12-28', 1],
    ['2026-12-27', 0],
    ['2026-12-25', 0],
  ])('counts Monday to Friday after today up to %s', (target, days) => {
    expect(workingDaysLeft(target, NOW)).toBe(days)
  })

  it('has none for a date that has passed', () => {
    expect(workingDaysLeft('2026-12-24', NOW)).toBeNull()
  })
})

describe('targetLine', () => {
  it.each([
    [null, 'No target date'],
    ['2026-12-30', 'Cut planned 2026-12-30 · 3 working days left'],
    ['2026-12-28', 'Cut planned 2026-12-28 · 1 working day left'],
    ['2026-12-25', 'Cut planned 2026-12-25 · today'],
    ['2026-12-01', 'Target date 2026-12-01 has passed'],
  ])('reads %s as "%s"', (target, words) => {
    expect(targetLine(target, NOW)).toBe(words)
  })
})
