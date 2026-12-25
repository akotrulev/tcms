import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { RepositoryDashboard } from '../../api/types'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestHealthPanel } from './TestHealthPanel'
import { renderPanel } from './testSupport'

const dashboard = (byLastRun: RepositoryDashboard['byLastRun']): RepositoryDashboard => ({
  generatedAt: '2026-08-01T09:00:00Z',
  lifecycle: [],
  health: [],
  healthComputedAt: '2026-08-01T08:00:00Z',
  byFeature: [],
  byOwner: [],
  byLastRun,
  automationCoverage: {
    automated: 0,
    toBeAutomated: 0,
    manual: 0,
    notAutomatable: 0,
    coveragePercent: 0,
  },
  recentActivity: [],
})

function serving(body: RepositoryDashboard) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/projects\/p1\/dashboard(\?|$)/.test(path)) return body
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderPanel(<TestHealthPanel projectId="p1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('TestHealthPanel', () => {
  it('counts each case’s latest run by outcome, and links runs, plans and cases', async () => {
    serving(
      dashboard([
        {
          id: 'f1',
          label: 'Payments',
          segments: [
            { key: 'PASSED', count: 48, filter: {} },
            { key: 'FAILED', count: 2, filter: {} },
            { key: 'NEVER_RUN', count: 3, filter: {} },
          ],
        },
      ]),
    )
    mount()

    expect(await screen.findByTestId('ProjectOverview.TestHealth.PASSED')).toHaveTextContent('48')
    expect(screen.getByTestId('ProjectOverview.TestHealth.FAILED')).toHaveTextContent('2')
    expect(screen.getByTestId('ProjectOverview.TestHealth.NEVER_RUN')).toHaveTextContent('3')
    expect(screen.getByRole('link', { name: 'Runs' })).toHaveAttribute('href', '/projects/p1/runs')
    expect(screen.getByRole('link', { name: 'Plans' })).toHaveAttribute('href', '/projects/p1/plans')
    expect(screen.getByRole('link', { name: 'Cases' })).toHaveAttribute('href', '/projects/p1/cases')
  })

  it('says nothing has run rather than drawing an empty bar', async () => {
    serving(dashboard([]))
    mount()

    expect(await screen.findByTestId('ProjectOverview.TestHealth.None')).toBeInTheDocument()
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))
    mount()

    expect(await screen.findByTestId('ProjectOverview.TestHealth.Region.Retry')).toBeInTheDocument()
  })
})
