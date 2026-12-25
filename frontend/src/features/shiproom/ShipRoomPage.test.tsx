import { screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { Stack } from '../../api/types'
import { aHomeActivity, aReleaseChanges, aStack } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { drivingAFailedRead } from '../../test/renderFailures'
import { ShipRoomPage } from './ShipRoomPage'
import { API, PROOF, WEB, renderAt } from './testSupport'

function serving(stacks: Stack[]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/stacks') return stacks
    if (/^\/me\/permissions/.test(path)) return heldPermissions(MEMBER_KEYS)
    if (/^\/releases\/rel1\/proof$/.test(path)) return PROOF
    if (/^\/releases\/rel1\/changes$/.test(path)) return aReleaseChanges()
    if (/^\/home\/activity/.test(path)) return aHomeActivity()
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () =>
  renderAt(
    <Routes>
      <Route path="/projects/:projectId/ship-room" element={<ShipRoomPage />} />
    </Routes>,
  )

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('ShipRoomPage', () => {
  it('keeps its title and links the proof map of the stack on screen', async () => {
    serving([WEB, API])

    mount()

    expect(screen.getByRole('heading', { level: 1, name: 'Ship room' })).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Proof map' })).toHaveAttribute(
      'href',
      '/projects/p1/ship-room/proof?stack=st1',
    )
    expect(screen.getByRole('combobox', { name: 'Stack' })).toHaveValue('st1')
  })

  it('offers no stack picker where there is one stack', async () => {
    serving([WEB])

    mount()

    await screen.findByTestId('ShipRoom.Verdict')
    expect(screen.queryByTestId('ShipRoom.StackPicker')).not.toBeInTheDocument()
  })

  it('says so where the stack has no open release', async () => {
    serving([aStack({ openRelease: null })])

    mount()

    expect(await screen.findByTestId('ShipRoom.Sprint.NoRelease')).toHaveTextContent('No open release')
  })

  it('says the stacks could not be read, with a retry', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'Server Error'))

    mount()

    expect(await screen.findByTestId('ShipRoom.Sprint.Retry')).toBeInTheDocument()
    expect(screen.queryByTestId('ShipRoom.ProofLink')).not.toBeInTheDocument()
  })
})
