import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { BudgetBurn } from '../../api/types'
import { aBudgetBurn } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { BudgetBurnPanel } from './BudgetBurnPanel'
import { renderPanel } from './testSupport'

function serving(burn: BudgetBurn) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/projects\/p1\/budget-burn$/.test(path)) return burn
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderPanel(<BudgetBurnPanel projectId="p1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('BudgetBurnPanel', () => {
  it('draws the burn against an hours ceiling, and never a currency', async () => {
    serving(aBudgetBurn({ basis: 'HOURS', budgetHours: 600, approvedHours: 418, burnPercent: 70 }))
    mount()

    expect(await screen.findByTestId('ProjectOverview.Budget.Hours')).toHaveTextContent('418h / 600h')
    expect(screen.getByTestId('ProjectOverview.Budget.Meter.Percent')).toHaveTextContent('70%')
    expect(screen.queryByText(/€|CHF|\$/)).not.toBeInTheDocument()
  })

  it('draws a money ceiling as hours alone, and an unpriceable one as unknown', async () => {
    serving(aBudgetBurn({ basis: 'MONEY', budgetHours: null, approvedHours: 418 }))
    mount()

    expect(await screen.findByTestId('ProjectOverview.Budget.Hours')).toHaveTextContent(/^418h$/)
    expect(screen.getByTestId('ProjectOverview.Budget.Meter.Unknown')).toHaveTextContent('unknown')
  })

  it('draws an overrun past 100% rather than clamping it', async () => {
    serving(aBudgetBurn({ basis: 'HOURS', budgetHours: 500, approvedHours: 512, burnPercent: 102.4 }))
    mount()

    expect(await screen.findByTestId('ProjectOverview.Budget.Meter.Percent')).toHaveTextContent('102%')
  })

  it('draws nothing for a project with no budget', async () => {
    serving(aBudgetBurn())
    const { client } = mount()

    await waitFor(() => expect(client.isFetching()).toBe(0))
    expect(screen.queryByTestId('ProjectOverview.Budget')).not.toBeInTheDocument()
  })

  it('says a failed read failed rather than disappearing', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))
    mount()

    expect(await screen.findByTestId('ProjectOverview.Budget.Region.Retry')).toBeInTheDocument()
  })
})
