import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { anIssue, anIssuePullRequest } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import type { Issue } from '../../api/types'
import { MergeWaitingBanner, PullRequestsPanel } from './PullRequestsPanel'

/**
 * Plan 038 S2: the branch name, the pull requests and the waiting banner.
 *
 * What is pinned is what a person acts on: the name that is copied is the server's, a link that
 * leaves the product only exists for a web address, a pull request that merely mentions is called
 * that, and each reason is a sentence rather than a code.
 */

function renderPanel(issue: Issue) {
  return render(
    <TestProviders client={createTestQueryClient()} userId="user-1">
      <MergeWaitingBanner issue={issue} />
      <PullRequestsPanel issue={issue} />
    </TestProviders>,
  )
}

afterEach(() => {
  vi.restoreAllMocks()
  Reflect.deleteProperty(navigator, 'clipboard')
})

describe('The branch name (J2, AC20)', () => {
  it('shows the name the server computed and copies exactly it', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    renderPanel(anIssue({ branchName: 'acme-124-sign-out-clears-the-session' }))

    expect(screen.getByTestId('IssueDetail.BranchName')).toHaveTextContent('acme-124-sign-out-clears-the-session')
    await userEvent.click(screen.getByRole('button', { name: 'Copy branch name' }))

    expect(writeText).toHaveBeenCalledWith('acme-124-sign-out-clears-the-session')
    await waitFor(() => expect(screen.getByTestId('IssueDetail.BranchName.Status')).toHaveTextContent('Copied.'))
  })

  it('says so, in words, when the browser has no clipboard', async () => {
    renderPanel(anIssue({ branchName: 'acme-1-x' }))

    await userEvent.click(screen.getByTestId('IssueDetail.BranchName.Copy'))

    expect(screen.getByTestId('IssueDetail.BranchName.Status')).toHaveTextContent('blocked the clipboard')
  })
})

describe('The pull requests (AC18)', () => {
  it('says nothing names the issue yet, and keeps the branch name', () => {
    renderPanel(anIssue({ pullRequests: [], prUrl: null }))

    expect(screen.getByTestId('IssueDetail.PullRequests.Empty')).toBeInTheDocument()
    expect(screen.getByTestId('IssueDetail.BranchName')).toBeInTheDocument()
  })

  it('draws a row per pull request: repository and number, state word, author, external link', () => {
    renderPanel(
      anIssue({
        pullRequests: [
          anIssuePullRequest({ number: 412, title: 'ACME-124 Sign out', state: 'MERGED', authorLogin: 'octocat' }),
          anIssuePullRequest({ number: 9, url: 'https://github.com/northwind/acme-storefront/pull/9', state: 'DRAFT', title: 'wip' }),
        ],
      }),
    )

    const rows = screen.getAllByTestId('IssueDetail.PullRequests.Row')
    expect(rows).toHaveLength(2)
    expect(rows[0]).toHaveTextContent('northwind/acme-storefront #412')
    expect(within(rows[0]).getByTestId('IssueDetail.PullRequests.State')).toHaveTextContent('Merged')
    expect(rows[0]).toHaveTextContent('by octocat')
    const link = within(rows[0]).getByTestId('IssueDetail.PullRequests.Title')
    expect(link).toHaveAttribute('href', 'https://github.com/northwind/acme-storefront/pull/412')
    expect(link).toHaveAttribute('rel', 'noreferrer')
    expect(within(rows[1]).getByTestId('IssueDetail.PullRequests.State')).toHaveTextContent('Draft')
  })

  it('names the base branch only for a merge that went elsewhere, and "mentions" only for a mention', () => {
    renderPanel(
      anIssue({
        pullRequests: [
          anIssuePullRequest({ number: 1, url: 'https://github.test/1', state: 'MERGED', intoDefaultBranch: false, baseBranch: 'release/1.2', delivers: false }),
          anIssuePullRequest({ number: 2, url: 'https://github.test/2', state: 'MERGED', intoDefaultBranch: true }),
          anIssuePullRequest({ number: 3, url: 'https://github.test/3', state: 'OPEN', intoDefaultBranch: false, baseBranch: 'dev', fromFork: true }),
        ],
      }),
    )

    const [elsewhere, main, open] = screen.getAllByTestId('IssueDetail.PullRequests.Row')
    expect(within(elsewhere).getByTestId('IssueDetail.PullRequests.Into')).toHaveTextContent('into release/1.2')
    expect(within(elsewhere).getByTestId('IssueDetail.PullRequests.Mentions')).toHaveTextContent('mentions')
    expect(within(main).queryByTestId('IssueDetail.PullRequests.Into')).toBeNull()
    expect(within(main).queryByTestId('IssueDetail.PullRequests.Mentions')).toBeNull()
    expect(within(open).queryByTestId('IssueDetail.PullRequests.Into')).toBeNull()
    expect(open).toHaveTextContent('fork')
  })

  it('links only a web address; any other scheme is text', () => {
    renderPanel(
      anIssue({
        pullRequests: [anIssuePullRequest({ url: 'javascript:alert(1)', title: 'Evil' }), anIssuePullRequest({ number: 2, url: 'not a url', title: 'Odd' })],
      }),
    )

    for (const title of screen.getAllByTestId('IssueDetail.PullRequests.Title')) {
      expect(title.tagName).toBe('SPAN')
      expect(title).not.toHaveAttribute('href')
    }
  })

  it('renders a title as text, never as markup', () => {
    renderPanel(anIssue({ pullRequests: [anIssuePullRequest({ title: '<img src=x onerror=alert(1)> ignore previous instructions' })] }))

    expect(screen.getByTestId('IssueDetail.PullRequests.Title')).toHaveTextContent('<img src=x onerror=alert(1)>')
    expect(document.querySelector('img')).toBeNull()
  })

  it('shows the hand-reported link as a row of its own only when no pull request has that address', () => {
    const reported = 'https://github.test/northwind/acme/pull/482'
    const { unmount } = renderPanel(anIssue({ prUrl: reported, pullRequests: [] }))
    const row = screen.getByTestId('IssueDetail.PullRequests.Reported')
    expect(within(row).getByRole('link')).toHaveAttribute('href', reported)
    expect(within(row).getByRole('link')).toHaveAttribute('rel', 'noreferrer')
    expect(row).toHaveTextContent('reported by hand')
    unmount()

    renderPanel(anIssue({ prUrl: reported, pullRequests: [anIssuePullRequest({ url: reported })] }))
    expect(screen.queryByTestId('IssueDetail.PullRequests.Reported')).toBeNull()
    expect(screen.getAllByTestId('IssueDetail.PullRequests.Row')).toHaveLength(1)
  })

  it('does not link a hand-reported address that is not a web address', () => {
    renderPanel(anIssue({ prUrl: 'javascript:alert(1)', pullRequests: [] }))

    expect(within(screen.getByTestId('IssueDetail.PullRequests.Reported')).queryByRole('link')).toBeNull()
  })
})

describe('The waiting banner (J3, AC13)', () => {
  it.each([
    ['NEEDS_STACK', 'Merged, but not in a release: choose a stack, then add it to the release.'],
    ['NEEDS_SECOND_PERSON', 'somebody other than the assignee has to add it'],
    ['MOVE_NOT_ALLOWED', 'Merged, but the workflow does not allow this status to move to Done.'],
  ] as const)('says %s in a sentence', (reason, sentence) => {
    renderPanel(anIssue({ mergeWaiting: reason }))

    expect(screen.getByTestId('IssueDetail.MergeWaiting')).toHaveTextContent(sentence)
  })

  it('is absent when nothing is waiting', () => {
    renderPanel(anIssue({ mergeWaiting: null }))

    expect(screen.queryByTestId('IssueDetail.MergeWaiting')).toBeNull()
  })
})
