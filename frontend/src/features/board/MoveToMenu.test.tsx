import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { BoardOpenRelease, IssueStatusRef } from '../../api/types'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { aBoardIssueCard } from '../../test/fixtures'
import { MoveToMenu } from './MoveToMenu'
import { serverColumnsOf } from './cardMove'

/**
 * The `⋮ Move to…` — WCAG 2.2 Dragging Movements (2.5.7), and story B3's own non-functional
 * requirement.
 *
 * Three behaviours, and each is a rule this repository has argued for in prose somewhere else:
 *
 * 1. **Every column is offered and the illegal ones are disabled with the reason on them**, not
 *    hidden (§31). A hidden control reads as "you may not", and a workflow with no In Progress → Done
 *    transition is *configuration*, not a permission.
 * 2. **A card with an empty `allowedTransitions` gets no control at all** — not a disabled trigger
 *    over a menu of every column. That card is an Epic, `columnRefusalFor` answers with one fact
 *    about the epic and deliberately does not name a target, so a menu would repeat one sentence per
 *    column.
 * 3. **The menu and the drop reach the same verdict**, because both ask `resolveColumnMove`. A column
 *    offered here and refused on release would be the accept-then-revert §12.4 exists to forbid,
 *    arriving through the other door.
 *
 * The assertions read `aria-disabled` rather than `toBeDisabled()`: a Radix menu item is a `div` with
 * `role="menuitem"`, and `jest-dom`'s matcher only looks at the `disabled` *attribute* on form
 * elements — it would pass on an item that was never disabled at all. `PermissionGate.test.tsx` makes
 * the same call for the same reason.
 */

const BACKLOG: IssueStatusRef = { id: 'st-backlog', name: 'Backlog', kind: 'NOT_STARTED', position: 0, role: null }
const READY: IssueStatusRef = { id: 'st-ready', name: 'Ready', kind: 'NOT_STARTED', position: 1, role: null }
const PROGRESS: IssueStatusRef = { id: 'st-prog', name: 'In Progress', kind: 'IN_PROGRESS', position: 2, role: null }
const DONE: IssueStatusRef = { id: 'st-done', name: 'Done', kind: 'DONE', position: 3, role: null }

/**
 * The columns through `serverColumnsOf`, and never a hand-written map (D-x).
 *
 * The test does what the screen does deliberately: `statusIds` is `readonly string[]` and a status
 * *name* is a string too, so a hand-written map here would typecheck, pass, and pin a shape the
 * screen does not use.
 */
const COLUMNS = serverColumnsOf([
  { id: 'col-backlog', name: 'Backlog', position: 0, wipLimit: null, statuses: [BACKLOG], defaultStatusId: BACKLOG.id },
  { id: 'col-ready', name: 'Ready', position: 1, wipLimit: null, statuses: [READY], defaultStatusId: READY.id },
  { id: 'col-prog', name: 'In Progress', position: 2, wipLimit: 3, statuses: [PROGRESS], defaultStatusId: PROGRESS.id },
  { id: 'col-done', name: 'Done', position: 3, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
])

function renderMenu(
  card = aBoardIssueCard({
    key: 'PRJ-201',
    title: 'Remember delivery address',
    columnId: 'col-backlog',
    status: BACKLOG,
    allowedTransitions: [READY],
  }),
  onMove = vi.fn(),
) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <MoveToMenu card={card} columns={COLUMNS} onMove={onMove} testId="Card.Move" />
    </TestProviders>,
  )
  return { onMove }
}

describe('the menu a keyboard and a touch user get', () => {
  it('offers every column, disabling the ones the workflow forbids', async () => {
    const user = userEvent.setup()
    renderMenu()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))

    // Four columns, four entries — a workflow rule never removes a destination from the list, it
    // only explains why that one is closed.
    expect(screen.getAllByRole('menuitem')).toHaveLength(4)
    expect(screen.getByTestId('Card.Move.To.Ready')).not.toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByTestId('Card.Move.To.Done')).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByTestId('Card.Move.To.In Progress')).toHaveAttribute('aria-disabled', 'true')
  })

  it('puts the refusal on the disabled entry, where a tooltip cannot reach', async () => {
    /*
      A disabled control carries `disabled:pointer-events-none`, so no hover ever reaches a tooltip
      wrapped around it — the trap the composite board's card spends a paragraph on. A menu item does
      not need the trick: the reason is its own second line, in the menu, where the reader already is.

      The sentence is `columnRefusalFor`'s, so a refusal reads identically however the move was
      attempted.
    */
    const user = userEvent.setup()
    renderMenu()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))

    expect(screen.getByTestId('Card.Move.To.Done')).toHaveTextContent(
      /can't move to Done from Backlog.*workflow decides which moves exist/,
    )
  })

  it('says "already here" for the card’s own column rather than inventing a refusal', async () => {
    // `resolveColumnMove` answers `NONE` for the card's own column and for a coarse column already
    // holding its status: the drop would mean nothing, so the entry says nothing rather than naming a
    // rule that is not the reason.
    const user = userEvent.setup()
    renderMenu()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))

    expect(screen.getByTestId('Card.Move.To.Backlog')).toHaveTextContent('already here')
  })

  it('hands the target column’s id to its caller, never its name', async () => {
    /*
      D-x's other half. A project board's columns are rows with real ids and two of them may
      legitimately share a name, so the move is posted against the id — and the menu is one of the two
      places that could quietly send the wrong half.
    */
    const user = userEvent.setup()
    const { onMove } = renderMenu()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))
    await user.click(screen.getByTestId('Card.Move.To.Ready'))

    expect(onMove).toHaveBeenCalledWith({ columnId: 'col-ready' })
  })

  it('does nothing when a disabled entry is somehow selected', async () => {
    // Belt to the disabled attribute's braces: the handler re-reads the verdict rather than trusting
    // that the control it is attached to was unreachable. `onSelect` firing on a disabled Radix item
    // would otherwise post a move the workflow forbids.
    const user = userEvent.setup()
    const { onMove } = renderMenu()

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))
    await user.click(screen.getByTestId('Card.Move.To.Done'))

    expect(onMove).not.toHaveBeenCalled()
  })
})

describe('an epic', () => {
  const epic = aBoardIssueCard({
    key: 'PRJ-101',
    title: 'Checkout rebuild',
    typeName: 'Epic',
    typeLevel: 'EPIC',
    countsTowardCompletion: false,
    columnId: 'col-prog',
    status: PROGRESS,
    allowedTransitions: [],
  })

  it('gets no control at all, rather than a disabled menu of every column', async () => {
    // The trigger's absence is the point: there is no gesture, keyboard path or pointer path that
    // could succeed, so offering one that cannot is worse than offering none.
    renderMenu(epic)

    expect(screen.queryByRole('button', { name: 'Move PRJ-101' })).not.toBeInTheDocument()
  })

  it('still says why, in one sentence about the epic and not one per column', async () => {
    // D31 derives an epic's status from its stories, so `allowedTransitions` is empty whatever the
    // target — and a sentence naming a column would send the reader after a workflow rule that is not
    // the reason.
    renderMenu(epic)

    expect(screen.getByTestId('Card.Move.Immobile')).toHaveTextContent(
      /An epic's status is derived from its stories/,
    )
  })
})

describe('a caller without issue:write', () => {
  it('gets the trigger disabled with the permission’s own reason, not a hidden control', async () => {
    /*
      Disable-don't-hide, and the difference from the epic case above is which fact is missing. A
      workflow with no transition is configuration and the menu explains it per column; a missing
      permission is about the caller, so the trigger itself carries the sentence and the menu never
      opens.
    */
    render(
      <TestProviders client={createTestQueryClient()}>
        <MoveToMenu
          card={aBoardIssueCard({
            key: 'PRJ-777',
            columnId: 'col-backlog',
            status: BACKLOG,
            allowedTransitions: [READY],
          })}
          columns={COLUMNS}
          onMove={vi.fn()}
          disabled
          disabledReason="You need Edit issues in this project."
          testId="Denied.Move"
        />
      </TestProviders>,
    )

    const trigger = screen.getByRole('button', { name: 'Move PRJ-777' })
    expect(trigger).toBeDisabled()
    expect(trigger).toHaveAttribute('title', 'You need Edit issues in this project.')
  })
})

describe('the release column’s entries (037)', () => {
  const WORKING: IssueStatusRef = { id: 'st-work', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' }
  const FINISHED: IssueStatusRef = { id: 'st-fin', name: 'Done', kind: 'DONE', position: 2, role: 'DONE' }
  const BACKEND: BoardOpenRelease = { stackId: 'st-be', stackName: 'Backend', releaseId: 'r-be', version: '1.1.0' }
  const FRONTEND: BoardOpenRelease = { stackId: 'st-fe', stackName: 'Frontend', releaseId: 'r-fe', version: '2.0.0' }
  const BOARD = serverColumnsOf([
    { id: 'col-work', name: 'Working', position: 0, wipLimit: null, statuses: [WORKING], defaultStatusId: WORKING.id },
    { id: 'col-rel', name: 'In release', position: 1, wipLimit: null, statuses: [FINISHED], defaultStatusId: FINISHED.id },
  ])
  const working = (overrides = {}) =>
    aBoardIssueCard({ key: 'PRJ-5', columnId: 'col-work', status: WORKING, allowedTransitions: [FINISHED], ...overrides })

  function renderRelease(card: ReturnType<typeof working>, openReleases: BoardOpenRelease[]) {
    const onMove = vi.fn()
    render(
      <TestProviders client={createTestQueryClient()}>
        <MoveToMenu card={card} columns={BOARD} openReleases={openReleases} onMove={onMove} testId="Card.Move" />
      </TestProviders>,
    )
    return onMove
  }

  it('lists one In release entry per open release, and moves onto that group', async () => {
    const user = userEvent.setup()
    const onMove = renderRelease(working({ stack: { id: 'st-be', name: 'Backend' } }), [BACKEND, FRONTEND])

    await user.click(screen.getByRole('button', { name: 'Move PRJ-5' }))

    expect(screen.getByTestId('Card.Move.To.In release.Backend')).toHaveTextContent('In release — Backend 1.1.0')
    expect(screen.getByTestId('Card.Move.To.In release.Frontend')).toHaveTextContent('In release — Frontend 2.0.0')
    expect(screen.queryByTestId('Card.Move.To.In release.none')).toBeNull()

    await user.click(screen.getByTestId('Card.Move.To.In release.Backend'))
    expect(onMove).toHaveBeenCalledWith({ columnId: 'col-rel', group: 'st-be' })
  })

  it('adds No release for an unstacked card when there are several stacks, and it is the entry that asks', async () => {
    const user = userEvent.setup()
    const onMove = renderRelease(working(), [BACKEND, FRONTEND])

    await user.click(screen.getByRole('button', { name: 'Move PRJ-5' }))
    await user.click(screen.getByTestId('Card.Move.To.In release.none'))

    expect(onMove).toHaveBeenCalledWith({ columnId: 'col-rel', group: 'none' })
  })

  it('offers no No release entry with one stack: the server would tag the card', async () => {
    const user = userEvent.setup()
    renderRelease(working(), [BACKEND])

    await user.click(screen.getByRole('button', { name: 'Move PRJ-5' }))

    expect(screen.getByTestId('Card.Move.To.In release.Backend')).toBeInTheDocument()
    expect(screen.queryByTestId('Card.Move.To.In release.none')).toBeNull()
  })

  it('keeps the one plain In release entry when the project has no stack', async () => {
    const user = userEvent.setup()
    const onMove = renderRelease(working(), [])

    await user.click(screen.getByRole('button', { name: 'Move PRJ-5' }))
    await user.click(screen.getByTestId('Card.Move.To.In release'))

    expect(onMove).toHaveBeenCalledWith({ columnId: 'col-rel' })
  })

  it('says already here on every In release entry for a card that is in the column', async () => {
    const user = userEvent.setup()
    renderRelease(
      working({ columnId: 'col-rel', status: FINISHED, allowedTransitions: [WORKING], stack: { id: 'st-be', name: 'Backend' } }),
      [BACKEND, FRONTEND],
    )

    await user.click(screen.getByRole('button', { name: 'Move PRJ-5' }))

    expect(screen.getByTestId('Card.Move.To.In release.Backend')).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByTestId('Card.Move.To.In release.Frontend')).toHaveTextContent('already here')
  })
})

describe('Block… and Unblock (037, AC12)', () => {
  const MARK = { reason: 'Waiting on the provider', since: '2026-12-20T09:00:00Z', by: null }

  function renderBlockMenu(
    card: ReturnType<typeof aBoardIssueCard>,
    handlers: { onBlock?: () => void; onUnblock?: () => void },
  ) {
    render(
      <TestProviders client={createTestQueryClient()}>
        <MoveToMenu card={card} columns={COLUMNS} onMove={vi.fn()} {...handlers} testId="Card.Move" />
      </TestProviders>,
    )
  }

  const movable = (overrides = {}) =>
    aBoardIssueCard({
      key: 'PRJ-201',
      columnId: 'col-prog',
      status: PROGRESS,
      allowedTransitions: [READY],
      ...overrides,
    })

  it('offers Block… on a card with no mark, and calls onBlock', async () => {
    const user = userEvent.setup()
    const onBlock = vi.fn()
    const onUnblock = vi.fn()
    renderBlockMenu(movable(), { onBlock, onUnblock })

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))
    expect(screen.queryByRole('menuitem', { name: 'Unblock' })).toBeNull()
    await user.click(screen.getByRole('menuitem', { name: 'Block…' }))

    expect(onBlock).toHaveBeenCalledTimes(1)
    expect(onUnblock).not.toHaveBeenCalled()
  })

  it('offers Unblock, not Block…, on a card with the mark, and calls onUnblock', async () => {
    const user = userEvent.setup()
    const onBlock = vi.fn()
    const onUnblock = vi.fn()
    renderBlockMenu(movable({ blocked: MARK }), { onBlock, onUnblock })

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))
    expect(screen.queryByRole('menuitem', { name: 'Block…' })).toBeNull()
    await user.click(screen.getByRole('menuitem', { name: 'Unblock' }))

    expect(onUnblock).toHaveBeenCalledTimes(1)
    expect(onBlock).not.toHaveBeenCalled()
  })

  it.each([
    ['unmarked', {}],
    ['marked', { blocked: MARK }],
  ])('offers neither on a %s card in a done status', async (_name, extra) => {
    const user = userEvent.setup()
    renderBlockMenu(
      movable({ columnId: 'col-done', status: DONE, allowedTransitions: [PROGRESS], ...extra }),
      { onBlock: vi.fn(), onUnblock: vi.fn() },
    )

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))

    expect(screen.queryByRole('menuitem', { name: 'Block…' })).toBeNull()
    expect(screen.queryByRole('menuitem', { name: 'Unblock' })).toBeNull()
  })

  it('offers neither without handlers, as on the drag overlay’s copy', async () => {
    const user = userEvent.setup()
    renderBlockMenu(movable(), {})

    await user.click(screen.getByRole('button', { name: 'Move PRJ-201' }))

    expect(screen.queryByRole('menuitem', { name: 'Block…' })).toBeNull()
    expect(screen.queryByRole('menuitem', { name: 'Unblock' })).toBeNull()
  })
})
