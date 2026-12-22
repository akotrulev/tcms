import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AreaProposal, ClassificationValue, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { ClassificationProposals } from './ClassificationProposals'

const PROJECT = 'p1'

const areas: ClassificationValue[] = [
  { id: 'a-pay', parentId: null, name: 'Payments', path: 'a_pay', color: null },
]

const refunds: AreaProposal = { name: 'Refunds', issueCount: 2, issueKeys: ['OLB-1', 'OLB-2'] }

function mockReads(proposals: () => AreaProposal[], keys: PermissionKey[] = ['project:settings']) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, PROJECT)
    if (path.endsWith('/area-proposals')) return proposals()
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderRegion(values: ClassificationValue[] = areas) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <ClassificationProposals projectId={PROJECT} areas={values} />
    </TestProviders>,
  )
  return userEvent.setup()
}

const addButton = () => screen.findByRole('button', { name: 'Add Refunds' })

describe('ClassificationProposals', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('renders nothing when no area is proposed', async () => {
    const get = mockReads(() => [])
    renderRegion()

    await waitFor(() => expect(get).toHaveBeenCalledWith('/projects/p1/area-proposals', expect.anything()))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Proposed areas' })).not.toBeInTheDocument())
  })

  it('shows a caller without project:settings the names and counts, and no action', async () => {
    mockReads(() => [refunds], ['project:read'])
    renderRegion()

    expect(await screen.findByTestId('Classification.ProposalList')).toHaveTextContent('Refunds2 issues')
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('says the read failed, and offers a retry', async () => {
    drivingAFailedRead()
    mockReads(() => {
      throw new ApiError(500, 'boom')
    })
    renderRegion()

    expect(await screen.findByTestId('Classification.Proposals.Retry')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Proposed areas' })).toBeInTheDocument()
  })

  it.each([
    ['unchanged', 'Refunds', { name: 'Refunds' }],
    ['blank', '   ', { name: 'Refunds' }],
    ['corrected', ' Returns ', { name: 'Refunds', newName: 'Returns' }],
  ])('adds a proposal whose name is %s', async (_case, typed, body) => {
    mockReads(() => [refunds])
    const post = vi.spyOn(api, 'post').mockResolvedValue(areas[0] as never)
    const user = renderRegion()

    await addButton()
    await user.clear(screen.getByRole('textbox'))
    await user.type(screen.getByRole('textbox'), typed)
    await user.click(await addButton())

    await waitFor(() => expect(post).toHaveBeenCalledWith('/projects/p1/area-proposals/accept', body))
  })

  it('maps a proposal to an existing area as soon as one is chosen', async () => {
    mockReads(() => [refunds])
    const post = vi.spyOn(api, 'post').mockResolvedValue(areas[0] as never)
    const user = renderRegion()

    await user.selectOptions(
      await screen.findByRole('combobox', { name: 'Use an existing area for Refunds' }),
      'a-pay',
    )

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/projects/p1/area-proposals/accept', {
        name: 'Refunds',
        areaId: 'a-pay',
      }),
    )
  })

  it('offers no mapping while the project has no area', async () => {
    mockReads(() => [refunds])
    renderRegion([])

    await addButton()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('re-reads the list after a dismiss, and goes away with the last proposal', async () => {
    let rows = [refunds]
    mockReads(() => rows)
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      rows = []
    }) as never)
    const user = renderRegion()

    await user.click(await screen.findByRole('button', { name: 'Dismiss Refunds' }))

    await waitFor(() => expect(screen.queryByTestId('Classification.ProposalList')).not.toBeInTheDocument())
    expect(post).toHaveBeenCalledWith('/projects/p1/area-proposals/dismiss', { name: 'Refunds' })
  })

  it('re-reads the list when the proposal was already decided', async () => {
    drivingAFailedWrite()
    let rows = [refunds]
    mockReads(() => rows)
    vi.spyOn(api, 'post').mockImplementation((async () => {
      rows = []
      throw new ApiError(404, 'No issue carries that name.')
    }) as never)
    const user = renderRegion()

    await user.click(await addButton())

    await waitFor(() => expect(screen.queryByTestId('Classification.ProposalList')).not.toBeInTheDocument())
  })

  it('shows a refused name under the row and keeps what was typed', async () => {
    drivingAFailedWrite()
    mockReads(() => [refunds])
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(400, 'Invalid.', { newName: ['A name is at most 150 characters.'] }),
    )
    const user = renderRegion()

    await addButton()
    await user.type(screen.getByRole('textbox'), ' too long')
    await user.click(await addButton())

    expect(await screen.findByRole('alert')).toHaveTextContent('at most 150 characters')
    expect(screen.getByRole('textbox')).toHaveValue('Refunds too long')
    expect(screen.getByRole('textbox')).toHaveAttribute('aria-invalid', 'true')
  })
})
