import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { PermissionKey, ReleaseSummary, Stack } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { aProject, aReadinessSummary, aReleaseSummary, aReleaseTesting, aStack } from '../../test/fixtures'
import { ReleaseListPage } from './ReleaseListPage'

/**
 * `releases.html`, re-based on stacks (plan 036), and the things on it that are requirements.
 *
 * 1. **AC17** — each stack is a group, its open release first, then cut, then closed newest first;
 *    filters by stack and by state live in the URL; there is no "New release" and no "Mark released".
 * 2. **AC4** — a project with no active stack is told to add one in Settings → Stacks: a link for a
 *    Manager, the sentence alone for anybody else.
 * 3. **`no run yet`, and never `0/0`** (D-d): an untested version and a clean version are not the
 *    same claim.
 */

const PROJECT = 'p1'

const BACKEND = aStack({ id: 'st-be', name: 'Backend', position: 0 })
const FRONTEND = aStack({ id: 'st-fe', name: 'Frontend', position: 1 })
const MOBILE = aStack({ id: 'st-mo', name: 'Mobile', position: 2, archivedAt: '2026-11-01T00:00:00Z', openRelease: null })

function release(overrides: Partial<ReleaseSummary>): ReleaseSummary {
  return aReleaseSummary({ stackId: 'st-be', stackName: 'Backend', ...overrides })
}

function mockReads(
  releases: ReleaseSummary[],
  stacks: Stack[] = [BACKEND, FRONTEND, MOBILE],
  permissions: PermissionKey[] = MEMBER_KEYS,
) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions, {}, PROJECT)
    // Anchored so `/projects/{id}/releases` cannot be served the project body, and vice versa.
    if (/^\/projects\/[^/]+\/releases$/.test(path)) return releases
    if (/^\/projects\/[^/]+\/stacks/.test(path)) return stacks
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT, name: 'Acme Storefront' })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function Where() {
  const location = useLocation()
  return <span data-testid="Where">{location.search}</span>
}

function renderPage(search = '') {
  return render(
    <TestProviders client={createTestQueryClient()} route={`/projects/${PROJECT}/releases${search}`}>
      <Routes>
        <Route
          path="/projects/:projectId/releases"
          element={
            <>
              <ReleaseListPage />
              <Where />
            </>
          }
        />
      </Routes>
    </TestProviders>,
  )
}

const MIXED = [
  // The server's order is stack, state, newest first; this deliberately breaks the state order
  // inside Backend so the assertion is about the screen's rule and not the fixture's luck.
  release({ id: 'be-23', version: '2.3.0', status: 'CLOSED', closedAt: '2026-08-07T09:00:00Z' }),
  release({ id: 'be-24', version: '2.4.0', status: 'OPEN', targetDate: '2026-09-18' }),
  release({ id: 'be-22', version: '2.2.0', status: 'CLOSED', closedAt: '2026-06-07T09:00:00Z' }),
  release({ id: 'be-23c', version: '2.3.1', status: 'CUT', cutAt: '2026-08-20T09:00:00Z' }),
  release({ id: 'fe-1', stackId: 'st-fe', stackName: 'Frontend', version: '5.0.0', status: 'OPEN' }),
  release({ id: 'mo-1', stackId: 'st-mo', stackName: 'Mobile', version: '1.9.0', status: 'CLOSED', closedAt: '2026-05-01T00:00:00Z' }),
]

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('grouped by stack (AC17)', () => {
  it('draws one group per active stack in stack order, the open release first, then cut, then closed newest first', async () => {
    mockReads(MIXED)
    renderPage()

    await screen.findAllByTestId('Releases.Group')
    const groups = screen.getAllByTestId('Releases.Group')

    expect(groups.map((group) => within(group).getByTestId('Releases.Group.Name').textContent)).toEqual([
      'Backend',
      'Frontend',
    ])
    const backend = within(groups[0]).getAllByTestId('Releases.Row.Version').map((cell) => cell.textContent)
    expect(backend).toEqual(['2.4.0', '2.3.1', '2.3.0', '2.2.0'])
    expect(
      within(groups[0]).getAllByTestId('Releases.Row.State').map((cell) => cell.textContent),
    ).toEqual(['Open', 'Cut', 'Closed', 'Closed'])
  })

  it('shows the open release’s target date, description, in / targeting counts and readiness', async () => {
    mockReads([
      release({
        id: 'be-24',
        version: '2.4.0',
        description: 'Checkout rebuild and the provider swap',
        targetDate: '2026-09-18',
        includedCount: 21,
        targetingCount: 6,
        readiness: aReadinessSummary({
          verdict: 'NOT_READY',
          storiesDone: 21,
          storiesTotal: 27,
          linkedCases: 63,
          hasRun: true,
          casesPassed: 61,
          casesFailed: 2,
        }),
      }),
    ])
    renderPage()

    await screen.findByTestId('Releases.Table')

    expect(screen.getByTestId('Releases.Row.Version')).toHaveTextContent('2.4.0')
    expect(screen.getByText('Checkout rebuild and the provider swap')).toBeInTheDocument()
    expect(screen.getByTestId('Releases.Row.Counts')).toHaveTextContent('21 in · 6 targeting')
    expect(screen.getByTestId('Releases.Row.Stories')).toHaveTextContent('21/27')
    expect(screen.getByTestId('Releases.Row.Tests')).toHaveTextContent('61/63')
    expect(screen.getByTestId('Releases.Row.Readiness')).toHaveTextContent('Not ready')
  })

  it('collapses archived stacks at the end and opens them on request', async () => {
    mockReads(MIXED)
    const user = userEvent.setup()
    renderPage()

    const toggle = await screen.findByTestId('Releases.Archived.Toggle')
    expect(toggle).toHaveTextContent('Archived stacks (1)')
    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByText('1.9.0')).not.toBeInTheDocument()
    expect(screen.getAllByTestId('Releases.Group')).toHaveLength(2)

    await user.click(toggle)

    expect(toggle).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByText('1.9.0')).toBeInTheDocument()
    expect(screen.getAllByTestId('Releases.Group')).toHaveLength(3)
  })

  it('reads a closed release as Closed with no verdict, and keeps it on the page, dimmed', async () => {
    mockReads([
      release({
        id: 'be-23',
        version: '2.3.0',
        status: 'CLOSED',
        closedAt: '2026-08-07T09:00:00Z',
        // Deliberately not READY: it shipped, so the question the verdict answers is answered.
        readiness: aReadinessSummary({ verdict: 'NOT_READY', hasRun: true, casesPassed: 47, casesFailed: 1, linkedCases: 48 }),
      }),
    ])
    renderPage()

    await screen.findByTestId('Releases.Table')
    expect(screen.getByTestId('Releases.Row.State')).toHaveTextContent('Closed')
    expect(screen.queryByTestId('Releases.Row.Readiness')).not.toBeInTheDocument()
    expect(screen.queryByText('Not ready')).not.toBeInTheDocument()
  })

  it.each([
    ['a cut release, nothing counted yet', { status: 'CUT' }, {}, '0 passed0 failed0 left'],
    ['a cut release', { status: 'CUT' }, { passed: 3, retest: 1, notTested: 1 }, '3 passed0 failed2 left'],
    ['a closed one that was tested', { status: 'CLOSED' }, { failed: 2 }, '0 passed2 failed0 left'],
  ] as const)('counts the verdicts of %s', async (_, state, counts, said) => {
    mockReads([release({ ...state, testing: aReleaseTesting(counts) })])
    renderPage()

    expect(await screen.findByTestId('Releases.TestingCounts')).toHaveTextContent(said)
  })

  it.each([
    ['closed by import, with nothing counted', aReleaseTesting()],
    ['closed with no testing at all', null],
  ])('says nothing for a release %s', async (_, testing) => {
    mockReads([release({ status: 'CLOSED', testing })])
    renderPage()

    expect(await screen.findByTestId('Releases.Row.NoTesting')).toHaveTextContent('—')
  })

  it.each([
    ['CUT', '2026-12-22T09:00:00Z', 'In production'],
    ['CUT', null, 'Cut'],
    ['CLOSED', '2026-12-22T09:00:00Z', 'Closed'],
  ] as const)('reads a %s release marked at %s as %s', async (status, productionAt, said) => {
    mockReads([release({ status, productionAt })])
    renderPage()

    expect(await screen.findByTestId('Releases.Row.State')).toHaveTextContent(said)
  })

  it('offers no way to create a release or mark one released', async () => {
    mockReads(MIXED, undefined, MANAGER_KEYS)
    renderPage()

    await screen.findAllByTestId('Releases.Table')

    expect(screen.queryByText(/new release/i)).not.toBeInTheDocument()
    expect(screen.queryByText(/mark released/i)).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /new release/i })).not.toBeInTheDocument()
  })

  it('carries the panel foot about version ordering and the per-stack uniqueness note', async () => {
    mockReads([release({})])
    renderPage()

    const foot = await screen.findByTestId('Releases.Foot')
    expect(foot).toHaveTextContent('2.10 sorts after 2.5')
    expect(screen.getByTestId('Releases.Scope')).toHaveTextContent('unique within a stack')
  })

  it('keeps the uniqueness note one sentence, not three flex columns beside the icon', async () => {
    mockReads([release({})])
    renderPage()

    const scope = await screen.findByTestId('Releases.Scope')
    const sentence = within(scope).getByText(/A version is unique/)
    expect(sentence).not.toBe(scope)
    expect(sentence).toContainElement(within(scope).getByText('within a stack'))
  })
})

describe('the tests cell says `no run yet`, and does NOT draw a zero meter (D-d)', () => {
  it('reads the literal words for an untested version', async () => {
    mockReads([
      release({
        id: 'r-25',
        version: '2.5.0',
        readiness: aReadinessSummary({ storiesDone: 0, storiesTotal: 6, linkedCases: 4 }),
      }),
    ])
    renderPage()

    await screen.findByTestId('Releases.Table')

    expect(screen.getByTestId('Releases.Row.NoRun')).toHaveTextContent('no run yet')
    expect(screen.queryByTestId('Releases.Row.Tests')).not.toBeInTheDocument()
    expect(screen.queryByText('0/0')).not.toBeInTheDocument()
    expect(screen.queryByText('0/4')).not.toBeInTheDocument()
    expect(screen.getByTestId('Releases.Row.Stories')).toHaveTextContent('0/6')
  })

  it('names the results posted without a stack, when there are some', async () => {
    mockReads([
      release({ readiness: aReadinessSummary({ resultsWithoutStack: 3 }) }),
      release({ id: 'other', version: '2.5.0', readiness: aReadinessSummary({ resultsWithoutStack: 0 }) }),
    ])
    renderPage()

    await screen.findByTestId('Releases.Table')
    const notes = screen.getAllByTestId('Releases.Row.NoStackResults')
    expect(notes).toHaveLength(1)
    expect(notes[0]).toHaveTextContent('3 results posted without a stack')
  })
})

describe('the filters live in the URL (AC17)', () => {
  it('narrows to one stack and writes it to the address', async () => {
    mockReads(MIXED)
    const user = userEvent.setup()
    renderPage()

    await screen.findAllByTestId('Releases.Group')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Stack' }), 'st-fe')

    await waitFor(() => expect(screen.getAllByTestId('Releases.Group')).toHaveLength(1))
    expect(screen.getByTestId('Releases.Group.Name')).toHaveTextContent('Frontend')
    expect(screen.getByTestId('Where')).toHaveTextContent('?stack=st-fe')
  })

  it('narrows to one state and writes it to the address', async () => {
    mockReads(MIXED)
    const user = userEvent.setup()
    renderPage()

    await screen.findAllByTestId('Releases.Group')
    await user.selectOptions(screen.getByRole('combobox', { name: 'State' }), 'CLOSED')

    await waitFor(() => {
      expect(
        screen.getAllByTestId('Releases.Row.State').every((cell) => cell.textContent === 'Closed'),
      ).toBe(true)
    })
    expect(screen.getByTestId('Where')).toHaveTextContent('?state=CLOSED')
    // Frontend has no closed release, so its group is gone rather than drawn empty.
    expect(screen.getAllByTestId('Releases.Group.Name').map((name) => name.textContent)).toEqual(['Backend'])
  })

  it('restores both filters from a pasted address, and clears them in one press', async () => {
    mockReads(MIXED)
    const user = userEvent.setup()
    renderPage('?stack=st-be&state=OPEN')

    await screen.findByTestId('Releases.Table')
    expect(screen.getAllByTestId('Releases.Row.Version').map((cell) => cell.textContent)).toEqual(['2.4.0'])
    expect(screen.getByRole('combobox', { name: 'Stack' })).toHaveValue('st-be')
    expect(screen.getByRole('combobox', { name: 'State' })).toHaveValue('OPEN')

    await user.click(screen.getByTestId('Releases.Filter.Clear'))

    await waitFor(() => expect(screen.getAllByTestId('Releases.Group')).toHaveLength(2))
    expect(screen.getByTestId('Where')).toHaveTextContent('')
    expect(screen.queryByTestId('Releases.Filter.Clear')).not.toBeInTheDocument()
  })

  it('says so when the filters match nothing, and keeps the controls', async () => {
    mockReads(MIXED)
    renderPage('?stack=st-fe&state=CUT')

    expect(await screen.findByTestId('Releases.NoMatch')).toHaveTextContent('No release matches')
    expect(screen.getByTestId('Releases.Filter.Clear')).toBeInTheDocument()
  })
})

describe('no active stack (AC4)', () => {
  it('tells a Manager to add one, with a link to Settings → Stacks', async () => {
    mockReads([], [], MANAGER_KEYS)
    renderPage()

    const empty = await screen.findByTestId('Releases.Content.Empty')
    expect(empty).toHaveTextContent('Add your first stack in Settings → Stacks')
    await waitFor(() => {
      expect(within(empty).getByTestId('Releases.AddStack.Link')).toHaveAttribute(
        'href',
        `/projects/${PROJECT}/settings/stacks`,
      )
    })
  })

  it('says the same sentence to a Member, with no link', async () => {
    mockReads([], [], MEMBER_KEYS)
    renderPage()

    const empty = await screen.findByTestId('Releases.Content.Empty')
    expect(empty).toHaveTextContent('Add your first stack in Settings → Stacks')
    // `useCan` answers once the permissions land; the link must never appear for this caller.
    await waitFor(() => expect(screen.getByTestId('Releases.AddStack')).toBeInTheDocument())
    expect(screen.queryByTestId('Releases.AddStack.Link')).not.toBeInTheDocument()
  })

  it('still lists an archived stack’s history, under a notice, when every stack is archived', async () => {
    mockReads(
      [release({ id: 'mo-1', stackId: 'st-mo', stackName: 'Mobile', version: '1.9.0', status: 'CLOSED' })],
      [MOBILE],
    )
    renderPage()

    expect(await screen.findByTestId('Releases.NoStack')).toHaveTextContent('no active stack')
    expect(screen.getByTestId('Releases.Archived.Toggle')).toBeInTheDocument()
  })
})

describe('a failed read', () => {
  it('shows the failed region and keeps the header’s way out', async () => {
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    // The subject: the release list answers 500 while the project loads, so the header renders.
    drivingAFailedRead()

    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, PROJECT)
      if (/^\/projects\/[^/]+\/releases$/.test(path)) throw new Error('releases are down')
      if (/^\/projects\/[^/]+\/stacks/.test(path)) return [BACKEND]
      if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT })
      throw new Error(`unmocked read: ${path}`)
    }) as never)

    renderPage()

    await screen.findByTestId('Releases.Content.Error')
    // The timeline link and the filters are above the region, so a failed list does not take the
    // reader's exits with it — `DataRegion`'s scoping rule, asserted rather than assumed.
    expect(screen.getByTestId('Releases.Timeline')).toBeInTheDocument()
    expect(screen.getByTestId('Releases.Runbooks')).toHaveAttribute('href', '/projects/p1/runbooks')
    expect(screen.getByTestId('Releases.Filters')).toBeInTheDocument()
  })

  it('shows the failed region when only the stacks read fails', async () => {
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    drivingAFailedRead()

    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, PROJECT)
      if (/^\/projects\/[^/]+\/releases$/.test(path)) return [release({})]
      if (/^\/projects\/[^/]+\/stacks/.test(path)) throw new Error('stacks are down')
      if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT })
      throw new Error(`unmocked read: ${path}`)
    }) as never)

    renderPage()

    // Without the stacks the screen cannot tell an archived group from an active one, so it fails
    // the region rather than drawing groups it may have wrong.
    await screen.findByTestId('Releases.Content.Error')
    expect(screen.queryByTestId('Releases.Group')).not.toBeInTheDocument()
  })
})
