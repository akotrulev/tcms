import type { DndContextProps } from '@dnd-kit/core'
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import type { BoardColumnConfig, BoardContents, IssueStatusRef, Stack } from '../../api/types'
import { toast } from '../../notifications/toast'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { heldPermissions } from '../../test/permissions'
import { openFilters } from '../../test/filters'
import { TestProviders } from '../../test/TestProviders'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aCardElsewhere,
  aCardMoveResult,
  aCompletion,
  aLinkedCasesSummary,
  aProjectWorkflow,
  aStack,
  anIssue,
  anIssueLabel,
  boardContents,
} from '../../test/fixtures'
import { ProjectBoardView } from './ProjectBoardView'

vi.mock('../../notifications/toast', () => ({ toast: vi.fn() }))

/**
 * `@dnd-kit` is real, wrapped only to keep the props the board gave it. jsdom has no layout, so a
 * pointer drag would exercise the library's geometry and find no droppable under it; what this file
 * needs is the board's own handler — what a drop on a given droppable id does — and calling
 * `onDragEnd` with the ids the screen registered is the part of a drag that is the board's.
 */
const dnd = vi.hoisted(() => ({ props: null as DndContextProps | null }))
vi.mock('@dnd-kit/core', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@dnd-kit/core')>()
  return {
    ...actual,
    DndContext: (props: DndContextProps) => {
      dnd.props = props
      return <actual.DndContext {...props} />
    },
  }
})

/**
 * `work-board.html` — and the five things a static render cannot show.
 *
 * 1. **A WIP breach is reported and the card stays put** (story B3). The mockup states the rule on
 *    the screen — *"The drop was accepted; the breach is the column's to show, not the card's to
 *    refuse"* — and a test asserting only the warning would pass on a board that refused the drop,
 *    which is the opposite behaviour.
 * 2. **A column at exactly its limit is not in breach.** The middle of the three WIP states, and the
 *    one an off-by-one turns into a permanent warning on every team that works to its limit.
 * 3. **A collapsed lane keeps its percentage** — *"Nothing is hidden from the counts, only from the
 *    screen"*.
 * 4. **The board is operable from the keyboard alone**, through the `⋮ Move to…` menu. Driven
 *    through the menu rather than a simulated `@dnd-kit` keyboard drag: the menu is the path a real
 *    keyboard user takes, and a jsdom drag would assert `@dnd-kit`'s behaviour instead of this
 *    screen's.
 * 5. **The "No epic" lane is last and is not an error**, and an epic whose lane header is already on
 *    screen does not also appear as a card in it (D-r, answered by this task).
 */

const BACKLOG: IssueStatusRef = { id: 'st-backlog', name: 'Backlog', kind: 'NOT_STARTED', position: 0, role: null }
const READY: IssueStatusRef = { id: 'st-ready', name: 'Ready', kind: 'NOT_STARTED', position: 1, role: null }
const PROGRESS: IssueStatusRef = { id: 'st-prog', name: 'In Progress', kind: 'IN_PROGRESS', position: 2, role: null }
const DONE: IssueStatusRef = { id: 'st-done', name: 'Done', kind: 'DONE', position: 3, role: null }

/**
 * A configured column — `board_column`'s shape, which is **not** `cardMove.ts`'s `BoardColumn`.
 *
 * Typed on its own line and spread over, never `as BoardColumnConfig`: that cast turns a new required
 * field on the contract into a runtime failure spread across every test in the file instead of one
 * compile error here.
 */
const column = (
  id: string,
  name: string,
  position: number,
  statuses: IssueStatusRef[],
  wipLimit: number | null = null,
): BoardColumnConfig => {
  const base: BoardColumnConfig = {
    id,
    name,
    position,
    wipLimit,
    statuses,
    defaultStatusId: statuses[0].id,
  }
  return base
}

const COLUMNS = [
  column('col-backlog', 'Backlog', 0, [BACKLOG]),
  column('col-ready', 'Ready', 1, [READY]),
  column('col-prog', 'In Progress', 2, [PROGRESS], 3),
  column('col-done', 'Done', 3, [DONE]),
]

function renderView(
  contents: BoardContents,
  columns = COLUMNS,
  route = '/projects/p1/work?view=board',
  held: Parameters<typeof heldPermissions>[0] = ['project:read', 'issue:write', 'project:settings'],
  stacks: Stack[] = [],
) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) {
      return heldPermissions(held)
    }
    // Anchored, so `/boards/b1/cards` is not caught by the configuration arm's prefix — the two
    // paths are one segment apart and this is exactly the collision the harness warns about.
    if (/^\/boards\/[^/]+$/.test(path)) return aBoardConfig({ id: 'b1', columns })
    if (/^\/boards\/[^/]+\/cards/.test(path)) return contents
    if (/^\/projects\/[^/]+\/workflow$/.test(path)) return aProjectWorkflow({ statuses: [BACKLOG, READY, PROGRESS, DONE] })
    if (/^\/projects\/[^/]+\/stacks$/.test(path)) return stacks
    if (/^\/projects\/[^/]+\/boards$/.test(path)) {
      return [aBoardSummary({ id: 'b1', name: 'Team board', swimlaneBy: contents.swimlaneBy })]
    }
    if (/^\/projects\/[^/]+\/labels$/.test(path)) return [anIssueLabel({ id: 'lab-1', name: 'checkout' })]
    if (/^\/projects\/[^/]+\/members$/.test(path)) return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)

  return render(
    <TestProviders client={createTestQueryClient()} route={route}>
      <Routes>
        <Route path="/projects/:projectId/work" element={<ProjectBoardView projectId="p1" />} />
      </Routes>
    </TestProviders>,
  )
}

const cellIn = (column: string, lane = 'none') =>
  screen.getByTestId(`ProjectBoard.Lane.${lane}.Cell.${column}`)

const headerOf = (column: string) => screen.getByTestId(`ProjectBoard.Column.${column}`)

beforeEach(() => {
  vi.restoreAllMocks()
  dnd.props = null
})

describe('the WIP limit', () => {
  it('shows a breach in the header and leaves the card in the column', async () => {
    /*
      Story B3: "the drop is accepted and the column header shows the breach". Four cards sit in a
      three-limit column and the server has reported the breach, which is the state a drop leaves
      behind — the drop itself is not replayed here because the move is not optimistic, so what is on
      screen after one is whatever the refetch returned.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [1, 2, 3, 4].map((n) =>
              aBoardIssueCard({
                key: `PRJ-${n}`,
                title: `Card ${n}`,
                columnId: 'col-prog',
                status: PROGRESS,
                allowedTransitions: [DONE],
              }),
            ),
          }),
        ],
        breaches: [{ columnId: 'col-prog', limit: 3, count: 4 }],
      }),
    )

    expect(await screen.findByTestId('ProjectBoard.Column.In Progress')).toBeInTheDocument()

    expect(within(headerOf('In Progress')).getByText(/4 \/ 3/)).toBeInTheDocument()
    expect(within(headerOf('In Progress')).getByText('over the limit')).toBeInTheDocument()
    // The other half, and the half that makes this test about B3 rather than about a warning: the
    // card is still in the column it was dropped into.
    expect(within(cellIn('In Progress')).getByText('Card 4')).toBeInTheDocument()
  })

  it('does not warn a column that is exactly at its limit', async () => {
    /*
      The middle of the three states. The comparison is the server's — presence in `breaches` — so
      what this pins is that the screen renders no warning of its own: an off-by-one here would put a
      permanent ⚠ on any team that actually works to its limit, and a warning that is always on is
      one nobody reads.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [1, 2, 3].map((n) =>
              aBoardIssueCard({ key: `PRJ-${n}`, columnId: 'col-prog', status: PROGRESS }),
            ),
          }),
        ],
        breaches: [],
      }),
    )

    expect(await screen.findByTestId('ProjectBoard.Column.In Progress')).toBeInTheDocument()

    expect(within(headerOf('In Progress')).getByText('3 / 3')).toBeInTheDocument()
    expect(within(headerOf('In Progress')).queryByText('over the limit')).not.toBeInTheDocument()
  })

  it('renders an em dash where a column has no limit at all', async () => {
    // Null is "no limit" and is not zero — the distinction `serverColumnsOf` holds and a `||`
    // collapses. A `0 / 0` here would read as a column nothing may enter.
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))

    expect(await screen.findByTestId('ProjectBoard.Column.Backlog')).toBeInTheDocument()
    expect(within(headerOf('Backlog')).getByTestId('ProjectBoard.Column.Backlog.Wip')).toHaveTextContent(
      '—',
    )
  })
})

describe('swimlanes', () => {
  const EPIC_LANES = boardContents({
    swimlaneBy: 'EPIC',
    lanes: [
      aBoardLane({
        key: 'PRJ-101',
        label: 'Checkout rebuild',
        completion: aCompletion({ percent: 70, basis: 'ESTIMATE', done: 7, total: 10 }),
        cards: [
          aBoardIssueCard({
            key: 'PRJ-201',
            title: 'Remember delivery address',
            columnId: 'col-backlog',
            status: BACKLOG,
            epicKey: 'PRJ-101',
            allowedTransitions: [READY],
          }),
        ],
      }),
      aBoardLane({
        key: null,
        label: 'No epic',
        completion: aCompletion({ percent: 40, basis: 'COUNT', done: 4, total: 10 }),
        cards: [
          aBoardIssueCard({
            key: 'PRJ-300',
            title: 'A stray bug',
            columnId: 'col-ready',
            status: READY,
            allowedTransitions: [PROGRESS],
          }),
        ],
      }),
    ],
  })

  it('keeps a collapsed lane’s percentage on screen', async () => {
    // The mockup states the rule: "Nothing is hidden from the counts — only from the screen." The
    // percentage is the lane's own `completion`, computed by the server over every card in it, so a
    // collapsed lane and an expanded one cannot disagree.
    renderView(EPIC_LANES)
    const user = userEvent.setup()

    expect(await screen.findByText('Remember delivery address')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Collapse the Checkout rebuild swimlane' }))

    expect(screen.queryByText('Remember delivery address')).not.toBeInTheDocument()
    expect(screen.getByTestId('ProjectBoard.Lane.PRJ-101.Percent')).toHaveTextContent('70%')
  })

  it('names the completion basis, so a percentage never changes meaning silently', async () => {
    // D8: an epic weighted by hours and one counted by heads are different measurements, and
    // `IssueCompletion.basis` is on the wire so the page can say which it got rather than infer it.
    renderView(EPIC_LANES)

    expect(await screen.findByTestId('ProjectBoard.Lane.PRJ-101.Basis')).toHaveTextContent(
      'by estimate',
    )
    expect(screen.getByTestId('ProjectBoard.Lane.none.Basis')).toHaveTextContent('by count · 4 of 10')
  })

  it('puts the no-epic lane last and does not style it as a problem', async () => {
    // The mockup: "a story without an epic is a normal story, not an error." The order is the
    // server's, so what this pins is that the screen does not re-sort it to the front.
    renderView(EPIC_LANES)

    await screen.findByText('Remember delivery address')

    const lanes = screen.getAllByRole('region', { name: /lane/i })
    expect(lanes.at(-1)).toHaveTextContent('No epic')
    expect(screen.getByTestId('ProjectBoard.Lane.none')).not.toHaveTextContent(/warning|error/i)
  })

  it('does not draw an epic twice when its own lane header is already on screen', async () => {
    /*
      D-r, answered by this task. An epic reaches the wire as a card — `allowedTransitions` being
      "empty for an Epic" has no meaning otherwise — and under EPIC grouping it has no epic above it,
      so the server files it in the catch-all lane. Drawing it there as well as drawing it as the
      band's own header states the same work twice in one view.
    */
    renderView({
      ...EPIC_LANES,
      lanes: [
        EPIC_LANES.lanes[0],
        {
          ...EPIC_LANES.lanes[1],
          cards: [
            ...EPIC_LANES.lanes[1].cards,
            aBoardIssueCard({
              key: 'PRJ-101',
              title: 'Checkout rebuild',
              typeName: 'Epic',
              typeLevel: 'EPIC',
              countsTowardCompletion: false,
              columnId: 'col-prog',
              status: PROGRESS,
              allowedTransitions: [],
            }),
          ],
        },
      ],
    })

    await screen.findByText('A stray bug')

    // The lane header is the epic's one appearance; the card is gone from the catch-all cell.
    expect(screen.getByTestId('ProjectBoard.Lane.PRJ-101.Link')).toHaveTextContent('Checkout rebuild')
    expect(
      within(cellIn('In Progress', 'none')).queryByText('Checkout rebuild'),
    ).not.toBeInTheDocument()
  })

  it('keeps an epic with no lane of its own visible, rather than deleting it from the board', async () => {
    // The other half of the same rule, and the reason the condition is presence of the lane rather
    // than the axis alone: an epic with no stories has no lane, so suppressing it unconditionally
    // would remove work from the board entirely.
    renderView(
      boardContents({
        swimlaneBy: 'EPIC',
        lanes: [
          aBoardLane({
            key: null,
            label: 'No epic',
            cards: [
              aBoardIssueCard({
                key: 'PRJ-900',
                title: 'An epic nobody has broken down',
                typeName: 'Epic',
                typeLevel: 'EPIC',
                countsTowardCompletion: false,
                columnId: 'col-backlog',
                status: BACKLOG,
                allowedTransitions: [],
              }),
            ],
          }),
        ],
      }),
    )

    expect(await screen.findByText('An epic nobody has broken down')).toBeInTheDocument()
  })
})

describe('the card face', () => {
  it('no longer says "not in %" on a spike: the card face dropped it (AC14)', async () => {
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              aBoardIssueCard({
                key: 'PRJ-209',
                title: 'Can we drop the legacy cart cookie?',
                typeName: 'Spike',
                countsTowardCompletion: false,
                columnId: 'col-backlog',
                status: BACKLOG,
              }),
            ],
          }),
        ],
      }),
    )

    const card = await screen.findByTestId('ProjectBoard.Lane.none.Cell.Backlog.Card.PRJ-209')
    expect(within(card).queryByText('not in %')).toBeNull()
  })

  it('carries the face AC14 lists — labels, sub-task progress, due date and assignee — and no estimate', async () => {
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              aBoardIssueCard({
                key: 'PRJ-121',
                title: 'One-page address entry',
                columnId: 'col-prog',
                status: PROGRESS,
                labels: [anIssueLabel({ id: 'lab-1', name: 'checkout' })],
                subtaskDone: 3,
                subtaskTotal: 5,
                estimateHours: 12,
                dueDate: '2026-08-28',
                overdue: true,
                assignee: {
                  id: 'u1',
                  displayName: 'Dana Petrov',
                  email: 'dana@acme.test',
                },
              }),
            ],
          }),
        ],
        breaches: [],
      }),
    )

    const card = await screen.findByTestId('ProjectBoard.Lane.none.Cell.In Progress.Card.PRJ-121')
    expect(within(card).getByText('checkout')).toBeInTheDocument()
    expect(within(card).getByTestId(/Subtasks$/)).toHaveTextContent('3/5 sub-tasks')
    expect(within(card).queryByText('12h')).toBeNull()
    // The overdue date is a word plus a date, never a colour alone — and the name is on the avatar
    // for a screen reader rather than only in its initials.
    expect(within(card).getByTestId(/Due$/)).toHaveTextContent('overdue 2026-08-28')
    expect(within(card).getByText('Dana Petrov')).toBeInTheDocument()
  })

  it('draws none of the four things the mockup shows and this build has no field for', async () => {
    /*
      D-f. The `AI` tag (`issue.agent_eligible`, M5), the `PR #482` badge (M5's forge adapter) and
      logged hours (M6) are absent, and so is the mockup's `TC-311 failed` result badge. The mockup
      draws the finished product; drawing any of them now needs a field nothing writes.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              aBoardIssueCard({ key: 'PRJ-124', title: 'Address validation', columnId: 'col-prog', status: PROGRESS }),
            ],
          }),
        ],
      }),
    )

    await screen.findByText('Address validation')

    expect(screen.queryByText('AI')).not.toBeInTheDocument()
    expect(screen.queryByText(/^PR #/)).not.toBeInTheDocument()
    expect(screen.queryByText(/logged/i)).not.toBeInTheDocument()
    expect(screen.queryByText(/AI-eligible/)).not.toBeInTheDocument()
  })
})

describe('keyboard parity with the pointer', () => {
  it('moves a card between columns with the keyboard alone', async () => {
    /*
      B3's non-functional requirement — *"Every board action is reachable from the keyboard,
      including moving a card between columns"* — and WCAG 2.2 Dragging Movements (2.5.7).

      Tested through the MENU rather than through a simulated `@dnd-kit` keyboard drag: the menu is
      the path a real keyboard user takes, and a jsdom drag would assert `@dnd-kit`'s behaviour
      instead of this screen's. The Tab steps from the card's drag handle, past the title, are what prove the trigger is
      in the tab order; everything after it is keys only.

      Radix skips a disabled item in the roving order, so opening focuses the first LEGAL column —
      Ready — and one ArrowDown reaches In Progress. That is also the assertion that the disabled
      entries are not merely styled: a focus that landed on Backlog would fail here.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              aBoardIssueCard({
                key: 'PRJ-201',
                title: 'Remember delivery address',
                columnId: 'col-backlog',
                status: BACKLOG,
                allowedTransitions: [READY, PROGRESS],
              }),
            ],
          }),
        ],
      }),
    )
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()

    const card = await screen.findByTestId('ProjectBoard.Lane.none.Cell.Backlog.Card.PRJ-201')
    within(card).getByTestId(/DragHandle$/).focus()
    await user.tab()
    expect(within(card).getByTestId(/Title$/)).toHaveFocus()
    await user.tab()
    expect(screen.getByRole('button', { name: 'Move PRJ-201' })).toHaveFocus()

    await user.keyboard('{Enter}')
    await user.keyboard('{ArrowDown}{Enter}')

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/boards/b1/cards/PRJ-201/move',
        { toColumnId: 'col-prog' },
        expect.anything(),
      ),
    )
  })

  it('says in the foot line that dragging is never the only way, and draws no banner', async () => {
    /*
      023 D16. The sentence moved from a banner above the board to the line under it: WCAG needs the
      single-pointer alternative to exist (the card's menu), not 50px of chrome above every board.
    */
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))

    const foot = await screen.findByTestId('ProjectBoard.Count')
    expect(foot).toHaveTextContent('0 cards shown')
    expect(foot).toHaveTextContent('Move to…')
    expect(foot).toHaveTextContent('dragging is never the only way')
    expect(screen.queryByTestId('ProjectBoard.KeyboardNote')).toBeNull()
  })
})

describe('the filter', () => {
  it('reads the board’s own parameter set out of the URL and offers each applied one for removal', async () => {
    /*
      D-v: `BoardFilters` is not `IssueFilters`. A `level` arriving from the Table view gets a chip
      but no picker — a reader who narrowed there and switched here must be able to see and remove
      it, or they stare at an empty board with no way off it (D34).
    */
    renderView(
      boardContents({
        lanes: [aBoardLane({ cards: [aBoardIssueCard({ key: 'PRJ-1', columnId: 'col-backlog', status: BACKLOG })] })] }),
      COLUMNS,
      '/projects/p1/work?view=board&labelId=lab-1&level=STORY',
    )

    /*
      Waited for rather than read once: a chip falls back to the raw id until the label list lands, so
      the first render legitimately says `Label · lab-1`. Asserting on that first paint would pin the
      fallback and pass on a screen that never resolves the name.
    */
    await waitFor(() =>
      expect(screen.getByTestId('ProjectBoard.Filters.Applied.label:lab-1')).toHaveTextContent(
        'Label · checkout',
      ),
    )
    expect(screen.getByTestId('ProjectBoard.Filters.Applied.level:STORY')).toHaveTextContent(
      'Level · Story level',
    )
    // Trello's semantics, rendered rather than assumed: OR within a category, AND across them.
    await openFilters(userEvent.setup(), 'ProjectBoard.Filters')
    expect(screen.getByTestId('ProjectBoard.Filters.Summary')).toHaveTextContent(
      /any of the values within a filter, and every filter together/,
    )
  })

  it('sends the filter to the cards endpoint and not to the configuration one', async () => {
    // The two reads have two keys and two lifetimes (D-h/D-u). A filter reaching `/boards/{id}` would
    // re-fetch the column layout on every chip and relayout the board under the reader's hand.
    /*
      One card, deliberately: a filtered board with none of them is the `no-filter-match` state, which
      replaces the columns with the way back off it — so a column header would be absent for a reason
      that has nothing to do with what this test is about.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [aBoardIssueCard({ key: 'PRJ-1', columnId: 'col-backlog', status: BACKLOG })],
          }),
        ],
      }),
      COLUMNS,
      '/projects/p1/work?view=board&labelId=lab-1&assigneeId=u1',
    )

    await screen.findByTestId('ProjectBoard.Column.Backlog')

    const paths = vi.mocked(api.get).mock.calls.map(([path]) => path as string)
    expect(paths).toContain('/boards/b1/cards?labelId=lab-1&assigneeId=u1')
    expect(paths).toContain('/boards/b1')
  })
})

describe('the board’s own controls', () => {
  it('changes the grouping by rewriting the board, carrying its columns back unchanged', async () => {
    /*
      Grouping is the board's `swimlaneBy` (B3: "the board reloads"), so it is a `PATCH` and it costs
      `project:settings`. `BoardInput.columns` is a **replacement**, so the round-trip has to be
      faithful: every column keeps its id, which is what makes this a grouping change rather than a
      column rebuild.
    */
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))
    const patch = vi
      .spyOn(api, 'patch')
      .mockResolvedValue(aBoardConfig({ id: 'b1', columns: COLUMNS, swimlaneBy: 'EPIC' }) as never)
    const user = userEvent.setup()

    /*
      **Re-queried inside `waitFor`, not held across it.** `PermissionGate` renders its denied branch
      inside a `<span role="none">` anchor and drops the anchor when the verdict lands, which remounts
      the control — so a node captured before the verdict is a detached element that stays disabled
      forever. `ArchiveProject.test.tsx` carries the same comment for the same five wasted minutes.
    */
    await waitFor(() => expect(screen.getByTestId('ProjectBoard.GroupBy')).toBeEnabled())
    await user.click(screen.getByTestId('ProjectBoard.GroupBy'))
    await user.click(await screen.findByTestId('ProjectBoard.GroupBy.EPIC'))

    await waitFor(() =>
      expect(patch).toHaveBeenCalledWith(
        '/boards/b1',
        expect.objectContaining({
          name: 'Team board',
          swimlaneBy: 'EPIC',
          columns: COLUMNS.map((entry) => ({
            id: entry.id,
            name: entry.name,
            wipLimit: entry.wipLimit ?? null,
            statusIds: entry.statuses.map((status) => status.id),
            defaultStatusId: entry.defaultStatusId,
          })),
        }),
        expect.anything(),
      ),
    )
  })

  it('names the grouping on its trigger, and carries the footnote in its menu', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))
    const user = userEvent.setup()

    await waitFor(() => expect(screen.getByTestId('ProjectBoard.GroupBy')).toBeEnabled())
    expect(screen.getByTestId('ProjectBoard.GroupBy')).toHaveTextContent('Group: No swimlanes')

    await user.click(screen.getByTestId('ProjectBoard.GroupBy'))
    expect(await screen.findByText('Changes this board for everyone.')).toBeInTheDocument()
  })

  it('has no top row any more: no select, no Configure button, no keyboard banner', async () => {
    /*
      023 §6.2. Configure boards is the picker's last item; the keyboard sentence is the foot line.
    */
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))

    await screen.findByTestId('ProjectBoard.Count')
    expect(screen.queryByLabelText('Group by')).toBeNull()
    expect(screen.queryByTestId('ProjectBoard.Configure')).toBeNull()
    expect(screen.queryByTestId('ProjectBoard.KeyboardNote')).toBeNull()
  })

  it('disables Group with its reason for a caller without project:settings, rather than hiding it', async () => {
    renderView(
      boardContents({ lanes: [aBoardLane({ cards: [] })] }),
      COLUMNS,
      '/projects/p1/work?view=board',
      ['project:read'],
    )

    await waitFor(() => {
      const trigger = screen.getByTestId('ProjectBoard.GroupBy')
      expect(trigger).toBeDisabled()
      expect(trigger).toHaveAttribute('title')
    })
  })
})

describe('the three reads fail separately', () => {
  it('keeps the grouping control and the filter strip when the cards read fails', async () => {
    /*
      `DataRegion`'s rule, and the reason there are three of them here rather than one: a failed cards
      read must not unmount the controls the reader needs in order to change the query and retry.
    */
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    // The subject: the cards endpoint answers 500 while the board and its configuration load.
    drivingAFailedRead()

    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(['project:read'])
      if (/^\/boards\/[^/]+$/.test(path)) return aBoardConfig({ id: 'b1', columns: COLUMNS })
      if (/^\/boards\/[^/]+\/cards/.test(path)) throw new Error('cards are down')
      if (/^\/projects\/[^/]+\/workflow$/.test(path)) return aProjectWorkflow({ statuses: [BACKLOG, READY, PROGRESS, DONE] })
      if (/^\/projects\/[^/]+\/stacks$/.test(path)) return []
      if (/^\/projects\/[^/]+\/boards$/.test(path)) return [aBoardSummary({ id: 'b1' })]
      if (/^\/projects\/[^/]+\/labels$/.test(path)) return []
      if (/^\/projects\/[^/]+\/members$/.test(path)) return []
      throw new Error(`unmocked read: ${path}`)
    }) as never)

    render(
      <TestProviders client={createTestQueryClient()} route="/projects/p1/work?view=board">
        <Routes>
          <Route path="/projects/:projectId/work" element={<ProjectBoardView projectId="p1" />} />
        </Routes>
      </TestProviders>,
    )

    expect(await screen.findByTestId('ProjectBoard.Content.Error')).toBeInTheDocument()
    /*
      ~~The board picker.~~ → **retired by 021 D-f** — the project's boards are the Work strip's
      picker now. The `Group` control is the one that took its place above the region, and the
      property under test is unchanged: a failed cards read empties the board without unmounting the
      controls the reader needs in order to change the query and retry.
    */
    expect(screen.getByTestId('ProjectBoard.GroupBy')).toBeInTheDocument()
    expect(screen.getByTestId('ProjectBoard.Filters')).toBeInTheDocument()
  })
})

/**
 * 021 §2.5–§2.8 — the shape a static render cannot show, and the rules that can be *wrong*.
 *
 * The grouping itself is `laneRows.test.ts`'s; what is asserted here is that the board draws what
 * that division decided, in one grid, with the headers once — and the three card behaviours §2.7
 * and §2.8 add.
 */

const BLOCKED: IssueStatusRef = {
  id: 'st-blocked',
  name: 'Blocked',
  kind: 'IN_PROGRESS',
  position: 4,
  role: null,
}

/** §2.4's shape in miniature: a grooming board (two not-started columns) with a claimed `Done`. */
const PM_COLUMNS = [
  column('col-backlog', 'Backlog', 0, [BACKLOG]),
  column('col-ready', 'Ready', 1, [READY]),
  column('col-done', 'Done', 2, [DONE]),
  column('col-blocked', 'Blocked', 3, [BLOCKED]),
]

/** One epic, one card-story, and one story whose task is a card here. */
function epicLane() {
  return boardContents({
    swimlaneBy: 'EPIC',
    lanes: [
      aBoardLane({
        key: 'PRJ-100',
        label: 'Checkout redesign',
        cards: [
          aBoardIssueCard({ key: 'PRJ-150', title: 'Guest order lookup', columnId: 'col-backlog', status: BACKLOG }),
          aBoardIssueCard({
            key: 'PRJ-118',
            title: 'Guest checkout',
            columnId: 'col-ready',
            status: READY,
            subtaskDone: 0,
            subtaskTotal: 4,
          }),
          aBoardIssueCard({
            key: 'PRJ-119',
            title: 'Guest form fields',
            typeLevel: 'TASK',
            columnId: 'col-ready',
            status: READY,
            parentKey: 'PRJ-118',
          }),
        ],
      }),
      aBoardLane({
        key: null,
        label: 'No epic',
        cards: [
          aBoardIssueCard({
            key: 'PRJ-100',
            title: 'Checkout redesign',
            typeLevel: 'EPIC',
            columnId: 'col-ready',
            status: READY,
            parentKey: null,
            allStoriesDone: true,
            subtaskTotal: 8,
          }),
        ],
      }),
    ],
  })
}

describe('an epic lane (021 §2.5)', () => {
  it('draws the column headers once, above the lanes', async () => {
    renderView(epicLane(), PM_COLUMNS)

    // Two lanes on screen, and still one header per column — render note 18: repeating them would
    // repeat one project-wide WIP breach per lane.
    expect(await screen.findAllByTestId('ProjectBoard.Column.Ready')).toHaveLength(1)
    expect(screen.getAllByRole('region', { name: /lane/i })).toHaveLength(2)
  })

  it('puts the epic card in its own lane’s band, in its own status column', async () => {
    /*
      R10, and it is a re-file the client makes: an epic has no epic above it, so the server groups
      it into the catch-all lane whatever its status is. Drawing it there as well as drawing its
      lane header states the same work twice in one view.
    */
    renderView(epicLane(), PM_COLUMNS)

    expect(
      await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Cell.Ready.Card.PRJ-100'),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectBoard.Lane.none.Cell.Ready.Card.PRJ-100')).toBeNull()
  })

  it('gives a story a sub-bar row only when its tasks are cards here, and never a card-story', async () => {
    renderView(epicLane(), PM_COLUMNS)

    const row = await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118')
    // `done/total` is the story's own figure, not a count of what is on screen: a board claims a
    // subset, so three of these four tasks are legitimately on another board.
    expect(within(row).getByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118.Tasks')).toHaveTextContent(
      '0/4 tasks',
    )
    expect(
      screen.getByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118.Cell.Ready.Card.PRJ-119'),
    ).toBeInTheDocument()

    // The story heads a row, so it is NOT also a card in the band…
    expect(screen.queryByTestId('ProjectBoard.Lane.PRJ-100.Cell.Ready.Card.PRJ-118')).toBeNull()
    // …and the card-story with no tasks here is a card and gets no row at all.
    expect(
      screen.getByTestId('ProjectBoard.Lane.PRJ-100.Cell.Backlog.Card.PRJ-150'),
    ).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-150')).toBeNull()
  })

  it('registers no drop target under a collapsed sub-bar', async () => {
    // The existing collapsed-lane rule, now with a second thing it applies to: stepping into a band
    // a card cannot land in is a dead end the reader has to learn.
    const user = userEvent.setup()
    renderView(epicLane(), PM_COLUMNS)

    await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118')
    await user.click(screen.getByRole('button', { name: 'Collapse PRJ-118' }))

    expect(screen.queryByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118.Cell.Ready')).toBeNull()
    // The sub-bar itself stays — a collapsed row is a row you can open.
    expect(screen.getByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118')).toBeInTheDocument()
  })

  it('says the epic is not on this board when the board does not claim its status', async () => {
    /*
      `18-pm-board.html` reads `Refining · epic on Dev board →`. The board cannot name the board:
      `BoardLane` carries no status, and an epic whose status this board does not claim is not in the
      payload at all — `BoardCardService` skips it before the lanes are built. So the honest sentence
      names the epic, and the gap is recorded in the plan rather than papered over with a guess.
    */
    const contents = epicLane()
    renderView(
      boardContents({ swimlaneBy: 'EPIC', lanes: [contents.lanes[0]] }),
      PM_COLUMNS,
    )

    expect(await screen.findByTestId('ProjectBoard.Lane.PRJ-100.EpicElsewhere')).toHaveTextContent(
      'epic not on this board',
    )
  })
})

describe('the release column (037, S1, AC7, AC9)', () => {
  const TODO: IssueStatusRef = { id: 'st-todo', name: 'To do', kind: 'NOT_STARTED', position: 0, role: 'TO_DO' }
  const WORKING: IssueStatusRef = { id: 'st-work', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' }
  const REVIEW: IssueStatusRef = { id: 'st-rev', name: 'In review', kind: 'IN_PROGRESS', position: 2, role: 'IN_REVIEW' }
  const SHIPPED: IssueStatusRef = { id: 'st-rel', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' }
  const BUILDING = [
    column('col-todo', 'To do', 0, [TODO]),
    column('col-work', 'Working', 1, [WORKING]),
    column('col-review', 'In review', 2, [REVIEW]),
    column('col-rel', 'In release', 3, [SHIPPED]),
  ]
  const BACKEND = { stackId: 'st-be', stackName: 'Backend', releaseId: 'rel-be', version: '1.1.0' }
  const FRONTEND = { stackId: 'st-fe', stackName: 'Frontend', releaseId: 'rel-fe', version: '2.0.0' }
  const TWO_STACKS = [aStack({ id: 'st-be', name: 'Backend' }), aStack({ id: 'st-fe', name: 'Frontend' })]

  const todoCard = (overrides: Partial<ReturnType<typeof aBoardIssueCard>> = {}) =>
    aBoardIssueCard({
      key: 'PRJ-1',
      title: 'Fix login',
      columnId: 'col-todo',
      status: TODO,
      allowedTransitions: [WORKING, SHIPPED],
      ...overrides,
    })
  const shipped = (key: string, stack: { id: string; name: string } | null) =>
    aBoardIssueCard({
      key,
      title: `Shipped ${key}`,
      columnId: 'col-rel',
      status: SHIPPED,
      stack,
      releaseState: stack ? 'IN' : null,
      releaseVersion: stack ? '1.1.0' : null,
      allowedTransitions: [WORKING],
    })
  const board = (cards: ReturnType<typeof aBoardIssueCard>[], extra: Parameters<typeof boardContents>[0] = {}) =>
    boardContents({ lanes: [aBoardLane({ cards })], openReleases: [BACKEND, FRONTEND], ...extra })
  const showBoard = (contents: ReturnType<typeof boardContents>, stacks: Stack[] = TWO_STACKS) =>
    renderView(contents, BUILDING, '/projects/p1/work?view=board', undefined, stacks)

  const drop = async (key: string, over: string) => {
    await waitFor(() => expect(dnd.props).not.toBeNull())
    await act(async () => {
      dnd.props?.onDragEnd?.({ active: { id: key }, over: { id: over } } as never)
    })
  }

  beforeEach(() => {
    vi.mocked(toast).mockClear()
  })

  it('draws one group per open release headed “<stack> <version>”, an empty one included, and no No release without cards', async () => {
    showBoard(board([shipped('PRJ-9', { id: 'st-be', name: 'Backend' })]))

    const backend = await screen.findByTestId('ProjectBoard.Group.st-be')
    expect(backend).toHaveAccessibleName('Backend 1.1.0')
    expect(within(backend).getByTestId('ProjectBoard.Group.st-be.Count')).toHaveTextContent('1')
    expect(within(backend).getByText('Shipped PRJ-9')).toBeInTheDocument()
    const frontend = screen.getByTestId('ProjectBoard.Group.st-fe')
    expect(frontend).toHaveAccessibleName('Frontend 2.0.0')
    expect(within(frontend).getByTestId('ProjectBoard.Group.st-fe.Empty')).toHaveTextContent('Nothing yet')
    expect(screen.queryByTestId('ProjectBoard.Group.none')).toBeNull()
  })

  it('draws No release for done work in no release, beside the groups', async () => {
    showBoard(board([shipped('PRJ-8', null)]))

    const none = await screen.findByTestId('ProjectBoard.Group.none')
    expect(none).toHaveAccessibleName('No release')
    expect(within(none).getByText('Shipped PRJ-8')).toBeInTheDocument()
  })

  it('has only No release when the project has no stack', async () => {
    showBoard(board([shipped('PRJ-8', null)], { openReleases: [] }), [])

    await screen.findByTestId('ProjectBoard.Group.none')
    expect(screen.getAllByRole('group', { name: /release|No release/i })).toHaveLength(1)
  })

  it('draws the groups inside each swimlane’s cell, holding only that lane’s cards', async () => {
    showBoard(
      boardContents({
        swimlaneBy: 'EPIC',
        openReleases: [BACKEND, FRONTEND],
        lanes: [
          aBoardLane({ key: 'PRJ-100', label: 'Checkout', cards: [shipped('PRJ-9', { id: 'st-be', name: 'Backend' })] }),
          aBoardLane({ key: 'PRJ-200', label: 'Search', cards: [shipped('PRJ-7', { id: 'st-fe', name: 'Frontend' })] }),
        ],
      }),
    )

    const first = await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Group.st-be')
    expect(within(first).getByText('Shipped PRJ-9')).toBeInTheDocument()
    expect(within(screen.getByTestId('ProjectBoard.Lane.PRJ-100.Group.st-fe')).queryByText(/Shipped/)).toBeNull()
    expect(
      within(screen.getByTestId('ProjectBoard.Lane.PRJ-200.Group.st-fe')).getByText('Shipped PRJ-7'),
    ).toBeInTheDocument()
  })

  it('draws no group on a board with no column claiming the DONE role', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))

    await screen.findByTestId('ProjectBoard.Column.Backlog')
    expect(screen.queryAllByTestId(/\.Group\./)).toHaveLength(0)
  })

  describe('Cut in a group’s head (041, S3)', () => {
    const MANAGER: Parameters<typeof heldPermissions>[0] = ['project:read', 'issue:write', 'release:cut']
    const backendCard = () => shipped('PRJ-9', { id: 'st-be', name: 'Backend' })
    const showManagers = (contents: ReturnType<typeof boardContents>, route = '/projects/p1/work?view=board') =>
      renderView(contents, BUILDING, route, MANAGER, TWO_STACKS)
    const cutIn = async (group: string) =>
      within(await screen.findByTestId(group)).findByTestId('ProjectBoard.CutButton')

    it('links each stack with work in release to its release’s cut page', async () => {
      showManagers(board([backendCard()]))

      expect(await cutIn('ProjectBoard.Group.st-be')).toHaveAttribute(
        'href',
        '/projects/p1/releases/rel-be/cut',
      )
    })

    it('is disabled, and says why, where the stack has nothing in release', async () => {
      showManagers(board([backendCard()]))

      const frontend = await cutIn('ProjectBoard.Group.st-fe')

      expect(frontend).toBeDisabled()
      expect(frontend).toHaveAccessibleDescription('Nothing to cut')
    })

    it('stays a link in a lane with nothing while another lane holds the stack’s work', async () => {
      showManagers(
        boardContents({
          swimlaneBy: 'EPIC',
          openReleases: [BACKEND],
          lanes: [
            aBoardLane({ key: 'PRJ-100', label: 'Checkout', cards: [backendCard()] }),
            aBoardLane({ key: 'PRJ-200', label: 'Search', cards: [] }),
          ],
        }),
      )

      expect(await cutIn('ProjectBoard.Lane.PRJ-200.Group.st-be')).toHaveAttribute('href')
    })

    it('stays a link under a filter, where an empty group may only be a hidden one', async () => {
      showManagers(board([backendCard()]), '/projects/p1/work?view=board&priority=HIGH')

      expect(await cutIn('ProjectBoard.Group.st-fe')).toHaveAttribute('href')
    })

    it('is not drawn for a caller without release:cut', async () => {
      showBoard(board([backendCard()]))

      await screen.findByTestId('ProjectBoard.Group.st-be')

      expect(screen.queryByTestId('ProjectBoard.CutButton')).not.toBeInTheDocument()
    })
  })

  it('puts one In progress heading over Working and In review, and none over a lone in-progress column', async () => {
    showBoard(board([]))
    expect(await screen.findByTestId('ProjectBoard.InProgress')).toHaveTextContent('In progress')
  })

  it('draws no In progress heading when only one column is in progress', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }), [
      column('col-todo', 'To do', 0, [TODO]),
      column('col-work', 'Working', 1, [WORKING]),
      column('col-rel', 'In release', 2, [SHIPPED]),
    ])

    await screen.findByTestId('ProjectBoard.Column.Working')
    expect(screen.queryByTestId('ProjectBoard.InProgress')).toBeNull()
  })

  it('J1: Move to → In release — Backend 1.1.0 sends the move with the stack of an untagged card', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()
    showBoard(board([todoCard()]))

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-1' }))
    await user.click(await screen.findByRole('menuitem', { name: /In release — Backend 1\.1\.0/ }))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/boards/b1/cards/PRJ-1/move',
        { toColumnId: 'col-rel', stackId: 'st-be' },
        expect.anything(),
      ),
    )
  })

  it('J1: a drag onto the stack’s group moves a tagged card with no stackId and no notice', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    showBoard(board([todoCard({ stack: { id: 'st-be', name: 'Backend' } })]))
    await screen.findByTestId('ProjectBoard.Group.st-be')

    await drop('PRJ-1', 'col-rel||none@st-be')

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/boards/b1/cards/PRJ-1/move', { toColumnId: 'col-rel' }, expect.anything()),
    )
    expect(toast).not.toHaveBeenCalled()
  })

  it('tells the person where a tagged card went when it is dropped on another stack’s group (OQ1)', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    showBoard(board([todoCard({ stack: { id: 'st-be', name: 'Backend' } })]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none@st-fe')

    await waitFor(() =>
      expect(toast).toHaveBeenCalledWith('PRJ-1 belongs to Backend, so it went to Backend 1.1.0.', { variant: 'info' }),
    )
    expect(post).toHaveBeenCalledWith('/boards/b1/cards/PRJ-1/move', { toColumnId: 'col-rel' }, expect.anything())
  })

  it('drops an untagged card on a group and sends that stack', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none@st-fe')

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/boards/b1/cards/PRJ-1/move',
        { toColumnId: 'col-rel', stackId: 'st-fe' },
        expect.anything(),
      ),
    )
  })

  it('J2: a drop on the column asks which stack, and Put in release sends the chosen one', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none')

    const dialog = await screen.findByTestId('PickStack.Dialog')
    expect(within(dialog).getByLabelText('Backend 1.1.0')).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Done without a release')).toBeInTheDocument()
    expect(screen.getByTestId('PickStack.ConfirmButton')).toBeDisabled()
    expect(post).not.toHaveBeenCalled()

    await user.click(within(dialog).getByLabelText('Frontend 2.0.0'))
    await user.click(screen.getByTestId('PickStack.ConfirmButton'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/boards/b1/cards/PRJ-1/move',
        { toColumnId: 'col-rel', stackId: 'st-fe' },
        expect.anything(),
      ),
    )
    await waitFor(() => expect(screen.queryByTestId('PickStack.Dialog')).toBeNull())
  })

  it('J2: Done without a release sends the move with no stackId', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none@none')
    await user.click(await screen.findByLabelText('Done without a release'))
    await user.click(screen.getByTestId('PickStack.ConfirmButton'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/boards/b1/cards/PRJ-1/move', { toColumnId: 'col-rel' }, expect.anything()),
    )
  })

  it('J2: Cancel sends nothing and the card stays where it was', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none')
    await user.click(await screen.findByTestId('PickStack.CancelButton'))

    await waitFor(() => expect(screen.queryByTestId('PickStack.Dialog')).toBeNull())
    expect(post).not.toHaveBeenCalled()
    expect(within(cellIn('To do')).getByText('Fix login')).toBeInTheDocument()
  })

  it('J2: Escape closes the dialog like Cancel and sends nothing', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    const user = userEvent.setup()
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none')
    await screen.findByTestId('PickStack.Dialog')
    await user.keyboard('{Escape}')

    await waitFor(() => expect(screen.queryByTestId('PickStack.Dialog')).toBeNull())
    expect(post).not.toHaveBeenCalled()
  })

  it('does not ask with one stack: the move goes straight through', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    showBoard(board([todoCard()], { openReleases: [BACKEND] }), [TWO_STACKS[0]])
    await screen.findByTestId('ProjectBoard.Group.st-be')

    await drop('PRJ-1', 'col-rel||none')

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/boards/b1/cards/PRJ-1/move', { toColumnId: 'col-rel' }, expect.anything()),
    )
    expect(screen.queryByTestId('PickStack.Dialog')).toBeNull()
  })

  it('refuses a drop the workflow forbids before any request, with the reason in the banner', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aCardMoveResult() as never)
    showBoard(board([todoCard({ allowedTransitions: [WORKING] })]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none@st-be')

    expect(await screen.findByTestId('ProjectBoard.RejectedMove')).toHaveTextContent(/can't move to In release/)
    expect(post).not.toHaveBeenCalled()
  })

  it('puts a refused move’s reason in the banner and leaves the card in its column (D24)', async () => {
    // The server's refusal is the subject of this test: the 409 names where the card can go.
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(409, 'Done is not reachable from To do. From To do it can go to Working.'),
    )
    showBoard(board([todoCard()]))
    await screen.findByTestId('ProjectBoard.Group.st-fe')

    await drop('PRJ-1', 'col-rel||none@st-be')

    expect(await screen.findByTestId('ProjectBoard.RejectedMove')).toHaveTextContent('it can go to Working')
    expect(within(cellIn('To do')).getByText('Fix login')).toBeInTheDocument()
  })

  it('draws the stack chip with two stacks, and not inside the card’s own group', async () => {
    showBoard(
      board([
        todoCard({ stack: { id: 'st-be', name: 'Backend' } }),
        shipped('PRJ-9', { id: 'st-be', name: 'Backend' }),
        shipped('PRJ-8', null),
      ]),
    )

    const waiting = await screen.findByTestId('ProjectBoard.Lane.none.Cell.To do.Card.PRJ-1')
    expect(within(waiting).getByTestId(/Stack$/)).toHaveTextContent('Backend')
    expect(within(screen.getByTestId('ProjectBoard.Group.st-be')).queryByTestId(/\.Stack$/)).toBeNull()
  })

  it('draws no stack chip when the project has one active stack (OQ16)', async () => {
    showBoard(board([todoCard({ stack: { id: 'st-be', name: 'Backend' } })]), [TWO_STACKS[0]])

    const waiting = await screen.findByTestId('ProjectBoard.Lane.none.Cell.To do.Card.PRJ-1')
    expect(within(waiting).queryByTestId(/Stack$/)).toBeNull()
  })

  it('ranks a release group ahead of the column cell it sits in when the pointer is inside both', async () => {
    showBoard(board([]))
    await screen.findByTestId('ProjectBoard.Group.st-be')
    await waitFor(() => expect(dnd.props?.collisionDetection).toBeDefined())

    const rect = { left: 0, top: 0, right: 100, bottom: 100, width: 100, height: 100 }
    const hits = dnd.props?.collisionDetection?.({
      active: null,
      collisionRect: rect,
      droppableRects: new Map([
        ['col-rel||none', rect],
        ['col-rel||none@st-be', rect],
      ]),
      droppableContainers: [{ id: 'col-rel||none' }, { id: 'col-rel||none@st-be' }] as never,
      pointerCoordinates: { x: 50, y: 50 },
    } as never)

    expect(hits?.map((hit) => hit.id)).toEqual(['col-rel||none@st-be', 'col-rel||none'])
  })
})

describe('the column header’s health row (023 D8)', () => {
  const inReady = (key: string, linkedCases: ReturnType<typeof aLinkedCasesSummary> | null) =>
    aBoardIssueCard({ key, columnId: 'col-ready', status: READY, linkedCases })

  it('with no board frame, sums the cards’ summaries, in the headline’s tone, with the blocked count and the per-link title', async () => {
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              inReady('PRJ-1', aLinkedCasesSummary({ total: 6, passing: 4, failing: 1, blocked: 1, notRun: 0 })),
              inReady('PRJ-2', aLinkedCasesSummary({ total: 4, passing: 4, failing: 0, blocked: 0, notRun: 0 })),
              inReady('PRJ-3', null),
            ],
          }),
        ],
      }),
    )

    const health = await screen.findByTestId('ProjectBoard.Column.Ready.Health')
    expect(health).toHaveTextContent('8/10 passing')
    expect(health).toHaveTextContent('1 blocked')
    expect(health).toHaveAttribute('title', expect.stringMatching(/counted once per card link/))
    expect(within(health).getByRole('img')).toHaveAccessibleName('8 passed, 1 failed, 1 blocked of 10')
  })

  it('draws no row for a column whose cards were all not served a summary', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [inReady('PRJ-1', null), inReady('PRJ-2', null)] })] }))

    await screen.findByTestId('ProjectBoard.Column.Ready')
    expect(screen.queryByTestId('ProjectBoard.Column.Ready.Health')).toBeNull()
  })

  it('draws no row when every card has no cases linked, rather than a 0/0', async () => {
    const none = aLinkedCasesSummary({ total: 0, passing: 0, failing: 0, blocked: 0, notRun: 0 })
    renderView(boardContents({ lanes: [aBoardLane({ cards: [inReady('PRJ-1', none)] })] }))

    await screen.findByTestId('ProjectBoard.Column.Ready')
    expect(screen.queryByTestId('ProjectBoard.Column.Ready.Health')).toBeNull()
  })

  it('reads 0/n run, never 0/n passing, when nothing in the column was executed', async () => {
    const unrun = aLinkedCasesSummary({ total: 3, passing: 0, failing: 0, blocked: 0, notRun: 3 })
    renderView(boardContents({ lanes: [aBoardLane({ cards: [inReady('PRJ-1', unrun)] })] }))

    const health = await screen.findByTestId('ProjectBoard.Column.Ready.Health')
    expect(health).toHaveTextContent('0/3 run')
    expect(health).not.toHaveTextContent('passing')
    expect(health).not.toHaveTextContent('blocked')
  })
})

describe('the + on a column (037, AC3, TP-031)', () => {
  const WORKING_DONE: IssueStatusRef = { ...DONE, role: 'DONE' }
  const WITH_RELEASE = [
    column('col-backlog', 'Backlog', 0, [BACKLOG]),
    column('col-prog', 'In Progress', 1, [PROGRESS]),
    column('col-done', 'Done', 2, [WORKING_DONE]),
  ]

  it('opens the new-issue form with the column’s default status', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }), WITH_RELEASE)

    const plus = await screen.findByTestId('ProjectBoard.Column.In Progress.Create')
    expect(plus).toHaveAttribute('href', '/projects/p1/work/new?statusId=st-prog')
    expect(plus).toHaveAccessibleName('Create an issue in In Progress')
    expect(screen.getByTestId('ProjectBoard.Column.Backlog.Create')).toHaveAttribute(
      'href',
      '/projects/p1/work/new?statusId=st-backlog',
    )
  })

  it('is absent on the In release column: no issue is created as done (OQ15)', async () => {
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }), WITH_RELEASE)

    await screen.findByTestId('ProjectBoard.Column.Done')
    expect(screen.queryByTestId('ProjectBoard.Column.Done.Create')).toBeNull()
    expect(screen.getAllByTestId(/\.Create$/)).toHaveLength(2)
  })

  it('is disabled with its reason for a caller without issue:write, rather than hidden', async () => {
    renderView(
      boardContents({ lanes: [aBoardLane({ cards: [] })] }),
      COLUMNS,
      '/projects/p1/work?view=board',
      ['project:read'],
    )

    const plus = await screen.findByTestId('ProjectBoard.Column.Backlog.Create')
    expect(plus).toBeDisabled()
    expect(plus).not.toHaveAttribute('href')
  })
})

describe('Blocked is a mark on the card (037, AC12)', () => {
  const blockedCard = () =>
    boardContents({
      lanes: [
        aBoardLane({
          cards: [
            aBoardIssueCard({
              key: 'PRJ-152',
              title: 'Payment intent for guests',
              columnId: 'col-prog',
              status: PROGRESS,
              blocked: { reason: 'Waiting on the provider', since: '2026-12-20T09:00:00Z', by: null },
              allowedTransitions: [READY],
            }),
          ],
        }),
      ],
    })

  it('keeps a blocked card in its own column, with the word and the reason', async () => {
    renderView(blockedCard())

    const mark = await screen.findByTestId('ProjectBoard.Card.PRJ-152.Blocked')
    expect(mark).toHaveTextContent('Blocked')
    expect(mark).toHaveTextContent('Waiting on the provider')
    expect(within(cellIn('In Progress')).getByTestId('ProjectBoard.Card.PRJ-152.Blocked')).toBe(mark)
  })

  const unblockedCard = () =>
    boardContents({
      lanes: [
        aBoardLane({
          cards: [
            aBoardIssueCard({
              key: 'PRJ-152',
              title: 'Payment intent for guests',
              columnId: 'col-prog',
              status: PROGRESS,
              allowedTransitions: [READY],
            }),
          ],
        }),
      ],
    })

  it('J3: Block… asks for a reason, posts it to the block endpoint and nothing else, and Unblock clears it', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'PRJ-152' }) as never)
    const user = userEvent.setup()
    renderView(unblockedCard())

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-152' }))
    await user.click(await screen.findByRole('menuitem', { name: 'Block…' }))

    const confirm = await screen.findByTestId('BlockDialog.ConfirmButton')
    expect(confirm).toBeDisabled()
    await user.type(screen.getByTestId('BlockDialog.ReasonInput'), 'Waiting on the provider')
    await user.click(confirm)

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/issues/PRJ-152/block',
        { reason: 'Waiting on the provider' },
        expect.anything(),
      ),
    )
    // No comment, no transition: one write, to one endpoint.
    expect(post).toHaveBeenCalledTimes(1)
    await waitFor(() => expect(screen.queryByTestId('BlockDialog.Dialog')).toBeNull())
  })

  it('J3: a blocked card’s menu offers Unblock, not Block…, and posts to the unblock endpoint', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'PRJ-152' }) as never)
    const user = userEvent.setup()
    renderView(blockedCard())

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-152' }))
    expect(screen.queryByRole('menuitem', { name: 'Block…' })).toBeNull()
    await user.click(await screen.findByRole('menuitem', { name: 'Unblock' }))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/issues/PRJ-152/unblock', undefined, expect.anything()),
    )
  })

  it('refreshes the board after a block, so the mark appears without a reload', async () => {
    vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'PRJ-152' }) as never)
    const user = userEvent.setup()
    renderView(unblockedCard())
    const get = vi.mocked(api.get)

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-152' }))
    await user.click(await screen.findByRole('menuitem', { name: 'Block…' }))
    await user.type(await screen.findByTestId('BlockDialog.ReasonInput'), 'Waiting')
    const before = get.mock.calls.filter(([path]) => /\/cards/.test(String(path))).length
    await user.click(screen.getByTestId('BlockDialog.ConfirmButton'))

    await waitFor(() =>
      expect(get.mock.calls.filter(([path]) => /\/cards/.test(String(path))).length).toBeGreaterThan(before),
    )
  })

  it('offers neither entry on a card in a done status', async () => {
    const user = userEvent.setup()
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [
              aBoardIssueCard({
                key: 'PRJ-9',
                columnId: 'col-done',
                status: DONE,
                allowedTransitions: [PROGRESS],
              }),
            ],
          }),
        ],
      }),
    )

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-9' }))
    await screen.findAllByRole('menuitem')
    expect(screen.queryByRole('menuitem', { name: 'Block…' })).toBeNull()
    expect(screen.queryByRole('menuitem', { name: 'Unblock' })).toBeNull()
  })

  it('shows a failed unblock in the board’s rejected-move banner', async () => {
    // The refused write is the subject.
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(403, 'You may not change this issue.', null, null, null, 'Forbidden'),
    )
    const user = userEvent.setup()
    renderView(blockedCard())

    await user.click(await screen.findByRole('button', { name: 'Move PRJ-152' }))
    await user.click(await screen.findByRole('menuitem', { name: 'Unblock' }))

    expect(await screen.findByTestId('ProjectBoard.RejectedMove')).toHaveTextContent(
      'You may not change this issue.',
    )
  })
})

describe('the Blocked filter (037, TP-051)', () => {
  it('is a chip in the strip, writes ?blocked=true, and sends it to the cards endpoint', async () => {
    const user = userEvent.setup()
    renderView(boardContents({ lanes: [aBoardLane({ cards: [] })] }))
    const get = vi.mocked(api.get)

    await openFilters(user, 'ProjectBoard.Filters')
    await user.click(await screen.findByTestId('ProjectBoard.Filter.Blocked'))

    await waitFor(() =>
      expect(get.mock.calls.some(([path]) => /\/cards\?.*blocked=true/.test(String(path)))).toBe(true),
    )
    expect(screen.getByTestId('ProjectBoard.Filter.Blocked')).toHaveAttribute('aria-pressed', 'true')
  })

  it('arrives from the URL and offers its own removal', async () => {
    const user = userEvent.setup()
    renderView(
      boardContents({ lanes: [aBoardLane({ cards: [] })] }),
      COLUMNS,
      '/projects/p1/work?view=board&blocked=true',
    )

    const filters = await screen.findByTestId('ProjectBoard.Filters')
    expect(within(filters).getByText('Blocked')).toBeInTheDocument()
    const get = vi.mocked(api.get)
    await waitFor(() =>
      expect(get.mock.calls.some(([path]) => /\/cards\?.*blocked=true/.test(String(path)))).toBe(true),
    )

    await user.click(within(filters).getByRole('button', { name: 'Remove Blocked' }))
    await waitFor(() => expect(within(screen.getByTestId('ProjectBoard.Filters')).queryByText('Blocked')).toBeNull())
  })
})

describe('what a story says about the other boards (021 §2.5–§2.6)', () => {
  it('names each board in a popover when a story’s not-shown set spans more than one', async () => {
    const user = userEvent.setup()
    renderView(
      boardContents({
        swimlaneBy: 'EPIC',
        lanes: [
          aBoardLane({
            key: 'PRJ-100',
            label: 'Checkout redesign',
            cards: [
              aBoardIssueCard({
                key: 'PRJ-118',
                columnId: 'col-ready',
                status: READY,
                elsewhere: [
                  aCardElsewhere({ boardId: 'b2', boardName: 'QA board', count: 1 }),
                  aCardElsewhere({ boardId: 'b3', boardName: 'PM board', count: 2 }),
                ],
              }),
              aBoardIssueCard({
                key: 'PRJ-119',
                typeLevel: 'TASK',
                parentKey: 'PRJ-118',
                columnId: 'col-ready',
                status: READY,
              }),
            ],
          }),
        ],
      }),
      PM_COLUMNS,
    )

    const link = await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118.Elsewhere')
    // The TOTAL, and never total-minus-shown: a status may sit on two boards, so "shown here" and
    // "elsewhere" legitimately overlap and the subtraction would double-count.
    expect(link).toHaveTextContent('3 on other boards')

    await user.click(link)
    const list = await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Row.PRJ-118.Elsewhere.List')
    expect(within(list).getByText('1 on QA board')).toBeInTheDocument()
    expect(within(list).getByText('2 on PM board')).toBeInTheDocument()
  })

  it('carries the readiness signals on a grooming board, and the epic’s nudge', async () => {
    /*
      §2.6. `readiness` is read off the board's SHAPE — two or more all-`NOT_STARTED` columns — and
      never off its name: a board is called whatever the project called it. `PM_COLUMNS` has
      `Backlog` and `Ready`, which is what selects it here and what leaves the four-column Dev
      fixture at the top of this file without signals.

      Three signals, not §2.6's four: `BoardIssueCard` carries no target release, so a `— release`
      chip would be a claim about a field the payload does not have.
    */
    renderView(epicLane(), PM_COLUMNS)

    const epicCard = await screen.findByTestId('ProjectBoard.Lane.PRJ-100.Cell.Ready.Card.PRJ-100')
    const signals = within(epicCard).getByTestId(
      'ProjectBoard.Lane.PRJ-100.Cell.Ready.Card.PRJ-100.Readiness',
    )
    expect(within(signals).getByText('AC')).toBeInTheDocument()
    expect(within(signals).getByText('estimate')).toBeInTheDocument()
    // An epic's third signal counts stories: it has no epic, and `— epic` on one would be a
    // permanent unfixable mark on every epic on the board.
    expect(within(signals).getByText('8 stories')).toBeInTheDocument()
    expect(within(signals).queryByText('release')).toBeNull()

    expect(
      within(epicCard).getByTestId('ProjectBoard.Lane.PRJ-100.Cell.Ready.Card.PRJ-100.AllStoriesDone'),
    ).toHaveTextContent('Every story under this epic is done.')
  })

  it('draws no readiness signals on a board that does not groom', async () => {
    /*
      One not-started column is a **queue**, not a set of grooming stages — `12-dev-board.html`
      draws no signals for that reason, and §2.4's Dev board is exactly this shape (`Ready to
      develop` alone). The rule is the board's shape and never its name; this is the assertion that
      would fail if somebody replaced it with a match on `'PM'`.
    */
    renderView(
      boardContents({
        lanes: [
          aBoardLane({
            cards: [aBoardIssueCard({ key: 'PRJ-1', columnId: 'col-ready', status: READY })],
          }),
        ],
      }),
      [
        column('col-ready', 'Ready', 0, [READY]),
        column('col-prog', 'In Progress', 1, [PROGRESS]),
        column('col-done', 'Done', 2, [DONE]),
      ],
    )

    const card = await screen.findByTestId('ProjectBoard.Lane.none.Cell.Ready.Card.PRJ-1')
    expect(
      within(card).queryByTestId('ProjectBoard.Lane.none.Cell.Ready.Card.PRJ-1.Readiness'),
    ).toBeNull()
  })
})
