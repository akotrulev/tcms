import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { FindingMark, ReleaseContents } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import {
  aFindingMark,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  anAssistStatus,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { IssueFindings } from './IssueFindings'
import { ReleaseContentsView } from './ReleaseContentsView'

/** Plan 046, S1 — a finding as a release row names it, and the page's count and link. */

const marks = (...findings: FindingMark[]) =>
  render(
    <MemoryRouter>
      <IssueFindings projectId="p1" findings={findings} />
    </MemoryRouter>,
  )

describe('a release row’s findings', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('names each by number and title, linking to it, with its state in words', () => {
    marks(aFindingMark({ id: 'fn3', number: 3, title: 'Total is wrong' }))

    const link = screen.getByRole('link', { name: '#3 Total is wrong' })
    expect(link).toHaveAttribute('href', '/projects/p1/releases/rel1/findings/fn3')
    expect(screen.getByRole('listitem')).toHaveTextContent('To verify')
    expect(screen.getByRole('listitem')).not.toHaveTextContent('Question')
  })

  it('says which is a question', () => {
    marks(aFindingMark({ kind: 'QUESTION' }))

    expect(screen.getByRole('listitem')).toHaveTextContent('Question')
  })

  it('links a logged finding to the issue it became', () => {
    marks(aFindingMark({ status: 'LOGGED', issueKey: 'DPT-31' }))

    expect(screen.getByRole('listitem')).toHaveTextContent('Logged as DPT-31')
    expect(screen.getByRole('link', { name: 'DPT-31' })).toHaveAttribute('href', '/issues/DPT-31')
  })

  it.each([
    ['CLOSED' as const, 'Closed'],
    ['LOGGED' as const, 'Logged'],
  ])('reads a %s finding with no issue as %s', (status, label) => {
    marks(aFindingMark({ status, issueKey: null }))

    expect(screen.getByRole('listitem')).toHaveTextContent(label)
    expect(screen.getAllByRole('link')).toHaveLength(1)
  })

  it('draws nothing where nothing was found', () => {
    marks()

    expect(screen.queryByTestId('ReleaseContents.IssueFindings')).not.toBeInTheDocument()
  })
})

function release(contents: ReleaseContents) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
    if (path === '/releases/rel1/contents') return contents
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (path === '/projects/p1/members') return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  render(
    <TooltipProvider>
      <TestProviders
        client={createTestQueryClient()}
        route="/projects/p1/releases/rel1"
        userId="u1"
      >
        <ReleaseContentsView projectId="p1" releaseId="rel1" />
      </TestProviders>
    </TooltipProvider>,
  )
}

const held = (openFindingCount: number, findings: FindingMark[]) =>
  aReleaseContents({
    status: 'CUT',
    releaseAreas: [aReleaseArea()],
    issues: [aReleaseIssue({ key: 'DPT-1', findings })],
    openFindingCount,
  })

describe('the release page’s findings', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('counts what is left to verify, links the list and marks the row', async () => {
    release(held(2, [aFindingMark({ title: 'First' }), aFindingMark({ id: 'fn2', number: 2, title: 'Second' })]))

    expect(await screen.findByTestId('ReleaseContents.OpenFindingCount')).toHaveTextContent(
      '2 findings to verify',
    )
    expect(screen.getByTestId('ReleaseContents.FindingsLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings',
    )
    const row = screen.getByTestId('ReleaseContents.IssueRow')
    expect(within(row).getByRole('link', { name: '#2 Second' })).toBeInTheDocument()
  })

  it('keeps the link and drops the count once nothing is left to verify', async () => {
    release(held(0, []))

    expect(await screen.findByTestId('ReleaseContents.FindingsLink')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.OpenFindingCount')).not.toBeInTheDocument()
  })
})
