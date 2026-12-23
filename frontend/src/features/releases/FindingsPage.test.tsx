import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type { FindingSummary, FindingSummaryPage } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import {
  aFindingSummary,
  aFindingSummaryPage,
  aReleaseContents,
  aStack,
  aUserRef,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { FindingsPage } from './FindingsPage'

/** Plan 046, S2 — the list, its filters in the address and its states. */

const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })

let asked: URLSearchParams[]

/** `serves` answers each list query; the probe for "any finding at all" is the one of size 1. */
function serve(serves: (query: URLSearchParams) => FindingSummaryPage) {
  asked = []
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    const url = new URL(path, 'http://tcms.test')
    if (url.pathname === '/projects/p1/findings') {
      if (url.searchParams.get('size') !== '1') asked.push(url.searchParams)
      return serves(url.searchParams)
    }
    if (path === '/releases/rel1/contents') {
      return aReleaseContents({
        status: 'CUT',
        stackName: 'Backend',
        version: '2.4.0',
        areas: [{ id: 'a-pay', name: 'Payments' }],
      })
    }
    if (path === '/projects/p1/members') return [MILO, NORA]
    if (path.startsWith('/projects/p1/stacks')) return [aStack({ id: 'st1', name: 'Backend' })]
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

const listed = (items: FindingSummary[], total = items.length) =>
  aFindingSummaryPage({ items, total })

function Address() {
  return <output data-testid="Address">{useLocation().search}</output>
}

function open(search = '') {
  render(
    <AnnouncerProvider>
      <TooltipProvider>
        <TestProviders
          client={createTestQueryClient()}
          route={`/projects/p1/releases/rel1/findings${search}`}
          userId={NORA.id}
        >
          <Address />
          <Routes>
            <Route
              path="/projects/:projectId/releases/:releaseId/findings"
              element={<FindingsPage />}
            />
          </Routes>
        </TestProviders>
      </TooltipProvider>
    </AnnouncerProvider>,
  )
  return userEvent.setup()
}

const lastQuery = () => Object.fromEntries(asked[asked.length - 1])
const address = () => screen.getByTestId('Address').textContent
const rows = () => screen.findAllByTestId('Findings.Row')

describe('the findings list', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('opens on what is left to verify', async () => {
    serve(() => listed([aFindingSummary()]))
    open()

    await rows()
    expect(lastQuery()).toEqual({ releaseId: 'rel1', status: 'OPEN', size: '50' })
    expect(screen.getByTestId('Findings.StatusFilter')).toHaveDisplayValue('To verify')
  })

  it('reads a row: title, kind, severity, where, whose and whether it is complete', async () => {
    serve(() =>
      listed([
        aFindingSummary({
          id: 'fn7',
          number: 7,
          title: 'Total is wrong',
          kind: 'QUESTION',
          severity: 'HIGH',
          foundInKey: 'DPT-12',
          stackId: 'st1',
          owner: MILO,
        }),
      ]),
    )
    open()

    const [row] = await rows()
    expect(within(row).getByRole('link', { name: 'Total is wrong' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings/fn7',
    )
    expect(row).toHaveTextContent('Question')
    expect(row).toHaveTextContent('High')
    expect(row).toHaveTextContent('Milo')
    expect(row).toHaveTextContent('Not complete')
    expect(within(row).getByRole('link', { name: 'DPT-12' })).toHaveAttribute('href', '/issues/DPT-12')
    await waitFor(() => expect(row).toHaveTextContent('Backend'))
  })

  it('reads a logged row by the issue it became, with no fix side, finder or owner', async () => {
    serve(() =>
      listed([aFindingSummary({ status: 'LOGGED', issueKey: 'DPT-31', owner: null })]),
    )
    open('?status=LOGGED')

    const [row] = await rows()
    expect(row).toHaveTextContent('Not sure')
    expect(row).toHaveTextContent('No issue')
    expect(row).toHaveTextContent('Nobody')
    expect(row).not.toHaveTextContent('Not complete')
    expect(within(row).getByRole('link', { name: 'DPT-31' })).toBeInTheDocument()
  })

  it.each([
    ['Findings.StatusFilter', 'CLOSED', '?status=CLOSED', { status: 'CLOSED' }],
    ['Findings.KindFilter', 'QUESTION', '?kind=QUESTION', { status: 'OPEN', kind: 'QUESTION' }],
    ['Findings.OwnerFilter', 'mine', '?owner=mine', { status: 'OPEN', ownerId: 'u1' }],
    ['Findings.OwnerFilter', 'nobody', '?owner=nobody', { status: 'OPEN', unowned: 'true' }],
    ['Findings.OwnerFilter', 'u2', '?owner=u2', { status: 'OPEN', ownerId: 'u2' }],
    ['Findings.AreaFilter', 'a-pay', '?area=a-pay', { status: 'OPEN', areaId: 'a-pay' }],
    ['Findings.AreaFilter', 'none', '?area=none', { status: 'OPEN', noArea: 'true' }],
    ['Findings.StackFilter', 'st1', '?stack=st1', { status: 'OPEN', stackId: 'st1' }],
  ])('keeps %s = %s in the address and asks by it', async (testId, value, search, query) => {
    serve(() => listed([aFindingSummary()]))
    const user = open()
    await rows()
    await screen.findByRole('option', { name: 'Milo' })
    await screen.findByRole('option', { name: 'Payments' })

    await user.selectOptions(screen.getByTestId(testId), value)

    await waitFor(() => expect(lastQuery()).toEqual({ releaseId: 'rel1', size: '50', ...query }))
    expect(address()).toBe(search)
  })

  it('asks for any status, and leaves the address clean again for To verify', async () => {
    serve(() => listed([aFindingSummary()]))
    const user = open()
    await rows()

    await user.selectOptions(screen.getByTestId('Findings.StatusFilter'), 'all')
    await waitFor(() => expect(lastQuery()).toEqual({ releaseId: 'rel1', size: '50' }))
    await user.selectOptions(screen.getByTestId('Findings.StatusFilter'), 'OPEN')

    await waitFor(() => expect(address()).toBe(''))
  })

  it('says nothing was found yet when the release holds no finding', async () => {
    serve(() => listed([]))
    open()

    expect(await screen.findByTestId('Findings.Empty')).toHaveTextContent('Nothing found yet')
  })

  it('says nothing matches when the release holds findings the filters hide, and shows them', async () => {
    serve((query) => {
      if (query.get('size') === '1') return listed([aFindingSummary()])
      return query.get('status') === null ? listed([aFindingSummary()]) : listed([])
    })
    const user = open()

    expect(await screen.findByTestId('Findings.NoMatch')).toHaveTextContent('Nothing matches')
    await user.click(screen.getByTestId('Findings.ShowAll'))

    expect(await rows()).toHaveLength(1)
    expect(address()).toBe('?status=all')
  })

  it('pages through a long list and starts over when a filter changes', async () => {
    serve((query) =>
      aFindingSummaryPage({
        items: [aFindingSummary()],
        page: Number(query.get('page') ?? 0),
        total: 120,
      }),
    )
    const user = open()
    await rows()
    expect(screen.getByTestId('Findings.PreviousPage')).toBeDisabled()

    await user.click(screen.getByTestId('Findings.NextPage'))
    await screen.findByText('Page 2 of 3')
    expect(lastQuery()).toMatchObject({ page: '1' })
    await user.click(screen.getByTestId('Findings.PreviousPage'))
    await screen.findByText('Page 1 of 3')
    expect(address()).toBe('')

    await user.click(screen.getByTestId('Findings.NextPage'))
    await user.selectOptions(await screen.findByTestId('Findings.KindFilter'), 'BUG')
    await waitFor(() => expect(address()).toBe('?kind=BUG'))
  })

  it('ignores what the address holds that is no filter', async () => {
    serve(() => listed([aFindingSummary()]))
    open('?status=NOPE&kind=NOPE&page=-3')

    await rows()
    expect(lastQuery()).toEqual({ releaseId: 'rel1', status: 'OPEN', size: '50' })
  })

  it('keeps the filters when the list cannot be read, and reads it again on request', async () => {
    drivingAFailedRead()
    let fail = true
    serve(() => {
      if (fail) throw new ApiError(500, 'boom')
      return listed([aFindingSummary()])
    })
    const user = open()

    const error = await screen.findByTestId('Findings.Content.Error')
    expect(screen.getByTestId('Findings.KindFilter')).toBeInTheDocument()
    fail = false
    await user.click(within(error).getByTestId('Findings.Content.Retry'))

    expect(await rows()).toHaveLength(1)
  })
})
