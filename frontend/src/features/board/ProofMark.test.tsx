/** Plan 051, S3: the one mark a story card carries, in words. */
import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { aProofCase, aProofIssue } from '../../test/fixtures'
import { ProofMark } from './ProofMark'

const passed = aProofCase({ caseId: 'c1', outcome: 'PASSED' })
const failed = aProofCase({ caseId: 'c2', outcome: 'FAILED' })
const notRun = aProofCase({ caseId: 'c3', outcome: 'NOT_RUN' })

describe('ProofMark', () => {
  it.each([
    ['PROVEN', 'IN', [passed], 'Proven'],
    ['FAILING', 'IN', [failed, notRun], '1 failing'],
    ['TO_TEST', 'IN', [passed, notRun], '1 to test · Ready to test'],
    ['TO_TEST', 'TARGETING', [notRun], '1 to test'],
    ['TO_TEST', 'TARGETING', [passed], 'All passed, not built'],
    ['NO_CASES', 'TARGETING', [], 'No test case'],
  ] as const)('says of a %s story that is %s: %#', (proof, releaseState, cases, words) => {
    render(<ProofMark issue={aProofIssue({ proof, releaseState, cases: [...cases] })} testId="Board.Card.Proof" />)

    expect(screen.getByTestId('Board.Card.Proof').textContent).toBe(words)
  })
})
