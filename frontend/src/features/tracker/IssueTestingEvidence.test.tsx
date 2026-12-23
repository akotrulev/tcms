import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { anIssue, aRunEvidence, aRunResult, aTestVerdict } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { TestingSection } from './TestingSection'

/** Plan 045 — the run evidence of the issue page's Testing section. */

const byRun = (id: string, number: number, observed: string) =>
  aTestVerdict({
    id,
    result: 'FAIL',
    byRun: true,
    runId: `rr${number}`,
    runNumber: number,
    runEvidence: aRunEvidence({
      runId: `rr${number}`,
      number,
      results: [aRunResult({ outcome: 'FAILED', observed })],
    }),
  })

function show(...verdicts: ReturnType<typeof aTestVerdict>[]) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <TestingSection issue={anIssue({ projectId: 'p1', verdicts })} />
    </TestProviders>,
  )
  return userEvent.setup()
}

beforeEach(() => vi.restoreAllMocks())

describe('run evidence', () => {
  it('shows what the verdict’s run saw and links to it', () => {
    show(byRun('ck2', 2, 'The total is wrong'))

    const section = screen.getByTestId('IssueDetail.TestingSection')
    expect(section).toHaveTextContent('assistant, run 2')
    expect(within(section).getByRole('list', { name: 'Results of run 2' })).toHaveTextContent(
      'The total is wrong',
    )
    expect(within(section).getByTestId('IssueDetail.RunLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/runs/rr2',
    )
  })

  it('keeps an earlier verdict’s evidence with it behind History', async () => {
    const user = show(byRun('ck2', 2, 'Still wrong'), byRun('ck1', 1, 'Wrong the first time'))
    expect(screen.queryByText('Wrong the first time')).not.toBeInTheDocument()

    await user.click(screen.getByTestId('IssueDetail.TestingHistoryButton'))

    expect(screen.getByText('Wrong the first time')).toBeInTheDocument()
  })

  it('draws none for a verdict that names no run', () => {
    show(aTestVerdict({ note: 'Seen by hand' }))

    expect(screen.queryByTestId('IssueDetail.RunLink')).not.toBeInTheDocument()
  })
})
