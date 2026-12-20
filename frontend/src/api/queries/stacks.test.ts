import { describe, expect, it } from 'vitest'
import { aStack } from '../../test/fixtures'
import { inOrder } from './stacks'

/**
 * The optimistic patch of a reorder — the whole of what the drag predicts before the server
 * answers, and the only logic in `stacks.ts` that is not a request.
 */
describe('inOrder', () => {
  const be = aStack({ id: 'be', name: 'Backend', position: 0 })
  const fe = aStack({ id: 'fe', name: 'Frontend', position: 1 })
  const mo = aStack({ id: 'mo', name: 'Mobile', position: 2 })
  const old = aStack({ id: 'old', name: 'Old', position: 3, archivedAt: '2026-12-01T00:00:00Z' })

  it('puts the named stacks in the wanted order and renumbers their position', () => {
    const result = inOrder([be, fe, mo], ['mo', 'be', 'fe'])

    expect(result.map((row) => [row.id, row.position])).toEqual([
      ['mo', 0],
      ['be', 1],
      ['fe', 2],
    ])
  })

  it('keeps archived stacks after the active ones, with their position untouched', () => {
    const result = inOrder([be, fe, old], ['fe', 'be'])

    expect(result.map((row) => row.id)).toEqual(['fe', 'be', 'old'])
    expect(result[2].position).toBe(3)
  })

  it('skips an id the list does not hold', () => {
    expect(inOrder([be, fe], ['ghost', 'fe', 'be']).map((row) => row.id)).toEqual(['fe', 'be'])
  })

  it('keeps a row the order does not name, after the named ones', () => {
    expect(inOrder([be, fe, mo], ['mo']).map((row) => row.id)).toEqual(['mo', 'be', 'fe'])
  })
})
