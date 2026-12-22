import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { Issue, PermissionKey } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { anIssue, anIssueSummary, anIssueType, aNeedLink } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { NeedsPanel } from './NeedsPanel'

/** Plan 042, S1 — the panel's branches. The journey is `NeedsJourneys.test.tsx`'s. */

const WEB = { id: 'st-web', name: 'Frontend' }
const API = { id: 'st-api', name: 'Backend' }

const webIssue = (overrides: Partial<Issue> = {}) =>
  anIssue({ key: 'ACME-1', stackId: WEB.id, stack: WEB, ...overrides })

const CANDIDATES = [
  anIssueSummary({ key: 'ACME-1', title: 'This issue', stack: WEB }),
  anIssueSummary({ key: 'ACME-2', title: 'Session on the server', stack: API }),
  anIssueSummary({ key: 'ACME-3', title: 'Same stack', stack: WEB }),
  anIssueSummary({ key: 'ACME-4', title: 'No stack' }),
  anIssueSummary({ key: 'ACME-5', title: 'Already needed', stack: API }),
  anIssueSummary({ key: 'ACME-6', title: 'An epic', stack: API, type: anIssueType({ level: 'EPIC' }) }),
  anIssueSummary({ key: 'ACME-7', title: 'Rate limit', stack: API }),
]

function serve(keys: PermissionKey[] = MEMBER_KEYS, issues: () => unknown = () => CANDIDATES) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    if (path.startsWith('/issues?')) return issues()
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function open(issue: Issue) {
  render(
    <TooltipProvider>
      <TestProviders client={createTestQueryClient()}>
        <NeedsPanel issue={issue} />
      </TestProviders>
    </TooltipProvider>,
  )
  return userEvent.setup()
}

const addNeedButton = () => screen.getByTestId('Needs.AddNeedButton')
const search = () => screen.getByTestId('Needs.IssueSearchInput')

async function startAdding(user: ReturnType<typeof userEvent.setup>, testId = 'Needs.AddNeedButton') {
  await waitFor(() => expect(screen.getByTestId(testId)).toBeEnabled())
  await user.click(screen.getByTestId(testId))
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('the two lists', () => {
  it('says Nothing on both sides when there is no need', () => {
    serve()
    open(webIssue())

    expect(screen.getByTestId('Needs.NeedsList')).toHaveTextContent('Nothing')
    expect(screen.getByTestId('Needs.NeededByList')).toHaveTextContent('Nothing')
  })

  it.each([
    ['NOT_IN_RELEASE', null, 'Not in a release'],
    ['OPEN', '2.5.0', 'In Backend 2.5.0'],
    ['CUT', '2.5.0', 'In testing in Backend 2.5.0'],
    ['CLOSED', '2.5.0', 'Released in Backend 2.5.0'],
  ] as const)('says where a %s issue is', (stage, version, where) => {
    serve()
    open(webIssue({ needs: [aNeedLink({ stage, version, releaseId: version && 'rel1' })] }))

    expect(screen.getByTestId('Needs.NeedsList')).toHaveTextContent(where)
  })

  it('marks a behind need in words and names a cleared stack', () => {
    serve()
    open(webIssue({ neededBy: [aNeedLink({ behind: true, stack: null })] }))

    const list = screen.getByTestId('Needs.NeededByList')
    expect(list).toHaveTextContent('behind')
    expect(list).toHaveTextContent('No stack')
  })
})

describe('who may change them', () => {
  it('disables Add with a sentence for an issue with no stack', async () => {
    serve()
    open(webIssue({ stack: null, stackId: null }))

    await waitFor(() => expect(addNeedButton()).toBeDisabled())
    expect(addNeedButton()).toHaveAccessibleDescription('Give this issue a stack first')
  })

  it('disables Add and Remove without issue:write', async () => {
    serve(MEMBER_KEYS.filter((key) => key !== 'issue:write'))
    open(webIssue({ needs: [aNeedLink()] }))

    await waitFor(() => expect(screen.getByTestId('Needs.RemoveButton')).toBeDisabled())
    expect(addNeedButton()).toBeDisabled()
  })
})

describe('adding', () => {
  it('offers only unlisted issues of another stack that are not epics, narrowed by key or title', async () => {
    serve()
    const user = open(webIssue({ needs: [aNeedLink({ key: 'ACME-5' })] }))
    await startAdding(user)

    await user.click(search())

    expect(await screen.findByRole('option', { name: /ACME-2/ })).toBeInTheDocument()
    expect(screen.getAllByRole('option')).toHaveLength(2)
    await user.type(search(), 'rate')
    expect(screen.getAllByRole('option')).toHaveLength(1)
    expect(screen.getByRole('option')).toHaveTextContent('ACME-7')
  })

  it('keeps the picker open with the refusal, until the query changes', async () => {
    drivingAFailedWrite()
    serve()
    vi.spyOn(api, 'put').mockRejectedValue(new ApiError(422, 'ACME-2 has no stack.'))
    const user = open(webIssue())
    await startAdding(user)

    await user.type(search(), 'ACME-2')
    await user.click(await screen.findByRole('option', { name: /ACME-2/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('ACME-2 has no stack.')
    expect(search()).toBeInTheDocument()
    await user.type(search(), '1')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('adds the other end as the needing issue from Needed by, then closes the picker', async () => {
    serve()
    const put = vi.spyOn(api, 'put').mockResolvedValue(anIssue({ key: 'ACME-2' }) as never)
    const user = open(webIssue())
    await startAdding(user, 'Needs.AddNeededByButton')

    await user.type(search(), 'ACME-2')
    await user.click(await screen.findByRole('option', { name: /ACME-2/ }))

    await waitFor(() =>
      expect(screen.queryByTestId('Needs.IssueSearchInput')).not.toBeInTheDocument(),
    )
    expect(put.mock.calls[0][0]).toBe('/issues/ACME-2/needs/ACME-1')
    expect(screen.getByTestId('Needs.AddNeededByButton')).toHaveFocus()
  })

  it('closes on the second Escape and gives the focus back to Add', async () => {
    serve()
    const user = open(webIssue())
    await startAdding(user)
    expect(search()).toHaveFocus()

    await user.type(search(), 'A')
    await user.keyboard('{Escape}')
    expect(search()).toBeInTheDocument()
    await user.keyboard('{Escape}')

    expect(screen.queryByTestId('Needs.IssueSearchInput')).not.toBeInTheDocument()
    expect(addNeedButton()).toHaveFocus()
  })

  it('says the issues did not load and retries', async () => {
    drivingAFailedRead()
    let failing = true
    serve(MEMBER_KEYS, () => {
      if (failing) throw new ApiError(500, 'boom')
      return CANDIDATES
    })
    const user = open(webIssue())
    await startAdding(user)

    const failed = await screen.findByTestId('Needs.IssueSearch.Error')
    failing = false
    await user.click(within(failed).getByRole('button', { name: 'Retry' }))

    await waitFor(() =>
      expect(screen.queryByTestId('Needs.IssueSearch.Error')).not.toBeInTheDocument(),
    )
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByTestId('Needs.IssueSearchInput')).not.toBeInTheDocument()
  })
})

describe('removing', () => {
  it('deletes the link from the needing end', async () => {
    serve()
    const del = vi.spyOn(api, 'del').mockResolvedValue(anIssue({ key: 'ACME-9' }) as never)
    const user = open(webIssue({ neededBy: [aNeedLink({ key: 'ACME-9' })] }))
    await waitFor(() => expect(screen.getByTestId('Needs.RemoveButton')).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'Remove ACME-9' }))

    await waitFor(() => expect(del.mock.calls[0]?.[0]).toBe('/issues/ACME-9/needs/ACME-1'))
  })
})
