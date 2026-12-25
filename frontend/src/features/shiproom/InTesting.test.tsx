import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { HomeRelease } from '../../api/types'
import { aHomeActivity } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { InTesting } from './InTesting'
import { CUT_RELEASES, renderAt } from './testSupport'

function serving(releases: HomeRelease[]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/home\/activity\?projectId=p1&since=1d$/.test(path)) return aHomeActivity({ releases })
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderAt(<InTesting projectId="p1" stackName="Web" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('InTesting', () => {
  it("lists only this project's releases of the stack, marking one in production", async () => {
    serving(CUT_RELEASES)

    mount()

    const [row, ...others] = within(await screen.findByTestId('ShipRoom.InTesting')).getAllByRole('listitem')
    expect(others).toHaveLength(0)
    expect(row).toHaveTextContent('Web 2.3.1')
    expect(row).toHaveTextContent('In production')
  })

  it('says so where the stack has none', async () => {
    serving([])

    mount()

    expect(await screen.findByTestId('ShipRoom.InTesting.Region.Empty')).toHaveTextContent(
      'Nothing being tested',
    )
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))

    mount()

    expect(await screen.findByTestId('ShipRoom.InTesting.Region.Retry')).toBeInTheDocument()
  })
})
