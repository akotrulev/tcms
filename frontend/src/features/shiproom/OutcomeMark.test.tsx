import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { OutcomeMark } from './OutcomeMark'

const OUTCOMES = ['PASSED', 'FAILED', 'BLOCKED_OR_SKIPPED', 'NOT_RUN', 'STALE'] as const

describe('OutcomeMark', () => {
  it('draws a different shape for each result, not only a different colour', () => {
    const shapes = OUTCOMES.map((outcome) => {
      const { container } = render(<OutcomeMark outcome={outcome} />)
      return container.querySelector('svg')?.getAttribute('class') ?? 'empty box'
    })

    expect(new Set(shapes).size).toBe(OUTCOMES.length)
  })
})
