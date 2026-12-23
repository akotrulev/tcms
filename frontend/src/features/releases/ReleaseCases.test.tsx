/**
 * Plan 047, S3 and S4 — the branches of the drawer's section and of an area's actions. The journeys
 * are `../tracker/CaseMappingJourneys.test.tsx`'s.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, ReleaseCase, ReleaseIssueCases } from '../../api/types'
import {
  aCaseCounts,
  aCaseSuggestion,
  aCaseSuggestionRequest,
  aCaseSummary,
  aReleaseCase,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  anIssueTestCase,
  aRun,
  aUserRef,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { formatDateTime } from '../../lib/format'
import { AreaCaseActions, ReleaseCases } from './ReleaseCases'

const AT = '2026-12-22T09:00:00Z'
const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const CUT = aReleaseContents({ status: 'CUT', version: '2.4' })
const CLOSED = aReleaseContents({ status: 'CLOSED', version: '2.4' })

const ran = (overrides: Partial<ReleaseCase>) =>
  aReleaseCase({
    outcome: 'PASSED',
    statusKind: 'PASSED',
    runId: 'r12',
    runKey: 'TR-12',
    executedBy: NORA,
    executedAt: AT,
    ...overrides,
  })

interface World {
  read?: ReleaseIssueCases
  held?: PermissionKey[]
  ai?: boolean
  suggested?: boolean
}

function serve({ read = aReleaseIssueCases(), held = MEMBER_KEYS, ai = false, suggested = false }: World = {}) {
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(held, {}, 'p1')
    if (path === '/assist') return ai ? anAssistStatus() : anAssistStatus({ enabled: false, models: [] })
    if (path === '/releases/rel1/issues/ACME-1/cases') return read
    if (path === '/issues/ACME-1/test-cases') return [anIssueTestCase({ caseId: 'c1', caseKey: 'TC-1' })]
    if (path === '/issues/ACME-1/case-suggestions') {
      return suggested ? [aCaseSuggestion({ id: 'sg1', caseKey: 'TC-4' })] : []
    }
    if (path.startsWith('/projects/p1/ai-proposals?')) return { items: [], page: 0, size: 20, total: 0 }
    if (path.startsWith('/projects/p1/ai-jobs?')) return anAiJobPage({ items: [], total: 0 })
    if (path.startsWith('/projects/p1/cases?')) {
      return { items: [aCaseSummary()], page: 0, size: 20, total: 1, facets: [] }
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return { get, post: vi.spyOn(api, 'post'), put: vi.spyOn(api, 'put') }
}

function Address() {
  return <output data-testid="Address">{useLocation().pathname}</output>
}

function open({
  release = CUT,
  toReview = 0,
}: { release?: typeof CUT; toReview?: number } = {}) {
  const onUseResults = vi.fn()
  render(
    <TestProviders client={createTestQueryClient()} route="/release" userId="u1">
      <Address />
      <ReleaseCases
        projectId="p1"
        releaseId="rel1"
        issue={aReleaseIssue({ key: 'ACME-1', cases: aCaseCounts({ toReview }) })}
        release={release}
        onUseResults={onUseResults}
      />
    </TestProviders>,
  )
  return { user: userEvent.setup(), onUseResults }
}

const rows = () => screen.findAllByTestId('Verdict.CaseRow')
const button = (name: string | RegExp) => screen.getByRole('button', { name })

async function press(user: ReturnType<typeof userEvent.setup>, name: string) {
  await waitFor(() => expect(button(name)).toBeEnabled())
  await user.click(button(name))
}

beforeEach(() => {
  vi.restoreAllMocks()
  window.localStorage.clear()
  window.sessionStorage.clear()
})

describe('a case’s result', () => {
  it.each([
    ['a pass', ran({}), 'Passed'],
    ['a failure', ran({ outcome: 'FAILED', statusKind: 'FAILED' }), 'Failed'],
    ['a skip', ran({ outcome: 'BLOCKED_OR_SKIPPED', statusKind: 'SKIPPED' }), 'Skipped'],
    ['a blocked one with no kind', ran({ outcome: 'BLOCKED_OR_SKIPPED', statusKind: null }), 'Blocked or skipped'],
    ['an old pass', ran({ outcome: 'STALE' }), 'Passed, before the last change'],
    ['an old one with no kind', ran({ outcome: 'STALE', statusKind: null }), 'Before the last change'],
  ])('reads %s in words', async (_, row, words) => {
    serve({ read: aReleaseIssueCases({ cases: [row] }) })
    open()

    const [only] = await rows()

    expect(only).toHaveTextContent(words)
    expect(only).toHaveTextContent(`by Nora${formatDateTime(AT)}`)
    expect(within(only).getByRole('link', { name: 'TR-12' })).toHaveAttribute('href', '/projects/p1/runs/r12')
  })

  it('reads a case that was never run as Not run, with no run, person or time', async () => {
    serve({ read: aReleaseIssueCases({ cases: [aReleaseCase({ title: 'Pay by card' })] }) })
    open()

    const [only] = await rows()

    expect(only).toHaveTextContent('Not run')
    expect(only).not.toHaveTextContent(/by Nora|UTC|TR-/)
    expect(within(only).getAllByRole('link')).toHaveLength(1)
    expect(within(only).getByRole('link', { name: 'Pay by card' })).toHaveAttribute('href', '/projects/p1/cases/c1')
  })
})

describe('what the results offer', () => {
  it('fills the verdict with one line a case when the server suggests a result', async () => {
    serve({
      read: aReleaseIssueCases({
        cases: [ran({ title: 'Pay' }), aReleaseCase({ caseId: 'c2', caseKey: 'TC-2', title: 'Void' })],
        suggestedResult: 'PASS',
      }),
    })
    const { user, onUseResults } = open()

    await press(user, 'Use these results')

    expect(onUseResults).toHaveBeenCalledWith('PASS', '- TC-1 Pay: Passed (TR-12)\n- TC-2 Void: Not run')
  })

  it('offers no filling when nothing is suggested', async () => {
    serve({ read: aReleaseIssueCases({ cases: [aReleaseCase()] }) })
    open()
    await rows()

    expect(screen.queryByRole('button', { name: 'Use these results' })).not.toBeInTheDocument()
  })

  it('links to the unfinished run in place of starting another', async () => {
    serve({ read: aReleaseIssueCases({ cases: [aReleaseCase()], openRun: { runId: 'r8', runKey: 'TR-8' } }) })
    open()

    expect(await screen.findByRole('link', { name: 'Continue TR-8' })).toHaveAttribute('href', '/projects/p1/runs/r8')
    expect(screen.queryByRole('button', { name: 'Run cases' })).not.toBeInTheDocument()
  })

  it('runs the listed cases, named after the issue, and opens the run', async () => {
    const { post } = serve({ read: aReleaseIssueCases({ cases: [aReleaseCase()] }) })
    post.mockResolvedValue(aRun({ id: 'r9' }) as never)
    const { user } = open()

    await press(user, 'Run cases')

    await waitFor(() => expect(screen.getByTestId('Address')).toHaveTextContent('/projects/p1/runs/r9'))
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      expect.objectContaining({ name: '2.4 · ACME-1', caseIds: ['c1'] }),
      expect.anything(),
    )
  })

  it('does not let somebody without `result:submit` start a run', async () => {
    serve({
      read: aReleaseIssueCases({ cases: [aReleaseCase()] }),
      held: MEMBER_KEYS.filter((key) => key !== 'result:submit'),
    })
    open()
    await rows()

    expect(button('Run cases')).toBeDisabled()
  })

  it('shows a refused run with Run anyway beside it', async () => {
    drivingAFailedWrite()
    const { post } = serve({ read: aReleaseIssueCases({ cases: [aReleaseCase()] }) })
    post.mockRejectedValue(new ApiError(409, 'TC-1 is not approved.'))
    const { user } = open()

    await press(user, 'Run cases')

    expect(await screen.findByRole('alert')).toHaveTextContent('TC-1 is not approved.')
    expect(screen.getByTestId('Verdict.RunAnywayButton')).toBeEnabled()
  })

  it('shows any other refusal with nothing to press', async () => {
    drivingAFailedWrite()
    const { post } = serve({ read: aReleaseIssueCases({ cases: [aReleaseCase()] }) })
    post.mockRejectedValue(new ApiError(422, 'No case is left to run.'))
    const { user } = open()

    await press(user, 'Run cases')

    expect(await screen.findByRole('alert')).toHaveTextContent('No case is left to run.')
    expect(screen.queryByTestId('Verdict.RunAnywayButton')).not.toBeInTheDocument()
  })
})

describe('with no case linked', () => {
  it('says so in a line, and offers linking but no run', async () => {
    serve()
    open()

    expect(await screen.findByTestId('Verdict.NoCases')).toHaveTextContent('No test case is linked to this issue.')
    expect(button('Link test cases')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Run cases' })).not.toBeInTheDocument()
  })

  it('keeps linking when the results cannot be read', async () => {
    drivingAFailedRead()
    const { get } = serve()
    const served = get.getMockImplementation()!
    get.mockImplementation((async (path: string) => {
      if (path === '/releases/rel1/issues/ACME-1/cases') throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    open()

    expect(await screen.findByTestId('Verdict.CasesRegion.Error')).toBeInTheDocument()
    expect(button('Link test cases')).toBeInTheDocument()
  })
})

describe('suggesting, linking and reviewing', () => {
  it('offers no Suggest with AI off', async () => {
    serve()
    open()
    await screen.findByTestId('Verdict.NoCases')

    expect(screen.queryByRole('button', { name: /suggest/i })).not.toBeInTheDocument()
  })

  it('asks for suggestions, and for a key when this browser holds none', async () => {
    const { post } = serve({ ai: true })
    post.mockResolvedValue(aCaseSuggestionRequest() as never)
    const { user } = open()
    await screen.findByTestId('Verdict.NoCases')

    await waitFor(() => expect(screen.getByTestId('Verdict.SuggestCasesButton')).toBeEnabled())
    await user.click(screen.getByTestId('Verdict.SuggestCasesButton'))

    expect(await screen.findByTestId('Story.LinkedCases.KeyPrompt')).toBeInTheDocument()
    expect(post).toHaveBeenCalledWith(
      '/issues/ACME-1/case-suggestions/request',
      undefined,
      expect.anything(),
    )
  })

  it('shows a search already running, and waits for it', async () => {
    const { get } = serve({ ai: true })
    const served = get.getMockImplementation()!
    get.mockImplementation((async (path: string) => {
      if (path.startsWith('/projects/p1/ai-jobs?')) {
        const job = anAiJob({ kind: 'case.suggest', subjectKey: 'ACME-1', state: 'RUNNING' })
        return anAiJobPage({ items: [job], total: 1 })
      }
      return served(path)
    }) as never)
    open()

    expect(await screen.findByTestId('Story.LinkedCases.Looking')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByTestId('Verdict.SuggestCasesButton')).toBeDisabled())
  })

  it('reads the issue’s own links once asked, and saves the picked set', async () => {
    const { get, put } = serve()
    put.mockResolvedValue([] as never)
    const { user } = open()
    await screen.findByTestId('Verdict.NoCases')
    expect(get).not.toHaveBeenCalledWith('/issues/ACME-1/test-cases', expect.anything())

    await press(user, 'Link test cases')
    await user.click(await screen.findByTestId('Story.LinkedCases.Dialog.Save'))

    expect(put).toHaveBeenCalledWith('/issues/ACME-1/test-cases', { caseIds: ['c1'] }, expect.anything())
    await waitFor(() => expect(screen.queryByTestId('Story.LinkedCases.Dialog')).not.toBeInTheDocument())
    expect(button('Link test cases')).toHaveFocus()
  })

  it('reads the links again on every press, so the save cannot drop a newer one', async () => {
    const { get } = serve()
    const { user } = open()
    await screen.findByTestId('Verdict.NoCases')
    await press(user, 'Link test cases')
    await user.click(await screen.findByTestId('Story.LinkedCases.Dialog.Cancel'))

    await press(user, 'Link test cases')

    await screen.findByTestId('Story.LinkedCases.Dialog')
    expect(get.mock.calls.filter(([path]) => path === '/issues/ACME-1/test-cases')).toHaveLength(2)
  })

  it('opens no dialog over links it could not read, and tries again on the next press', async () => {
    drivingAFailedRead()
    const { get } = serve()
    const served = get.getMockImplementation()!
    let fail = true
    get.mockImplementation((async (path: string) => {
      if (path === '/issues/ACME-1/test-cases' && fail) throw new ApiError(500, 'boom')
      return served(path)
    }) as never)
    const { user } = open()
    await screen.findByTestId('Verdict.NoCases')

    await press(user, 'Link test cases')

    expect(await screen.findByRole('alert')).toHaveTextContent('The linked cases could not be read.')
    expect(screen.queryByTestId('Story.LinkedCases.Dialog')).not.toBeInTheDocument()
    fail = false
    await user.click(button('Link test cases'))
    expect(await screen.findByTestId('Story.LinkedCases.Dialog')).toBeInTheDocument()
  })

  it('lists what waits, and keeps the focus in the section once it is decided', async () => {
    const { post } = serve({ suggested: true })
    post.mockResolvedValue([] as never)
    const { user } = open({ toReview: 1 })

    await press(user, 'Accept TC-4')

    await waitFor(() => expect(screen.getByRole('heading', { name: 'Test cases' })).toHaveFocus())
  })

  it('reads nothing to review when the row counts none', async () => {
    const { get } = serve({ suggested: true })
    open()
    await screen.findByTestId('Verdict.NoCases')

    expect(get).not.toHaveBeenCalledWith('/issues/ACME-1/case-suggestions', expect.anything())
    expect(screen.queryByRole('heading', { name: 'To review' })).not.toBeInTheDocument()
  })
})

describe('a closed release', () => {
  it('lists the cases and offers nothing', async () => {
    serve({
      ai: true,
      read: aReleaseIssueCases({
        cases: [ran({})],
        suggestedResult: 'PASS',
        openRun: { runId: 'r8', runKey: 'TR-8' },
      }),
    })
    open({ release: CLOSED, toReview: 2 })

    expect(await rows()).toHaveLength(1)
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Continue TR-8' })).not.toBeInTheDocument()
  })
})

describe('an area’s actions', () => {
  const linked = (key: string, ...caseIds: string[]) =>
    aReleaseIssue({ key, cases: aCaseCounts({ linked: caseIds.length, caseIds }) })
  const bare = (key: string) => aReleaseIssue({ key })

  function area(
    issues: ReturnType<typeof bare>[],
    { looking = [] as string[], ai = true } = {},
  ) {
    const onSuggest = vi.fn()
    render(
      <TestProviders client={createTestQueryClient()} route="/release" userId="u1">
        <AreaCaseActions
          projectId="p1"
          release={CUT}
          label="Payments"
          audienceName="Shoppers"
          issues={issues}
          suggest={ai ? { looking: (key) => looking.includes(key), onSuggest } : undefined}
        />
      </TestProviders>,
    )
    return { user: userEvent.setup(), onSuggest }
  }

  const suggest = () => screen.queryByRole('button', { name: 'Suggest cases for Payments, Shoppers' })
  const runIt = () => screen.queryByRole('button', { name: 'Run cases for Payments, Shoppers' })

  it('asks only for the issues with nothing linked, nothing to review and no search running', async () => {
    serve()
    const waiting = aReleaseIssue({ key: 'ACME-3', cases: aCaseCounts({ toReview: 1 }) })
    const { user, onSuggest } = area(
      [linked('ACME-1', 'c1'), bare('ACME-2'), waiting, bare('ACME-4')],
      { looking: ['ACME-4'] },
    )

    await user.click(suggest()!)

    expect(onSuggest).toHaveBeenCalledWith(['ACME-2'])
  })

  it('waits while every one of them is being searched for', () => {
    serve()
    area([bare('ACME-2')], { looking: ['ACME-2'] })

    expect(suggest()).toBeDisabled()
    expect(runIt()).not.toBeInTheDocument()
  })

  it.each([
    ['nothing is left to ask for', [linked('ACME-1', 'c1')], true],
    ['AI is off', [bare('ACME-2'), linked('ACME-1', 'c1')], false],
  ])('offers no Suggest when %s', (_, issues, ai) => {
    serve()
    area(issues, { ai })

    expect(suggest()).not.toBeInTheDocument()
    expect(runIt()).toBeInTheDocument()
  })

  it('draws nothing with no case to run and no way to ask', () => {
    serve()
    area([bare('ACME-2')], { ai: false })

    expect(suggest()).not.toBeInTheDocument()
    expect(runIt()).not.toBeInTheDocument()
  })

  it('runs each case of the area once, and offers the override under it when refused', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(new ApiError(409, 'TC-1 is not approved.'))
    const { user } = area([linked('ACME-1', 'c1', 'c2'), linked('ACME-2', 'c2', 'c3')])

    await waitFor(() => expect(runIt()).toBeEnabled())
    await user.click(runIt()!)

    expect(await screen.findByTestId('ReleaseContents.RunAnywayButton')).toBeInTheDocument()
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      expect.objectContaining({ name: '2.4 · Payments', caseIds: ['c1', 'c2', 'c3'] }),
      expect.anything(),
    )
  })
})
