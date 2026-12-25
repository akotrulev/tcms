import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, ReleaseProof } from '../../api/types'
import { aProofTotals, aReleaseProof } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { drivingAFailedRead } from '../../test/renderFailures'
import { PROOF, READY_PROOF, renderAt } from './testSupport'
import { VerdictHero } from './VerdictHero'

function serving(proof: ReleaseProof | 'failing', keys: PermissionKey[] = MEMBER_KEYS) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/me\/permissions/.test(path)) return heldPermissions(keys)
    if (/^\/releases\/rel1\/proof$/.test(path)) {
      if (proof === 'failing') throw new ApiError(500, 'Server Error')
      return proof
    }
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const mount = () => renderAt(<VerdictHero projectId="p1" releaseId="rel1" />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('VerdictHero', () => {
  it('shows a placeholder while the proof is read', () => {
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)

    mount()

    expect(screen.getByTestId('ShipRoom.Verdict.Region.Loading')).toBeInTheDocument()
  })

  it('says the read failed and reads again on retry', async () => {
    drivingAFailedRead()
    const get = serving('failing')
    mount()
    await screen.findByTestId('ShipRoom.Verdict.Region.Error')
    const before = get.mock.calls.length

    await userEvent.click(screen.getByTestId('ShipRoom.Verdict.Region.Retry'))

    await waitFor(() => expect(get.mock.calls.length).toBeGreaterThan(before))
  })

  it('counts one thing in the way in the singular', async () => {
    serving(aReleaseProof({ verdict: 'NOT_READY', totals: aProofTotals({ issues: 1, built: 1, failing: 1 }) }))

    mount()

    expect(await screen.findByRole('heading', { name: '1 thing stands in the way.' })).toBeInTheDocument()
  })

  it('says nothing stands in the way of a ready release', async () => {
    serving(READY_PROOF)

    mount()

    expect(
      await screen.findByRole('heading', { name: 'Nothing stands in the way of the cut.' }),
    ).toBeInTheDocument()
  })

  it('links the cut for who may cut', async () => {
    serving(READY_PROOF, MANAGER_KEYS)

    mount()

    expect(await screen.findByTestId('ShipRoom.CutLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/cut',
    )
  })

  it('offers no cut to who may not', async () => {
    const get = serving(READY_PROOF)
    mount()
    await screen.findByTestId('ShipRoom.Verdict')
    await waitFor(() => expect(get.mock.calls.some(([path]) => path.startsWith('/me/permissions'))).toBe(true))

    expect(screen.queryByTestId('ShipRoom.CutLink')).not.toBeInTheDocument()
  })

  it('counts the blocked stories under Unblocked, and links each gauge', async () => {
    serving(PROOF)

    mount()

    const unblocked = await screen.findByTestId('ShipRoom.Gauge.Unblocked')
    expect(unblocked).toHaveTextContent('1 blocked')
    expect(screen.getByTestId('ShipRoom.Gauge.Proven')).toHaveAttribute(
      'href',
      '/projects/p1/ship-room/proof?stack=st1',
    )
    expect(unblocked).toHaveAttribute('href', '/projects/p1/board?stack=st1')
  })

  it('shows 0 of 0 for a release with no story', async () => {
    serving(aReleaseProof())

    mount()

    const verdict = await screen.findByTestId('ShipRoom.Verdict')
    expect(within(verdict).getByTestId('ShipRoom.Gauge.Built')).toHaveTextContent('0 of 0')
    expect(within(verdict).getByTestId('ShipRoom.Gauge.Unblocked')).toHaveTextContent('none blocked')
  })
})
