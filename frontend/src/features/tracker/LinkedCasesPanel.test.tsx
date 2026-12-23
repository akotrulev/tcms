/** Plan 047, S1: suggesting from the linked cases panel and deciding what waits. */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AiJob, AiProposalSummary, CaseSuggestion, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import {
  aCase,
  aCaseSuggestion,
  anAiJob,
  anAiJobPage,
  anAiProposal,
  anAiProposalSummary,
  anAssistStatus,
  anIssue,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { LinkedCasesPanel } from './LinkedCasesPanel'

const ISSUE = anIssue({ key: 'PAY-12', projectId: 'p1' })

const SUGGESTION = aCaseSuggestion({
  id: 'sg1',
  caseId: 'c4',
  caseKey: 'TC-4',
  caseTitle: 'Pay by card',
  reason: 'It checks paying by card.',
})

const PROPOSAL = anAiProposalSummary({
  id: 'ap1',
  title: 'Refund a declined card',
  issueKey: 'PAY-12',
  reason: 'No case covers a refund.',
  stepCount: 2,
})

interface World {
  ai?: boolean
  suggestions?: CaseSuggestion[]
  proposals?: AiProposalSummary[]
  jobs?: AiJob[] | Error
  held?: PermissionKey[]
}

function serve({ ai = true, suggestions = [], proposals = [], jobs = [], held = MEMBER_KEYS }: World = {}) {
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(held)
    if (path === '/assist') return ai ? anAssistStatus() : anAssistStatus({ enabled: false, models: [] })
    if (path === '/issues/PAY-12/test-cases') return []
    if (path === '/issues/PAY-12/case-suggestions') return suggestions
    if (path.startsWith('/projects/p1/ai-proposals?')) {
      return { items: proposals, page: 0, size: 20, total: proposals.length }
    }
    if (path === '/projects/p1/ai-proposals/ap1') {
      return anAiProposal({
        id: 'ap1',
        testCase: {
          title: 'Refund a declined card',
          stepFormat: 'GHERKIN',
          priority: 'MEDIUM',
          automationStatus: 'MANUAL',
          steps: [{ action: 'it is refunded', expectedResult: 'nothing is charged' }],
        },
      })
    }
    if (path.startsWith('/projects/p1/ai-jobs?')) {
      if (jobs instanceof Error) throw jobs
      return anAiJobPage({ items: jobs, total: jobs.length })
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return { get, post: vi.spyOn(api, 'post') }
}

function open() {
  render(
    <TestProviders client={createTestQueryClient()} userId="u1" route="/issues/PAY-12">
      <LinkedCasesPanel issue={ISSUE} />
    </TestProviders>,
  )
  return userEvent.setup()
}

const job = (overrides: Partial<AiJob>) =>
  anAiJob({ id: 'aj1', kind: 'case.suggest', subjectKey: 'PAY-12', ...overrides })

async function press(user: ReturnType<typeof userEvent.setup>, name: string) {
  await waitFor(() => expect(screen.getByRole('button', { name })).toBeEnabled())
  await user.click(screen.getByRole('button', { name }))
}

describe('LinkedCasesPanel, what waits for review', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it('lists suggested cases and proposed ones, each with its reason', async () => {
    serve({ suggestions: [SUGGESTION], proposals: [PROPOSAL] })
    open()

    const rows = await screen.findAllByTestId('Story.LinkedCases.ReviewRow')

    expect(rows).toHaveLength(2)
    expect(rows[0]).toHaveTextContent('TC-4')
    expect(rows[0]).toHaveTextContent('It checks paying by card.')
    expect(rows[1]).toHaveTextContent('Refund a declined card')
    expect(rows[1]).toHaveTextContent('No case covers a refund.')
  })

  it('draws no review section when nothing waits', async () => {
    serve()
    open()

    await screen.findByText('No cases linked')

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'To review' })).not.toBeInTheDocument())
  })

  it('offers no Suggest with AI off, and still accepts what waits', async () => {
    const { get, post } = serve({ ai: false, suggestions: [SUGGESTION] })
    post.mockResolvedValue([] as never)
    const user = open()

    await press(user, 'Accept TC-4')

    expect(post).toHaveBeenCalledWith(
      '/issues/PAY-12/case-suggestions/sg1/accept',
      undefined,
      expect.anything(),
    )
    expect(screen.queryByTestId('Story.LinkedCases.Suggest')).not.toBeInTheDocument()
    expect(get.mock.calls.some(([path]) => path.includes('/ai-jobs'))).toBe(false)
  })

  it('rejects a suggestion', async () => {
    const { post } = serve({ suggestions: [SUGGESTION] })
    post.mockResolvedValue([] as never)
    const user = open()

    await press(user, 'Reject TC-4')

    expect(post).toHaveBeenCalledWith(
      '/issues/PAY-12/case-suggestions/sg1/reject',
      undefined,
      expect.anything(),
    )
  })

  it('accepts a proposed case and then adds it to the issue', async () => {
    const { post } = serve({ proposals: [PROPOSAL] })
    post.mockImplementation((async (path: string) =>
      path === '/issues/PAY-12/test-cases' ? [] : aCase({ id: 'c9', key: 'TC-9' })) as never)
    const user = open()

    await press(user, 'Accept “Refund a declined card”')

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    expect(post).toHaveBeenNthCalledWith(1, '/projects/p1/ai-proposals/ap1/accept', {})
    expect(post).toHaveBeenNthCalledWith(
      2,
      '/issues/PAY-12/test-cases',
      { caseIds: ['c9'] },
      expect.anything(),
    )
  })

  it('says why a proposed case no longer validates, and links nothing', async () => {
    drivingAFailedWrite()
    const { post } = serve({ proposals: [PROPOSAL] })
    post.mockRejectedValue(new ApiError(400, 'Some fields need attention', { suiteId: ['That suite is gone.'] }))
    const user = open()

    await press(user, 'Accept “Refund a declined card”')

    expect(await screen.findByTestId('Story.LinkedCases.Refused')).toHaveTextContent('suiteId: That suite is gone.')
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('says what the server said when it refuses to reject', async () => {
    drivingAFailedWrite()
    const { post } = serve({ proposals: [PROPOSAL] })
    post.mockRejectedValue(new ApiError(409, 'Somebody already decided it.'))
    const user = open()

    await press(user, 'Reject “Refund a declined card”')

    expect(await screen.findByTestId('Story.LinkedCases.Refused')).toHaveTextContent('Somebody already decided it.')
    expect(post).toHaveBeenCalledWith('/projects/p1/ai-proposals/ap1/reject', { note: null })
  })

  it('shows a proposed case’s steps when asked', async () => {
    serve({ proposals: [PROPOSAL] })
    const user = open()

    await press(user, 'Show 2 steps')

    expect(await screen.findByText('it is refunded')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Hide steps' })).toHaveAttribute('aria-expanded', 'true')
  })

  it('disables deciding, without hiding it, for a reader', async () => {
    serve({ suggestions: [SUGGESTION], proposals: [PROPOSAL], held: ['project:read'] })
    open()

    const rows = await screen.findAllByTestId('Story.LinkedCases.ReviewRow')

    for (const testId of ['Accept', 'Reject']) {
      expect(within(rows[0]).getByTestId(`Story.LinkedCases.${testId}`)).toBeDisabled()
      expect(within(rows[1]).getByTestId(`Story.LinkedCases.${testId}`)).toBeDisabled()
    }
    expect(within(rows[1]).getByTestId('Story.LinkedCases.Edit')).toBeDisabled()
  })

  it('keeps the linked cases when what waits cannot be read', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path === '/issues/PAY-12/test-cases') return []
      if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
      throw new ApiError(500, 'boom')
    }) as never)
    open()

    expect(await screen.findByTestId('Story.LinkedCases.Review.Error')).toBeInTheDocument()
    expect(await screen.findByText('No cases linked')).toBeInTheDocument()
  })
})

describe('LinkedCasesPanel, the suggestion run', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it.each([
    ['running', job({ state: 'RUNNING' }), 'Looking', 'Looking for test cases'],
    ['waiting', job({ state: 'WAITING', waitingReason: 'NEEDS_A_PERSON' }), 'Waiting', 'It needs a person to run it'],
    ['failed', job({ state: 'FAILED' }), 'RunFailed', 'Looking for test cases failed'],
    ['finished with nothing', job({ state: 'DONE', summary: 'Nothing covers it.' }), 'RunSummary', 'Nothing covers it.'],
  ])('says so while the job is %s', async (_, current, testId, sentence) => {
    serve({ jobs: [current] })
    open()

    expect(await screen.findByTestId(`Story.LinkedCases.${testId}`)).toHaveTextContent(sentence)
  })

  it('leaves a finished job’s summary out while something waits for review', async () => {
    serve({ jobs: [job({ state: 'DONE', summary: 'Filed one.' })], suggestions: [SUGGESTION] })
    open()

    await screen.findByTestId('Story.LinkedCases.ReviewRow')

    expect(screen.queryByTestId('Story.LinkedCases.RunSummary')).not.toBeInTheDocument()
  })

  it('says it could not read whether a search is running', async () => {
    drivingAFailedRead()
    serve({ jobs: new ApiError(500, 'boom') })
    open()

    expect(await screen.findByTestId('Story.LinkedCases.RunUnread')).toHaveTextContent('could not be read')
  })

  it('asks for a key when there is none, leaving the job waiting', async () => {
    const { post } = serve()
    post.mockResolvedValue({ jobId: 'aj1' } as never)
    const user = open()

    await press(user, 'Suggest cases')

    expect(await screen.findByTestId('Story.LinkedCases.KeyPrompt')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Add your key' })).toHaveAttribute('href', '/account/ai')
    await user.click(screen.getByRole('button', { name: 'Not now' }))
    expect(screen.queryByTestId('Story.LinkedCases.KeyPrompt')).not.toBeInTheDocument()
    expect(post).toHaveBeenCalledWith(
      '/issues/PAY-12/case-suggestions/request',
      undefined,
      expect.anything(),
    )
  })
})
