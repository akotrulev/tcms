import { renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { useReturnFocus } from './useReturnFocus'

describe('useReturnFocus', () => {
  it('leaves focus alone when what had it was not an element a page can focus', () => {
    const icon = document.createElementNS('http://www.w3.org/2000/svg', 'svg')
    vi.spyOn(document, 'activeElement', 'get').mockReturnValue(icon)
    const { result } = renderHook(useReturnFocus)
    const event = new Event('closeautofocus', { cancelable: true })

    result.current(event)

    expect(event.defaultPrevented).toBe(true)
    vi.restoreAllMocks()
  })
})
