import { describe, expect, it } from 'vitest'
import { aProofCase, aProofIssue, aReleaseProof } from '../../test/fixtures'
import { caseName, isSharedCase, passedOf, pickedCase } from './proofCases'
import { FAILING, PROOF } from './testSupport'

const SHARED = aProofCase({ caseId: 'c9', caseKey: 'TC-9' })
const TWICE = aReleaseProof({
  issues: [aProofIssue({ key: 'A-1', cases: [SHARED] }), aProofIssue({ key: 'A-2', cases: [SHARED] })],
})

describe('pickedCase', () => {
  it('finds the case and the story that holds it', () => {
    expect(pickedCase(PROOF, 'c2', null)).toMatchObject({
      issue: { key: 'WEB-1' },
      linked: { caseKey: 'TC-2' },
    })
  })

  it('takes the named story where one case proves several', () => {
    expect(pickedCase(TWICE, 'c9', 'A-2')?.issue.key).toBe('A-2')
  })

  it.each([null, 'gone'])('takes the first story where the named one is %s', (story) => {
    expect(pickedCase(TWICE, 'c9', story)?.issue.key).toBe('A-1')
  })

  it('has nothing for a case that is not in the release', () => {
    expect(pickedCase(PROOF, 'nothing', null)).toBeUndefined()
    expect(pickedCase(PROOF, null, null)).toBeUndefined()
  })
})

describe('a case on the map', () => {
  it('is shared when two stories hold it', () => {
    expect(isSharedCase(TWICE, 'c9')).toBe(true)
    expect(isSharedCase(PROOF, 'c2')).toBe(false)
  })

  it('is named by its key and its result', () => {
    expect(caseName(FAILING.cases[1])).toBe('TC-2, Failed')
  })

  it('counts the passed ones of a story', () => {
    expect(passedOf(FAILING)).toBe('1/2')
  })
})
