import { describe, expect, it } from 'vitest'
import { aProofTotals, aReleaseProof } from '../../test/fixtures'
import { obstaclesOf } from './obstacles'
import { PROOF } from './testSupport'

describe('obstaclesOf', () => {
  it('lists blocked, failing, to test, no case and not built, in that order', () => {
    expect(obstaclesOf(PROOF).map((row) => [row.kind, row.count])).toEqual([
      ['BLOCKED', 1],
      ['FAILING', 1],
      ['TO_TEST', 2],
      ['NO_CASE', 1],
      ['NOT_BUILT', 3],
    ])
  })

  it('names the stories each one counts', () => {
    expect(obstaclesOf(PROOF).map((row) => row.issueKeys)).toEqual([
      ['WEB-2'],
      ['WEB-1'],
      ['WEB-2', 'WEB-5'],
      ['WEB-3'],
      ['WEB-2', 'WEB-5', 'WEB-3'],
    ])
  })

  it('gives each the address that shows those stories', () => {
    expect(obstaclesOf(PROOF).map((row) => row.to)).toEqual([
      '/projects/p1/board?stack=st1&show=blocked',
      '/projects/p1/ship-room/proof?stack=st1',
      '/projects/p1/board?stack=st1&show=to-test',
      '/projects/p1/board?stack=st1&show=no-case',
      '/projects/p1/releases/rel1',
    ])
  })

  it('leaves out what counts nothing', () => {
    const proof = aReleaseProof({ totals: aProofTotals({ issues: 2, built: 2, failing: 2 }) })

    expect(obstaclesOf(proof).map((row) => row.title)).toEqual(['2 stories are failing'])
  })
})
