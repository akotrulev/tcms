import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ProofList } from './ProofList'
import { FAILING, PROOF, renderAt } from './testSupport'

describe('ProofList', () => {
  it('writes each story as a row with its passed count', () => {
    renderAt(<ProofList proof={PROOF} picked={undefined} onPick={() => {}} />)

    const rows = within(screen.getByRole('table')).getAllByTestId('ProofMap.Row')
    expect(rows.map((row) => row.querySelectorAll('td')[1].textContent)).toEqual([
      '1/2',
      '0/2',
      '0/1',
      '0/0',
      '1/1',
    ])
  })

  it('picks a case from its key', async () => {
    const onPick = vi.fn()
    renderAt(
      <ProofList proof={PROOF} picked={{ issue: FAILING, linked: FAILING.cases[0] }} onPick={onPick} />,
    )
    expect(screen.getByRole('button', { name: 'TC-1, Passed' })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(screen.getByRole('button', { name: 'TC-2, Failed' }))

    expect(onPick).toHaveBeenCalledWith(FAILING, FAILING.cases[1])
  })
})
