/**
 * Plan 051, S4: each drawer tab loading, failed and empty, and the linking it offers. The paths
 * through a loaded story are `SprintBoardJourneys.test.tsx`.
 */
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { BoardContents, BoardIssueCard, Issue, Stack } from '../../api/types'
import type { DataRegionState } from '../../components/DataRegion'
import { TooltipProvider } from '../../components/ui'
import {
  aBoardIssueCard,
  aProofIssue,
  aReleaseProof,
  anAiJobPage,
  anAssistStatus,
  anIssue,
  anIssueTestCase,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { StoryDrawer } from './StoryDrawer'

const ARRIVES = { timeout: 20_000 }
const HANGS = Symbol('hangs')
const FAILS = Symbol('fails')

const read = <T,>(data: T | undefined, overrides: Partial<DataRegionState<T>> = {}): DataRegionState<T> => ({
  data,
  isPending: data === undefined,
  isError: false,
  error: null,
  ...overrides,
})

interface Answers {
  issue?: Issue | typeof HANGS | typeof FAILS
  comments?: typeof FAILS
  ai?: boolean
}

function open({
  card = aBoardIssueCard(),
  releaseId = 'rel1' as string | undefined,
  stacks = read<Stack[]>([]),
  board = read<BoardContents>(undefined),
  missing = false,
  answers = {} as Answers,
}: {
  card?: BoardIssueCard
  releaseId?: string
  stacks?: DataRegionState<Stack[]>
  board?: DataRegionState<BoardContents>
  missing?: boolean
  answers?: Answers
} = {}) {
  const answer = (value: unknown) => {
    if (value === HANGS) return new Promise(() => {})
    if (value === FAILS) throw new ApiError(500, 'The server failed.')
    return value
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    const bare = path.replace(/\?.*$/, '')
    if (bare === '/me/permissions') return heldPermissions(MEMBER_KEYS, {}, 'p1')
    if (bare === '/assist') return anAssistStatus({ enabled: answers.ai ?? false, models: [] })
    if (bare === '/releases/rel1/proof') {
      return aReleaseProof({ issues: [aProofIssue({ releaseState: 'IN' })] })
    }
    if (bare === '/issues/PRJ-1') return answer(answers.issue ?? anIssue({ description: '' }))
    if (bare === '/issues/PRJ-1/comments') return answer(answers.comments ?? [])
    if (bare === '/issues/PRJ-1/test-cases') return [anIssueTestCase()]
    if (bare === '/issues/PRJ-1/case-suggestions') return []
    if (bare === '/projects/p1/ai-proposals') return { items: [], total: 0, page: 0, size: 50 }
    if (bare === '/projects/p1/cases') return { items: [], total: 0, page: 0, size: 20, facets: [] }
    if (bare === '/projects/p1/ai-jobs') return anAiJobPage()
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const onClose = vi.fn()
  const user = userEvent.setup()
  render(
    <TooltipProvider>
      <TestProviders client={createTestQueryClient()} userId="u1">
        <StoryDrawer
          projectId="p1"
          issueKey="PRJ-1"
          board={board}
          card={missing ? undefined : card}
          releaseId={releaseId}
          stacks={stacks}
          onClose={onClose}
        />
      </TestProviders>
    </TooltipProvider>,
  )
  return { user, onClose }
}

describe('a story that is not on the board', () => {
  it('waits for the board before saying so', () => {
    open({ missing: true })

    expect(screen.getByTestId('StoryDrawer.Board.Loading')).toBeInTheDocument()
    expect(screen.queryByTestId('StoryDrawer.NotHere')).toBeNull()
  })

  it('says the board could not be read, not that the story is not on it', () => {
    open({
      missing: true,
      board: read<BoardContents>(undefined, { isPending: false, isError: true, error: new ApiError(500, 'Down.') }),
    })

    expect(screen.getByTestId('StoryDrawer.Board.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('StoryDrawer.NotHere')).toBeNull()
  })
})

describe('the Tests tab', () => {
  it('says a story with no linked case has none yet, and offers linking', async () => {
    const { user } = open()

    expect(await screen.findByTestId('StoryDrawer.Tests.Empty', undefined, ARRIVES)).toHaveTextContent(
      'No test case yet',
    )
    expect(screen.queryByTestId('StoryDrawer.RunButton')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Suggest cases' })).toBeNull()

    const link = screen.getByRole('button', { name: 'Link test cases' })
    await vi.waitFor(() => expect(link).toBeEnabled())
    await user.click(link)

    expect(await screen.findByRole('dialog', { name: 'Link test cases' })).toHaveTextContent('TC-1')
  })

  it('offers suggestions where AI is on', async () => {
    open({ answers: { ai: true } })

    expect(await screen.findByRole('button', { name: 'Suggest cases' }, ARRIVES)).toBeInTheDocument()
  })

  it('waits for the stacks where the story has no release to read', () => {
    open({ releaseId: undefined, stacks: read<Stack[]>(undefined) })

    expect(screen.getByTestId('StoryDrawer.Tests.Loading')).toBeInTheDocument()
    expect(screen.queryByTestId('StoryDrawer.Proof')).toBeNull()
  })
})

describe('the Details tab', () => {
  it.each([
    ['loading', HANGS, 'StoryDrawer.Details.Loading'],
    ['failed', FAILS, 'StoryDrawer.Details.Error'],
  ] as const)('shows itself %s', async (_, issue, testId) => {
    drivingAFailedRead()
    const { user } = open({ answers: { issue } })

    await user.click(screen.getByRole('tab', { name: 'Details' }))

    expect(await screen.findByTestId(testId, undefined, ARRIVES)).toBeInTheDocument()
  })

  it('says what a story has none of', async () => {
    const { user } = open()

    await user.click(screen.getByRole('tab', { name: 'Details' }))

    expect(await screen.findByText('No description yet.', undefined, ARRIVES)).toBeInTheDocument()
    expect(screen.getByText('No acceptance criteria.')).toBeInTheDocument()
  })

  it('lists the acceptance criteria', async () => {
    const issue = anIssue({
      acceptanceCriteria: [{ id: 'ac1', text: 'A saved card is offered', done: false, position: 0 }],
    })
    const { user } = open({ answers: { issue } })

    await user.click(screen.getByRole('tab', { name: 'Details' }))

    expect(await screen.findByTestId('StoryDrawer.Criteria', undefined, ARRIVES)).toHaveTextContent(
      'A saved card is offered',
    )
  })
})

describe('the Activity tab', () => {
  it('says there is no comment yet and offers the box to add one', async () => {
    const { user } = open()

    await user.click(screen.getByRole('tab', { name: /^Activity/ }))

    expect(await screen.findByText('No comments yet', undefined, ARRIVES)).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Write a comment' })).toBeInTheDocument()
  })

  it('shows comments that could not be read as failed', async () => {
    drivingAFailedRead()
    const { user } = open({ answers: { comments: FAILS } })

    await user.click(screen.getByRole('tab', { name: /^Activity/ }))

    const list = await screen.findByTestId('StoryDrawer.Comments.List.Error', undefined, ARRIVES)
    expect(within(list).getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('keeps a half-written comment while another tab is looked at', async () => {
    const { user } = open()
    await user.click(screen.getByRole('tab', { name: /^Activity/ }))
    await user.type(await screen.findByRole('textbox', { name: 'Write a comment' }, ARRIVES), 'Half a thought')

    await user.click(screen.getByRole('tab', { name: 'Details' }))
    await user.click(screen.getByRole('tab', { name: /^Activity/ }))

    expect(screen.getByRole('textbox', { name: 'Write a comment' })).toHaveValue('Half a thought')
  })
})
