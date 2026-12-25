import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { Issue, IssueSummary, PermissionKey } from '../../api/types'
import { completionBases } from '../../lib/labels'
import { anIssue, anIssueSummary, anIssueType } from '../../test/fixtures'
import { heldPermissions } from '../../test/permissions'
import { drivingAFailedRead } from '../../test/renderFailures'
import { renderPanel } from './testSupport'
import { EpicsPanel } from './EpicsPanel'

const EPIC_TYPE = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC', countsTowardCompletion: false })
const EPIC = anIssueSummary({ key: 'ACME-101', title: 'Checkout rebuild', type: EPIC_TYPE })

const COUNTED = anIssue({
  key: 'ACME-101',
  title: 'Checkout rebuild',
  type: EPIC_TYPE,
  completion: {
    percent: 70,
    basis: 'ESTIMATE',
    done: 12,
    total: 17,
    excludedSpikes: 1,
    estimatedHoursDone: 214,
    estimatedHoursTotal: 306,
  },
})

function serving({
  epics = [EPIC],
  epic = COUNTED,
  permissions = ['project:read', 'issue:write'],
}: { epics?: IssueSummary[] | 'failing'; epic?: Issue | 'failing'; permissions?: PermissionKey[] } = {}) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    if (/^\/issues\?.*level=EPIC/.test(path)) {
      if (epics === 'failing') throw new Error('epics unavailable')
      return epics
    }
    if (/^\/issues\/[^/?]+$/.test(path)) {
      if (epic === 'failing') throw new Error('epic unavailable')
      return epic
    }
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderPanel(<EpicsPanel projectId="p1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('EpicsPanel', () => {
  it('lists each epic with its completion and the basis of it', async () => {
    serving()
    mount()

    const row = await screen.findByRole('link', { name: /Checkout rebuild/ })
    expect(row).toHaveAttribute('href', '/issues/ACME-101')
    const meter = await screen.findByTestId('ProjectOverview.Epics.Row.Completion')
    expect(within(meter).getByTestId('ProjectOverview.Epics.Row.Completion.Percent')).toHaveTextContent('70%')
    expect(within(meter).getByTestId('ProjectOverview.Epics.Row.Completion.Basis')).toHaveTextContent(
      completionBases.ESTIMATE,
    )
  })

  it('renders no meter for an epic whose completion did not arrive', async () => {
    serving({ epic: anIssue({ key: 'ACME-101', type: EPIC_TYPE }) })
    mount()

    expect(await screen.findByTestId('ProjectOverview.Epics.Row.NoCompletion')).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectOverview.Epics.Row.Completion')).not.toBeInTheDocument()
  })

  it('says an epic’s completion could not be read rather than that it has none', async () => {
    drivingAFailedRead()
    serving({ epic: 'failing' })
    mount()

    expect(await screen.findByTestId('ProjectOverview.Epics.Row.Failed')).toBeInTheDocument()
  })

  it('says a failed read failed, not that there are no epics', async () => {
    drivingAFailedRead()
    serving({ epics: 'failing' })
    mount()

    expect(await screen.findByTestId('ProjectOverview.Epics.Region.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectOverview.Epics.Region.Empty')).not.toBeInTheDocument()
  })

  it('says so where there are no epics', async () => {
    serving({ epics: [] })
    mount()

    expect(await screen.findByTestId('ProjectOverview.Epics.Region.Empty')).toHaveTextContent('No epics yet')
  })

  it('offers a new epic to who may write issues', async () => {
    serving()
    mount()

    await waitFor(() =>
      expect(screen.getByRole('link', { name: '+ New epic' })).toHaveAttribute('href', '/projects/p1/work/new'),
    )
  })

  it('disables a new epic for who may not', async () => {
    serving({ permissions: ['project:read'] })
    mount()

    await screen.findByTestId('ProjectOverview.Epics.Row')
    expect(screen.getByRole('button', { name: '+ New epic' })).toBeDisabled()
  })
})
