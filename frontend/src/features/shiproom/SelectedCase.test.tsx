import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey } from '../../api/types'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { SelectedCase } from './SelectedCase'
import { BLOCKED, FAILING, PROOF, renderAt } from './testSupport'

function serving(keys: PermissionKey[] = MEMBER_KEYS) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/me\/permissions/.test(path)) return heldPermissions(keys)
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const RAN = { issue: FAILING, linked: FAILING.cases[1] }
const NEVER_RAN = { issue: BLOCKED, linked: BLOCKED.cases[0] }

const mount = (picked = RAN) =>
  renderAt(<SelectedCase proof={PROOF} picked={picked} />, '/projects/p1/ship-room/proof?case=c2')

const again = () => screen.getByRole('button', { name: 'Run again' })

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('SelectedCase', () => {
  it('links the newest result, with the way back to the map', async () => {
    serving()

    mount()

    expect(screen.getByRole('link', { name: 'Open the result' })).toHaveAttribute(
      'href',
      `/projects/p1/runs/r1/executions/ex2?mode=focus&from=${encodeURIComponent('/projects/p1/ship-room/proof?case=c2')}`,
    )
  })

  it('says a case was not run for this release, with no result to open', () => {
    serving()

    mount(NEVER_RAN)

    expect(screen.getByText('Not run for this release')).toBeInTheDocument()
    expect(screen.getByText('Not named')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Open the result' })).not.toBeInTheDocument()
  })

  it('shows "Run again" disabled with the reason to who may not start a run', async () => {
    serving(['project:read'])

    mount()

    await waitFor(() => expect(again()).toHaveAttribute('title', expect.stringMatching(/\S/)))
    expect(again()).toBeDisabled()
  })

  it('offers a run of an unapproved case again, with the override', async () => {
    drivingAFailedWrite()
    serving()
    const post = vi
      .spyOn(api, 'post')
      .mockRejectedValue(new ApiError(409, 'Conflict', { detail: 'TC-2 is not approved' } as never))
    mount()
    await waitFor(() => expect(again()).toBeEnabled())

    await userEvent.click(again())

    expect(await screen.findByRole('alert')).toBeInTheDocument()
    const anyway = () => screen.getByRole('button', { name: 'Run anyway' })
    await waitFor(() => expect(anyway()).toBeEnabled())
    await userEvent.click(anyway())
    await waitFor(() =>
      expect(post).toHaveBeenLastCalledWith(
        '/projects/p1/runs',
        expect.objectContaining({ caseIds: ['c2'], overrideApprovalGate: true }),
        expect.anything(),
      ),
    )
  })

  it('says why a run was refused where an override would not help', async () => {
    drivingAFailedWrite()
    serving()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(500, 'Server Error'))
    mount()
    await waitFor(() => expect(again()).toBeEnabled())

    await userEvent.click(again())

    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Run anyway' })).not.toBeInTheDocument()
  })
})
