import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseChanges } from '../../api/types'
import { aReleaseChange, aReleaseChanges } from '../../test/fixtures'
import { drivingAFailedRead } from '../../test/renderFailures'
import { ChangesList } from './ChangesList'
import { CHANGES, renderAt } from './testSupport'

function serving(changes: ReleaseChanges) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/releases\/rel1\/changes$/.test(path)) return changes
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderAt(<ChangesList projectId="p1" stackId="st1" releaseId="rel1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('ChangesList', () => {
  it('shows the changes as served, each story opening on the Board', async () => {
    serving(aReleaseChanges({ items: CHANGES, total: 2 }))

    mount()

    const list = await screen.findByTestId('ShipRoom.Changes')
    expect(within(list).getAllByRole('listitem')).toHaveLength(2)
    expect(within(list).getByRole('link', { name: 'WEB-1' })).toHaveAttribute(
      'href',
      '/projects/p1/board?stack=st1&issue=WEB-1',
    )
    expect(screen.queryByText(/The newest/)).not.toBeInTheDocument()
  })

  it('says how many there are where only the newest are served', async () => {
    serving(aReleaseChanges({ items: CHANGES, total: 140 }))

    mount()

    expect(await screen.findByText('The newest 2 of 140 changes.')).toBeInTheDocument()
  })

  it('shows a change that names a case and no story', async () => {
    serving(
      aReleaseChanges({
        items: [aReleaseChange({ kind: 'CASE_PASSED', issueKey: null, caseKey: 'TC-7' })],
        total: 1,
      }),
    )

    mount()

    const list = await screen.findByTestId('ShipRoom.Changes')
    expect(list).toHaveTextContent('Case passed TC-7')
    expect(within(list).queryByRole('link')).not.toBeInTheDocument()
  })

  it('says so where nothing changed', async () => {
    serving(aReleaseChanges())

    mount()

    expect(await screen.findByTestId('ShipRoom.Changes.Region.Empty')).toHaveTextContent('Nothing changed')
  })

  it('shows a placeholder while the changes are read', () => {
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)

    mount()

    expect(screen.getByTestId('ShipRoom.Changes.Region.Loading')).toBeInTheDocument()
  })

  it('says the read failed, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))

    mount()

    expect(await screen.findByTestId('ShipRoom.Changes.Region.Retry')).toBeInTheDocument()
  })
})
