import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { IssueSummary } from '../../api/types'
import { anIssueSummary, anIssueType } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { BacklogPanel } from './BacklogPanel'
import { renderPanel } from './testSupport'

const EPIC = anIssueSummary({
  key: 'ACME-101',
  type: anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC', countsTowardCompletion: false }),
})

const BACKLOG = [
  anIssueSummary({ key: 'ACME-201', title: 'Remember delivery address', estimateHours: 8 }),
  anIssueSummary({ key: 'ACME-204', title: 'Currency symbol wrong in Swedish' }),
]

function serving({
  epics = [EPIC],
  backlog = BACKLOG,
}: { epics?: IssueSummary[]; backlog?: IssueSummary[] | 'failing' } = {}) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/issues\?.*level=EPIC/.test(path)) return epics
    if (/^\/issues\?.*unparented=true/.test(path)) {
      if (backlog === 'failing') throw new Error('backlog unavailable')
      return backlog
    }
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderPanel(<BacklogPanel projectId="p1" />)
const title = () => screen.getByTestId('ProjectOverview.Backlog.Title')

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('BacklogPanel', () => {
  it('is the unscheduled backlog on a project that has epics', async () => {
    serving()
    mount()

    await waitFor(() => expect(screen.getAllByTestId('ProjectOverview.Backlog.Row')).toHaveLength(2))
    expect(title()).toHaveTextContent('Unscheduled backlog')
    expect(screen.getByRole('link', { name: 'Remember delivery address' })).toHaveAttribute(
      'href',
      '/issues/ACME-201',
    )
    expect(screen.getByText('8h')).toBeInTheDocument()
  })

  it('is quick tasks on a project with no epics', async () => {
    serving({ epics: [] })
    mount()

    await waitFor(() => expect(title()).toHaveTextContent('Quick tasks'))
    expect(screen.getByText('no epic, no story, no ceremony')).toBeInTheDocument()
  })

  it('does not show the quick-tasks heading while the epics are read', () => {
    serving()
    mount()

    expect(title()).toHaveTextContent('Unscheduled backlog')
  })

  it('links the work table', () => {
    serving()
    mount()

    expect(screen.getByRole('link', { name: 'Open work table' })).toHaveAttribute('href', '/projects/p1/work')
  })

  it.each([
    [[EPIC], 'Nothing unscheduled'],
    [[], 'No tasks yet'],
  ])('says so where nothing is listed', async (epics, words) => {
    serving({ epics, backlog: [] })
    mount()

    await waitFor(() =>
      expect(screen.getByTestId('ProjectOverview.Backlog.Region.Empty')).toHaveTextContent(words),
    )
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    serving({ backlog: 'failing' })
    mount()

    expect(await screen.findByTestId('ProjectOverview.Backlog.Region.Retry')).toBeInTheDocument()
  })
})
