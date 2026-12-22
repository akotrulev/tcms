/** Plan 040 FE2: an issue's sorted values, Confirm and the proposed area (component tests; J1 and J3 are Q4's). */
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ClassificationDimension, Issue, PermissionKey } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { anAssistStatus, anIssue } from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { IssueSummaryLine } from './IssueSummaryLine'
import { SortingPanel } from './SortingPanel'

const AREA: ClassificationDimension = {
  id: 'd-area',
  key: 'area',
  name: 'Area',
  cardinality: 'MULTI',
  hierarchical: false,
  locked: false,
  appliesTo: 'BOTH',
  values: [{ id: 'a-pay', parentId: null, name: 'Payments', path: 'a-pay', color: null }],
}

interface World {
  ai?: boolean
  keys?: PermissionKey[]
  listsFail?: boolean
}

function mockReads({ ai = true, keys = MEMBER_KEYS, listsFail = false }: World = {}) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus(ai ? {} : { enabled: false, models: [] })
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (/\/classification$/.test(path)) {
      if (listsFail) throw new Error('down')
      return [AREA]
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderIn(children: React.ReactNode) {
  render(
    <TestProviders client={createTestQueryClient()} route="/issues/PRJ-1">
      <TooltipProvider>{children}</TooltipProvider>
    </TestProviders>,
  )
  return userEvent.setup()
}

const panel = (issue: Partial<Issue> = {}) => renderIn(<SortingPanel issue={anIssue(issue)} />)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('SortingPanel', () => {
  it('says the issue is waiting, with the way to AI work, when AI is on', async () => {
    mockReads()
    panel({ sortingPending: true })

    expect(await screen.findByTestId('Issue.SortingPending')).toHaveTextContent('Waiting to be sorted')
    expect(screen.getByRole('link', { name: 'AI work' })).toHaveAttribute('href', '/projects/p1/ai')
  })

  it('keeps the value of an issue whose lists did not load', async () => {
    drivingAFailedRead()
    mockReads({ listsFail: true })
    panel({ area: { id: 'a-old', name: 'Checkout' } })

    expect(await screen.findByTestId('Issue.Sorting.Failed')).toHaveTextContent('did not load')
    expect(screen.getByTestId('Issue.AreaSelect')).toHaveDisplayValue('Checkout')
  })

  it('sends only the cleared field, as null', async () => {
    mockReads()
    const issue = anIssue({ area: { id: 'a-pay', name: 'Payments' } })
    const patch = vi.spyOn(api, 'patch').mockResolvedValue({ ...issue, area: null })
    const user = renderIn(<SortingPanel issue={issue} />)
    await waitFor(() => expect(screen.getByTestId('Issue.AreaSelect')).toBeEnabled())

    await user.selectOptions(screen.getByTestId('Issue.AreaSelect'), '')

    await waitFor(() => expect(patch).toHaveBeenCalledTimes(1))
    expect(patch.mock.calls[0]?.[1]).toEqual({ areaId: null })
  })

  it('confirms through the confirm route', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue())
    const user = panel({ suggested: ['AREA'] })
    await waitFor(() => expect(screen.getByTestId('Issue.ConfirmSortingButton')).toBeEnabled())

    await user.click(screen.getByTestId('Issue.ConfirmSortingButton'))

    await waitFor(() => expect(post).toHaveBeenCalledWith('/issues/PRJ-1/sorting/confirm'))
  })

  it('offers no Confirm when nothing is suggested', () => {
    mockReads()
    panel()

    expect(screen.queryByTestId('Issue.ConfirmSortingButton')).not.toBeInTheDocument()
  })

  it('lets a Manager add the proposed area by its name', async () => {
    mockReads({ keys: MANAGER_KEYS })
    const post = vi.spyOn(api, 'post').mockResolvedValue(AREA.values[0])
    const user = panel({ proposedArea: 'Refunds' })

    await user.click(await screen.findByRole('button', { name: 'Add the area Refunds' }))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/projects/p1/area-proposals/accept', { name: 'Refunds' }),
    )
  })
})

describe('IssueSummaryLine', () => {
  const line = (issue: Partial<Issue> = {}) => renderIn(<IssueSummaryLine issue={anIssue(issue)} />)
  const open = async (user: ReturnType<typeof userEvent.setup>) => {
    await user.click(await screen.findByRole('button', { name: /refunds are slow/i }))
    return screen.getByRole('textbox', { name: 'Summary' })
  }

  it.each([
    ['Escape', '{Escape}'],
    ['an unchanged Enter', '{Enter}'],
  ])('writes nothing on %s', async (_name, keys) => {
    mockReads()
    const patch = vi.spyOn(api, 'patch')
    const user = line({ summary: 'Refunds are slow' })

    await user.type(await open(user), keys)

    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
    expect(patch).not.toHaveBeenCalled()
  })

  it('shows the old summary and why when the save is refused', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'patch').mockRejectedValue(new ApiError(400, 'One line, please.'))
    const user = line({ summary: 'Refunds are slow' })

    const box = await open(user)
    await user.clear(box)
    await user.type(box, 'Something else{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('One line, please.')
    expect(screen.getByTestId('Issue.Summary')).toHaveTextContent('Refunds are slow')
  })

  it('shows nothing to a reader when there is no summary', async () => {
    mockReads({ keys: ['project:read'] })
    line()

    await waitFor(() => expect(screen.queryByTestId('Issue.Summary')).not.toBeInTheDocument())
  })
})
