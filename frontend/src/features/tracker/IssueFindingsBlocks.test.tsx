import { render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { Issue } from '../../api/types'
import {
  aFindingSummary,
  aTestVerdict,
  anAttachment,
  anIssue,
  anIssueComment,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { CommentFeed } from './CommentFeed'
import { FoundByTesting } from './FoundByTesting'
import { TestingSection } from './TestingSection'

/** Plan 046, S6 (TP-084) — the issue page's two blocks, the verdict's link and a logged comment's files. */

beforeEach(() => vi.restoreAllMocks())

function show(issue: Issue) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <FoundByTesting issue={issue} />
      <TestingSection issue={issue} />
    </TestProviders>,
  )
}

const summary = () =>
  aFindingSummary({
    id: 'fn4',
    number: 4,
    title: 'Total is wrong',
    stackName: 'Backend',
    version: '2.4.0',
    foundInKey: 'DPT-1',
    status: 'LOGGED',
    outcome: 'NEW_BUG',
    issueKey: 'DPT-31',
  })

describe('Found by testing', () => {
  it('shows each finding with its release, found-in issue and report link', () => {
    show(anIssue({ projectId: 'p1', loggedFrom: [summary()] }))

    const block = screen.getByTestId('IssueDetail.FoundByTesting')
    expect(block).toHaveTextContent('Backend 2.4.0 · found in DPT-1')
    expect(within(block).getByRole('link', { name: '#4 Total is wrong' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings/fn4',
    )
    expect(within(block).getByRole('link', { name: 'DPT-1' })).toHaveAttribute('href', '/issues/DPT-1')
  })

  it('names no issue for a finding found in none', () => {
    show(anIssue({ projectId: 'p1', loggedFrom: [{ ...summary(), foundInKey: null }] }))

    expect(screen.getByTestId('IssueDetail.FoundByTesting')).not.toHaveTextContent('found in')
  })

  it('is absent on an issue nothing was logged to', () => {
    show(anIssue({ projectId: 'p1' }))

    expect(screen.queryByTestId('IssueDetail.FoundByTesting')).not.toBeInTheDocument()
  })
})

describe('Testing', () => {
  it('lists the findings found in the issue, with no verdict recorded', () => {
    show(anIssue({ projectId: 'p1', findings: [summary()] }))

    const list = screen.getByTestId('IssueDetail.Findings')
    expect(list).toHaveTextContent('Backend 2.4.0')
    expect(list).toHaveTextContent('Logged as DPT-31')
  })

  it('links a verdict made from a finding to it', () => {
    show(anIssue({ projectId: 'p1', verdicts: [aTestVerdict({ findingId: 'fn4', findingNumber: 4 })] }))

    expect(screen.getByRole('link', { name: 'Finding 4' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings/fn4',
    )
  })

  it('links none for a verdict made by hand', () => {
    show(anIssue({ projectId: 'p1', verdicts: [aTestVerdict()] }))

    expect(screen.queryByTestId('IssueDetail.VerdictFindingLink')).not.toBeInTheDocument()
  })
})

describe('a comment a finding wrote', () => {
  const file = anAttachment({ id: 'att-shot', filename: 'total.log', contentType: 'text/plain' })

  function showComments(findingFiles?: (typeof file)[]) {
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path === '/issues/DPT-21/comments') {
        return [anIssueComment({ body: 'Seen again: [total.log](attachment:att-shot)' })]
      }
      if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
      throw new Error(`unmocked read: ${path}`)
    }) as never)
    render(
      <TestProviders client={createTestQueryClient()}>
        <CommentFeed issueKey="DPT-21" projectId="p1" findingFiles={findingFiles} />
      </TestProviders>,
    )
  }

  it('shows the finding’s file it names, with no Remove', async () => {
    showComments([file])

    expect(await screen.findByRole('button', { name: 'Download total.log' })).toBeInTheDocument()
    expect(screen.queryByText('File removed')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Comment.Remove')).not.toBeInTheDocument()
  })

  it('reads “File removed” for a file nothing lists', async () => {
    showComments()

    expect(await screen.findByText('File removed')).toBeInTheDocument()
  })
})
