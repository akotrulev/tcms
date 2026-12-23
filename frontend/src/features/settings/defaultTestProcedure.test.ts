import { describe, expect, it } from 'vitest'
import { DEFAULT_TEST_PROCEDURE } from './defaultTestProcedure'

/** Plan 046 D14 (TP-085) — the web's copy of the server's procedure: findings replace the drafted bugs. */
describe('the built-in test procedure', () => {
  const steps = DEFAULT_TEST_PROCEDURE.split('\n')

  it('asks for no drafted bugs', () => {
    expect(DEFAULT_TEST_PROCEDURE).not.toMatch(/draft bugs/i)
  })

  it('ends at finishing the run, with its steps numbered in order', () => {
    expect(steps.map((step) => step.split('.')[0])).toEqual(['1', '2', '3', '4', '5', '6', '7', '8'])
    expect(steps.at(-1)).toMatch(/^8\. Finish:/)
  })
})
