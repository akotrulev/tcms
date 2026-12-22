import { DndContext, KeyboardSensor, PointerSensor, useSensor, useSensors } from '@dnd-kit/core'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import type { BoardIssueCard } from '../../api/types'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { aBoardIssueCard, aCardNeed, aLinkedCasesSummary, aStatusRef } from '../../test/fixtures'
import { BoardCardFace } from './BoardCardFace'

/**
 * The card face (037, S1, AC14): what it shows, what it no longer shows, and the Blocked mark.
 *
 * The rest of the face is covered through the boards that render it (`ProjectBoardView.test.tsx`);
 * this file is about the statements whose absence is meaningful — the parts AC14 removed — and the
 * conditional ones: priority, stack chip, target version.
 */
function Harness({
  card,
  canMove,
  stackChip,
}: {
  card: BoardIssueCard
  canMove: boolean
  stackChip: boolean
}) {
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 5 } }),
    useSensor(KeyboardSensor),
  )
  return (
    <DndContext sensors={sensors}>
      <Routes>
        <Route
          path="/"
          element={
            <BoardCardFace
              card={card}
              columns={[]}
              onMove={() => {}}
              canMove={canMove}
              stackChip={stackChip}
              moveRefusal={undefined}
              testId="Card"
            />
          }
        />
        <Route path="/issues/:key" element={<p data-testid="IssuePage" />} />
      </Routes>
    </DndContext>
  )
}

function renderFace(card: BoardIssueCard, canMove = true, stackChip = false) {
  return render(
    <TestProviders client={createTestQueryClient()}>
      <Harness card={card} canMove={canMove} stackChip={stackChip} />
    </TestProviders>,
  )
}

const movableCard = (overrides: Partial<BoardIssueCard> = {}) =>
  aBoardIssueCard({ allowedTransitions: [aStatusRef({ id: 's2', name: 'Ready' })], ...overrides })

describe('What the face shows (AC14)', () => {
  const full = () =>
    aBoardIssueCard({
      key: 'PRJ-69',
      title: 'Settle the nightly file',
      priority: 'HIGH',
      assignee: { id: 'u1', displayName: 'Nora Vance', email: 'nora@acme.test' },
      epicTitle: 'Checkout',
      stack: { id: 'st-be', name: 'Backend' },
      releaseState: 'TARGETING',
      releaseVersion: '1.1.0',
      labels: [{ id: 'l1', name: 'billing', color: 'label-1' }],
      subtaskTotal: 3,
      subtaskDone: 1,
      dueDate: '2026-12-18',
      overdue: true,
      agentEligible: true,
      estimateHours: 5,
      countsTowardCompletion: false,
      linkedCases: aLinkedCasesSummary(),
      elsewhere: [],
    })

  it('shows the epic, the stack chip, the target version, the label, the sub-tasks, the due date and AI eligibility', () => {
    renderFace(full(), true, true)

    expect(screen.getByTestId('Card.Priority')).toHaveTextContent('High')
    expect(screen.getByTestId('Card.Assignee')).toHaveAttribute('title', 'Nora Vance')
    expect(screen.getByTestId('Card.Epic')).toHaveTextContent('Checkout')
    expect(screen.getByTestId('Card.Stack')).toHaveTextContent('Backend')
    expect(screen.getByTestId('Card.Target')).toHaveTextContent('→ 1.1.0')
    expect(screen.getByTestId('Card.Label.billing')).toBeInTheDocument()
    expect(screen.getByTestId('Card.Subtasks')).toHaveTextContent('1/3')
    expect(screen.getByTestId('Card.Due')).toHaveTextContent('overdue 2026-12-18')
    expect(screen.getByTestId('Card.AiEligible')).toBeInTheDocument()
  })

  it('shows no estimate, "not in %", linked-cases row, result bar, Run linked cases or "also on"', () => {
    renderFace(full(), true, true)

    for (const part of ['Estimate', 'NotCounted', 'LinkedCases', 'LinkedCases.Run', 'ResultEdge', 'BlockedFrom']) {
      expect(screen.queryByTestId(`Card.${part}`)).toBeNull()
    }
    expect(screen.queryByText(/not in %|Run linked cases|also on/)).toBeNull()
  })

  it('draws the stack chip only when the parent asks for it', () => {
    renderFace(full(), true, false)

    expect(screen.queryByTestId('Card.Stack')).toBeNull()
  })

  it('draws `→ version` only while the card is targeting a release, not once it is in one', () => {
    renderFace(aBoardIssueCard({ releaseState: 'IN', releaseVersion: '1.1.0' }))

    expect(screen.queryByTestId('Card.Target')).toBeNull()
  })

  it('draws no epic, stack or target on a card with none', () => {
    renderFace(aBoardIssueCard(), true, true)

    expect(screen.queryByTestId('Card.Epic')).toBeNull()
    expect(screen.queryByTestId('Card.Stack')).toBeNull()
    expect(screen.queryByTestId('Card.Target')).toBeNull()
  })
})

describe('The Blocked mark (AC12, AC14)', () => {
  const reason = 'Waiting on the payment provider’s sandbox credentials, promised for Tuesday'

  it('is text — the word and the reason — with the full reason on hover and in the accessible text', () => {
    renderFace(
      aBoardIssueCard({
        key: 'PRJ-5',
        blocked: { reason, since: '2026-12-20T09:00:00Z', by: null },
      }),
    )

    const mark = screen.getByTestId('ProjectBoard.Card.PRJ-5.Blocked')
    expect(mark).toHaveTextContent('Blocked')
    expect(mark).toHaveTextContent(reason)
    expect(mark).toHaveAttribute('title', reason)
  })

  it('draws no mark on a card that is not blocked', () => {
    renderFace(aBoardIssueCard({ key: 'PRJ-5', blocked: null }))

    expect(screen.queryByTestId('ProjectBoard.Card.PRJ-5.Blocked')).toBeNull()
  })
})

describe('Priority', () => {
  it.each([
    ['CRITICAL', 'Critical'],
    ['HIGH', 'High'],
  ] as const)('draws %s as a word', (priority, word) => {
    renderFace(aBoardIssueCard({ priority }))

    expect(screen.getByTestId('Card.Priority')).toHaveTextContent(word)
  })

  it.each(['MEDIUM', 'LOW', undefined] as const)('draws nothing for %s', (priority) => {
    renderFace(aBoardIssueCard({ priority }))

    expect(screen.queryByTestId('Card.Priority')).toBeNull()
  })
})

describe('The drag', () => {
  it('gives the keyboard a named, focusable grip that starts a drag', async () => {
    const user = userEvent.setup()
    renderFace(movableCard({ key: 'PRJ-7' }))

    const grip = screen.getByRole('button', { name: 'Drag PRJ-7' })
    expect(grip).not.toHaveAttribute('tabindex', '-1')
    await user.tab()
    expect(grip).toHaveFocus()

    await user.keyboard('{Enter}')
    await waitFor(() => expect(grip).toHaveAttribute('aria-pressed', 'true'))
  })

  it('draws no grip on a card nobody may move', () => {
    renderFace(movableCard(), false)

    expect(screen.queryByTestId('Card.DragHandle')).toBeNull()
  })

  it('follows the title link when it is clicked without a drag', () => {
    renderFace(movableCard({ key: 'PRJ-7' }))

    fireEvent.click(screen.getByTestId('Card.Title'))

    expect(screen.getByTestId('IssuePage')).toBeInTheDocument()
  })

  it('does not navigate when the drag began on the title', async () => {
    renderFace(movableCard({ key: 'PRJ-7' }))
    const title = screen.getByTestId('Card.Title')
    const pointer = { button: 0, isPrimary: true, pointerId: 1 }

    fireEvent.pointerDown(title, { ...pointer, clientX: 10, clientY: 10 })
    fireEvent.pointerMove(title, { ...pointer, clientX: 80, clientY: 10 })
    await waitFor(() => expect(screen.getByTestId('Card')).toHaveClass('opacity-40'))
    fireEvent.pointerUp(title, { ...pointer, clientX: 80, clientY: 10 })
    await waitFor(() => expect(screen.getByTestId('Card')).not.toHaveClass('opacity-40'))
    fireEvent.click(title)

    expect(screen.queryByTestId('IssuePage')).toBeNull()
    expect(screen.getByTestId('Card.Title')).toBeInTheDocument()
  })
})

describe('The merge-waiting mark (plan 038 S3, AC13)', () => {
  it.each([
    ['NEEDS_STACK', 'Merged · needs a stack'],
    ['NEEDS_SECOND_PERSON', 'Merged · needs a second person'],
    ['MOVE_NOT_ALLOWED', 'Merged · needs a move'],
  ] as const)('says %s in words, beside an icon', (mergeWaiting, text) => {
    renderFace(aBoardIssueCard({ key: 'PRJ-7', mergeWaiting }))

    const mark = screen.getByTestId('ProjectBoard.Card.PRJ-7.MergeWaiting')
    expect(mark).toHaveTextContent(text)
    expect(mark.querySelector('svg')).not.toBeNull()
  })

  it('is absent from a card nothing is waiting on', () => {
    renderFace(aBoardIssueCard({ key: 'PRJ-7', mergeWaiting: null }))

    expect(screen.queryByTestId('ProjectBoard.Card.PRJ-7.MergeWaiting')).toBeNull()
  })

  it('sits beside the Blocked mark when a card has both', () => {
    renderFace(
      aBoardIssueCard({
        key: 'PRJ-7',
        mergeWaiting: 'NEEDS_STACK',
        blocked: { reason: 'Waiting on credentials', since: '2026-12-20T09:00:00Z', by: null },
      }),
    )

    expect(screen.getByTestId('ProjectBoard.Card.PRJ-7.Blocked')).toBeInTheDocument()
    expect(screen.getByTestId('ProjectBoard.Card.PRJ-7.MergeWaiting')).toBeInTheDocument()
  })
})

describe('Needs (plan 042, AC5)', () => {
  const needs = () => screen.queryByTestId('ProjectBoard.Card.PRJ-1.Needs')
  const neededBy = () => screen.queryByTestId('ProjectBoard.Card.PRJ-1.NeededBy')

  it('draws neither mark on a card with no needs', () => {
    renderFace(aBoardIssueCard({ key: 'PRJ-1' }))

    expect(needs()).not.toBeInTheDocument()
    expect(neededBy()).not.toBeInTheDocument()
  })

  it('names one need and says behind only when it is', () => {
    renderFace(aBoardIssueCard({ key: 'PRJ-1', needs: [aCardNeed({ key: 'API-7' })] }))

    expect(needs()).toHaveTextContent('Needs API-7')
    expect(needs()).not.toHaveTextContent('behind')
  })

  it('counts two needs and keeps both keys, and which is behind, in the title', () => {
    renderFace(
      aBoardIssueCard({
        key: 'PRJ-1',
        needs: [aCardNeed({ key: 'API-8' }), aCardNeed({ key: 'API-9', behind: true })],
      }),
    )

    expect(needs()).toHaveTextContent('Needs 2')
    expect(needs()).toHaveTextContent('behind')
    expect(needs()).toHaveAttribute('title', 'Needs API-8, API-9 (behind)')
  })

  it('names what needs the card, without a behind mark', () => {
    renderFace(
      aBoardIssueCard({ key: 'PRJ-1', neededBy: [aCardNeed({ key: 'WEB-1', behind: true })] }),
    )

    expect(neededBy()).toHaveTextContent('Needed by WEB-1')
    expect(neededBy()).not.toHaveTextContent('behind')
  })
})
