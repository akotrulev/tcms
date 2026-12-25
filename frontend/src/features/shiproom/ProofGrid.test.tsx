import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ProofGrid } from './ProofGrid'
import { FAILING, PROOF, renderAt } from './testSupport'

const PICKED = { issue: FAILING, linked: FAILING.cases[1] }

describe('ProofGrid', () => {
  it('marks the picked case as pressed and no other', () => {
    renderAt(<ProofGrid proof={PROOF} picked={PICKED} onPick={() => {}} />)

    expect(screen.getByRole('button', { name: 'TC-2, Failed' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'TC-1, Passed' })).toHaveAttribute('aria-pressed', 'false')
  })

  it('hands the story and the case to the picker', async () => {
    const onPick = vi.fn()
    renderAt(<ProofGrid proof={PROOF} picked={undefined} onPick={onPick} />)

    await userEvent.click(screen.getByRole('button', { name: 'TC-4, Before the last change' }))

    expect(onPick).toHaveBeenCalledWith(
      expect.objectContaining({ key: 'WEB-2' }),
      expect.objectContaining({ caseId: 'c4' }),
    )
  })

  it('counts the passed cases of a story and offers to write one where it has none', () => {
    renderAt(<ProofGrid proof={PROOF} picked={undefined} onPick={() => {}} />)

    const rows = screen.getAllByTestId('ProofMap.Row')
    expect(rows[0]).toHaveTextContent('1/2 passed')
    expect(within(rows[3]).getByRole('link', { name: 'Write one for WEB-3' })).toHaveAttribute(
      'href',
      '/projects/p1/board?stack=st1&issue=WEB-3',
    )
  })
})
