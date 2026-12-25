import { render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { anEpicTimeRollup, anIssueSummary, anIssueType } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { EstimateAccuracyPanel } from './EstimateAccuracyPanel'

const EPIC = anIssueType({ level: 'EPIC' })

function mockEpics(rollups: Record<string, { estimateHours: number; approvedHours: number }>) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/issues\?/.test(path)) {
      return [
        ...Object.keys(rollups).map((key) => anIssueSummary({ key, title: `Epic ${key}`, type: EPIC })),
        anIssueSummary({ key: 'PRJ-9', title: 'Epic nobody may read', type: EPIC }),
      ]
    }
    const key = /^\/time\/rollup\/epics\/([^/]+)$/.exec(path)?.[1]
    if (key && rollups[key]) return anEpicTimeRollup({ epicKey: key, ...rollups[key] })
    throw new ApiError(403, 'You may not read this epic’s time.', null)
  }) as never)
}

function renderPanel() {
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <EstimateAccuracyPanel projectId="p1" />
    </TestProviders>,
  )
}

describe('EstimateAccuracyPanel', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    drivingAFailedRead()
    mockEpics({
      'PRJ-1': { estimateHours: 10, approvedHours: 15 },
      'PRJ-2': { estimateHours: 10, approvedHours: 8 },
      'PRJ-3': { estimateHours: 10, approvedHours: 10 },
      'PRJ-4': { estimateHours: 0, approvedHours: 4 },
    })
  })

  it.each([
    ['PRJ-1', 'over its estimate', '+50%'],
    ['PRJ-2', 'under its estimate', '−20%'],
    ['PRJ-3', 'exactly on its estimate', '0%'],
  ])('signs the drift of %s, which is %s', async (key, _state, drift) => {
    renderPanel()

    const row = await screen.findByTestId(`estimate-accuracy-${key}`)
    expect(await within(row).findByText(drift)).toBeInTheDocument()
  })

  it('draws no drift for an epic nobody estimated', async () => {
    renderPanel()

    const row = await screen.findByTestId('estimate-accuracy-PRJ-4')
    expect(await within(row).findByText('4h')).toBeInTheDocument()
    expect(within(row).getByText('—')).toBeInTheDocument()
  })

  it('keeps an epic whose time is refused, with no figures in its row', async () => {
    renderPanel()

    const row = await screen.findByTestId('estimate-accuracy-PRJ-9')
    expect(within(row).getByRole('link', { name: /Epic nobody may read/ })).toBeInTheDocument()
    expect(within(row).getAllByText('—')).toHaveLength(3)
  })
})
