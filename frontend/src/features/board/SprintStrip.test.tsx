/** Plan 051, S3: the sprint strip's states, and what the chips say when they cannot narrow. */
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { ReleaseProof, Stack } from '../../api/types'
import { aProofTotals, aReleaseProof, aStack } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import type { Sprint } from '../releases/useSprint'
import { BoardChipBar, BoardChipNote, SprintStrip } from './SprintStrip'
import type { BoardProofs } from './useBoardProofs'

function aSprint(stacks: Stack[], stack: Stack | undefined = stacks[0]): Sprint {
  return {
    state: { data: stacks, isPending: false, isError: false, error: null, refetch: vi.fn() } as never,
    stacks,
    stack,
    release: stack?.openRelease ?? undefined,
    allStacks: true,
    selectStack: () => {},
  }
}

function proofsOf(loaded: ReleaseProof[], overrides: Partial<BoardProofs> = {}): BoardProofs {
  return {
    loaded,
    current: loaded,
    pending: false,
    failed: false,
    error: null,
    fetching: false,
    updatedAt: Date.parse('2026-12-25T08:00:00Z'),
    refetch: vi.fn(),
    ...overrides,
  }
}

function renderStrip(sprint: Sprint, proofs: BoardProofs, releaseCount = proofs.loaded.length) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <SprintStrip projectId="p1" sprint={sprint} proofs={proofs} releaseCount={releaseCount} />
    </TestProviders>,
  )
}

describe('SprintStrip', () => {
  it('counts a stale result among those not run', () => {
    const proof = aReleaseProof({
      totals: aProofTotals({
        cases: { total: 6, passed: 1, failed: 1, blockedOrSkipped: 1, notRun: 2, stale: 1 },
      }),
    })

    renderStrip(aSprint([aStack()]), proofsOf([proof]))

    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent(
      '1 passed · 1 failed · 1 blocked or skipped · 3 not run',
    )
    expect(screen.getByRole('img')).toBeInTheDocument()
  })

  it('says a release with no linked case has none, and has no target date', () => {
    renderStrip(aSprint([aStack()]), proofsOf([aReleaseProof()]))

    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('No linked test case in this release yet.')
    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('No target date')
  })

  it('says a stack with no open release has none', () => {
    renderStrip(aSprint([aStack({ openRelease: null })]), proofsOf([]))

    expect(screen.getByTestId('Board.Sprint')).toHaveTextContent('Backend has no open release.')
  })

  it('keeps figures a later read failed to refresh, marked stale', () => {
    renderStrip(
      aSprint([aStack()]),
      proofsOf([aReleaseProof()], { failed: true, error: new Error('down') }),
    )

    expect(screen.getByTestId('Board.Sprint.Region.Stale')).toBeInTheDocument()
    expect(screen.getByTestId('Board.Sprint')).toBeInTheDocument()
  })
})

describe('the chips', () => {
  it('leaves an unknown count out and reports the chip pressed', async () => {
    const toggle = vi.fn()
    const user = userEvent.setup()
    render(<BoardChipBar pressed="mine" counts={{ mine: 0 }} onToggle={toggle} />)

    expect(screen.getByRole('button', { name: 'Mine 0' })).toHaveAttribute('aria-pressed', 'true')
    await user.click(screen.getByRole('button', { name: 'Failing' }))

    expect(toggle).toHaveBeenCalledWith('failing')
  })

  it.each([
    ['nothing is pressed', undefined, true, true],
    ['the board is narrowed and has cards', 'mine', false, false],
  ] as const)('say nothing when %s', (_, pressed, waiting, nothing) => {
    render(<BoardChipNote pressed={pressed} waiting={waiting} nothing={nothing} onClear={() => {}} />)

    expect(screen.queryByRole('status')).toBeNull()
  })

  it('names the stories still to test that are not built, whether or not the board has a card left', () => {
    render(
      <TestProviders client={createTestQueryClient()} route="/projects/p1/board?show=to-test">
        <BoardChipNote
          pressed="to-test"
          waiting={false}
          nothing={false}
          notBuilt={[{ key: 'PRJ-5', drawer: '?show=to-test&issue=PRJ-5' }]}
          onClear={() => {}}
        />
      </TestProviders>,
    )

    expect(screen.queryByRole('status')).toBeNull()
    expect(screen.getByRole('link', { name: 'PRJ-5' })).toHaveAttribute(
      'href',
      '/projects/p1/board?show=to-test&issue=PRJ-5',
    )
  })
})
