import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseProof } from '../../api/types'
import { aProofTotals, aReleaseProof } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { ObstacleList } from './ObstacleList'
import { PROOF, renderAt } from './testSupport'

function serving(proof: ReleaseProof) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/releases\/rel1\/proof$/.test(path)) return proof
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderAt(<ObstacleList releaseId="rel1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('ObstacleList', () => {
  it('numbers the obstacles in order, each naming its stories', async () => {
    serving(PROOF)

    mount()

    const rows = within(await screen.findByTestId('ShipRoom.Obstacles')).getAllByRole('listitem')
    expect(rows.map((row) => row.textContent?.slice(0, 2))).toEqual(['11', '21', '32', '41', '53'])
    expect(rows[2]).toHaveTextContent('WEB-2WEB-5')
  })

  it('says a story with no case does not hold a ready release back', async () => {
    serving(
      aReleaseProof({ verdict: 'READY', totals: aProofTotals({ issues: 2, built: 2, proven: 1, noCases: 1 }) }),
    )

    mount()

    expect(await screen.findByText('A story with no test case does not hold the cut back.')).toBeInTheDocument()
  })

  it('says so where nothing stands in the way', async () => {
    serving(aReleaseProof())

    mount()

    expect(await screen.findByTestId('ShipRoom.Obstacles.Region.Empty')).toHaveTextContent(
      'Nothing stands in the way',
    )
  })

  it('shows a placeholder while the proof is read', () => {
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)

    mount()

    expect(screen.getByTestId('ShipRoom.Obstacles.Region.Loading')).toBeInTheDocument()
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))

    mount()

    expect(await screen.findByTestId('ShipRoom.Obstacles.Region.Retry')).toBeInTheDocument()
  })
})
