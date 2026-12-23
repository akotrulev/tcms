import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { ApiError } from '../../api/client'
import type { IssueSummary, PermissionKey, Release, ReleaseReadiness } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions } from '../../test/permissions'
import {
  anAssistStatus,
  aProject,
  aRelease,
  aReleaseBlocker,
  aReleaseContents,
  aReleaseReadiness,
  aReleaseStories,
  aReleaseTests,
  aRoadmapEpic,
  aStatusRef,
  aUserRef,
  anIssue,
  anIssueSummary,
  anIssueType,
} from '../../test/fixtures'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { ReleaseDetailPage } from './ReleaseDetailPage'

/**
 * `release.html`, and the four things on it that are requirements rather than layout.
 *
 * 1. **The blocking stories are named**, with their real status by name — the contract has no
 *    `blocked` count (D2), so "Blocked" is a word only the row can carry.
 * 2. **Done and failing gets the red banner**, derived here because both the story key and the case
 *    key are links and a server-assembled sentence cannot carry them.
 * 3. **A version with no run shows the *"If nothing had run"* panel, never a zero meter** (D-d).
 * 4. **The header is editable while the release is open, and only then** (J3) — and `Mark released` is
 *    gone. The two lists, *In the release* and *Targeting*, move an issue with Move in / Move out
 *    (AC9); a cut or closed release draws its grouped contents in their place (plan 041).
 */

const PROJECT = 'p1'
const RELEASE = 'r-24'

const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 4 })
const REVIEW = aStatusRef({ id: 's-review', name: 'In Review', kind: 'IN_PROGRESS', position: 2 })
const BLOCKED = aStatusRef({ id: 's-blocked', name: 'Blocked', kind: 'IN_PROGRESS', position: 3 })

function mockReads(
  readiness: ReleaseReadiness,
  release: Release = aRelease({ id: RELEASE, version: '2.4', targetDate: '2026-09-18' }),
  permissions: PermissionKey[] = ['project:contribute', 'issue:write'],
  issues: IssueSummary[] = [],
) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions, {}, PROJECT)
    if (path.startsWith('/issues?')) return issues
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (/^\/releases\/[^/]+\/contents$/.test(path)) return aReleaseContents({ status: 'CUT' })
    if (/^\/projects\/[^/]+\/members$/.test(path)) return []
    // Anchored one segment tighter than the release read, which is the collision the harness warns
    // about: `/releases/{id}` and `/releases/{id}/readiness` share a prefix.
    if (/^\/releases\/[^/]+\/readiness$/.test(path)) return readiness
    if (/^\/releases\/[^/]+$/.test(path)) return release
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT, name: 'Acme Storefront' })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderPage() {
  return render(
    <TestProviders
      client={createTestQueryClient()}
      route={`/projects/${PROJECT}/releases/${RELEASE}`}
    >
      <Routes>
        <Route
          path="/projects/:projectId/releases/:releaseId"
          element={<ReleaseDetailPage />}
        />
      </Routes>
    </TestProviders>,
  )
}

/** 2.4's shape from the mockup: 21/27 stories, 61/63 cases, two failures, six blockers. */
function readyish(): ReleaseReadiness {
  return aReleaseReadiness({
    releaseId: RELEASE,
    version: '2.4',
    verdict: 'NOT_READY',
    stories: aReleaseStories({ done: 21, total: 27, inProgress: 3, notStarted: 3 }),
    tests: aReleaseTests({
      hasRun: true,
      linkedCases: 63,
      withResult: 63,
      passed: 61,
      failed: 2,
      blocked: 0,
      untested: 0,
      latestExecutedAt: '2026-09-01T10:00:00Z',
      latestRunId: 'run-1',
      latestRunName: '2.4 regression',
    }),
    blockers: [
      aReleaseBlocker({
        key: 'ACME-118',
        title: 'Guest checkout without an account',
        type: anIssueType({ name: 'Story', level: 'STORY' }),
        status: DONE,
        casesPassed: 3,
        casesFailed: 1,
        failedCaseKeys: ['TC-311'],
      }),
      aReleaseBlocker({
        key: 'ACME-119',
        title: 'Apply a gift card at checkout',
        status: BLOCKED,
        casesUntested: 2,
      }),
      aReleaseBlocker({
        key: 'ACME-131',
        title: 'Saved card list renders twice',
        status: REVIEW,
      }),
    ],
    epics: [
      aRoadmapEpic({ key: 'ACME-101', title: 'Checkout rebuild', completionPercent: 70 }),
    ],
    scopeAddedAfterCreation: 4,
  })
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('readiness, with the blocking stories named', () => {
  it('links the burn-up to this release on the analytics page, not to the test reports', async () => {
    mockReads(readyish())
    renderPage()

    const link = await screen.findByTestId('Release.Reports')

    expect(link).toHaveAttribute('href', `/projects/${PROJECT}/analytics?release=${RELEASE}`)
  })

  it('draws the three tiles from the server’s numbers', async () => {
    mockReads(readyish())
    renderPage()

    await screen.findByTestId('Release.Tile.Stories')

    expect(screen.getByTestId('Release.Tile.Stories')).toHaveTextContent('21 / 27')
    expect(screen.getByTestId('Release.Tile.Stories')).toHaveTextContent('3 in progress')
    expect(screen.getByTestId('Release.Tile.Tests')).toHaveTextContent('61 / 63')
    expect(screen.getByTestId('Release.Tile.Tests')).toHaveTextContent('2 failed')
    expect(screen.getByTestId('Release.Tile.Scope')).toHaveTextContent('+4')
    expect(screen.getByTestId('Release.Tile.Scope')).toHaveTextContent(
      '4 stories added after the release was created',
    )
  })

  it('says which of the numbers can lag, because only one comes from the projection (D-f)', async () => {
    mockReads(readyish())
    renderPage()

    // `scopeAddedAfterCreation` is the one figure read from `issue_fact`, whose delivery has a
    // one-minute floor. Every other number here is a live `issue` read.
    expect(await screen.findByTestId('Release.Tile.Scope.AsOf')).toHaveTextContent(
      /up to a minute behind/,
    )
  })

  it('says how far off the target is, and not “just now”', async () => {
    /*
      `formatAge` reads a negative interval as *"just now"*, so every future target rendered as
      `target 18 Sep 2026 · just now` until `formatDueIn` existed. The date is the mockup's own.
    */
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-09-01T09:00:00Z'))
    try {
      mockReads(readyish())
      renderPage()
      await vi.waitFor(() => expect(screen.getByTestId('Release.Target')).toBeInTheDocument())
      expect(screen.getByTestId('Release.Target')).toHaveTextContent('in 17 days')
    } finally {
      vi.useRealTimers()
    }
  })

  it('lists each blocker with its project-chosen status name, not a kind', async () => {
    mockReads(readyish())
    renderPage()

    const table = await screen.findByTestId('Release.Blockers.Table')
    expect(within(table).getByText('Guest checkout without an account')).toBeInTheDocument()
    // "Blocked" is a status a project named. The contract counts three kinds and cannot count this
    // one, so the row is the only place the word can appear.
    expect(within(table).getByText('Blocked')).toBeInTheDocument()
    expect(within(table).getByText('In Review')).toBeInTheDocument()
  })

  it('says `none linked` rather than `0 pass` for a story with no cases', async () => {
    mockReads(readyish())
    renderPage()

    const rows = await screen.findAllByTestId('Release.Blockers.Row')
    // ACME-131 has four zero counts: a `0 pass` badge would claim a measurement nobody took.
    expect(within(rows[2]).getByTestId('Release.Blockers.Row.NoCases')).toHaveTextContent(
      'none linked',
    )
  })

  it('derives the Verdict column from the status and the failed keys', async () => {
    mockReads(readyish())
    renderPage()

    const rows = await screen.findAllByTestId('Release.Blockers.Row')
    expect(within(rows[0]).getByTestId('Release.Blockers.Row.Verdict')).toHaveTextContent(
      'TC-311 failed',
    )
    expect(within(rows[1]).getByTestId('Release.Blockers.Row.Verdict')).toHaveTextContent(
      'in flight',
    )
  })
})

describe('the headline banner', () => {
  it('names the story and the case when something is done and failing', async () => {
    mockReads(readyish())
    renderPage()

    const banner = await screen.findByTestId('Release.Headline')
    expect(banner).toHaveTextContent('2.4 is not ready.')
    expect(banner).toHaveTextContent('ACME-118 · Guest checkout without an account')
    expect(banner).toHaveTextContent('TC-311')
    expect(banner).toHaveTextContent('Done and proven have to be the same answer.')
    // Both are links, which is the whole reason the sentence is assembled here rather than sent.
    expect(screen.getByTestId('Release.Headline.Issue')).toHaveAttribute(
      'href',
      '/issues/ACME-118',
    )
  })

  it('is absent when nothing is done-and-failing, rather than replaced by a green one', async () => {
    /*
      A banner on every visit is chrome the reader learns to skip past the one time it matters. The
      badge and the tiles already say where the release stands.
    */
    mockReads(
      aReleaseReadiness({
        releaseId: RELEASE,
        verdict: 'NOT_READY',
        stories: aReleaseStories({ done: 1, total: 2, notStarted: 1 }),
        blockers: [aReleaseBlocker({ key: 'ACME-119', status: BLOCKED })],
      }),
    )
    renderPage()

    await screen.findByTestId('Release.Blockers.Table')
    expect(screen.queryByTestId('Release.Headline')).not.toBeInTheDocument()
  })
})

describe('a version nothing has run against', () => {
  it('shows the "If nothing had run" panel in both places, and no zero meter', async () => {
    mockReads(
      aReleaseReadiness({
        releaseId: RELEASE,
        version: '2.5',
        verdict: 'NOT_TESTED',
        stories: aReleaseStories({ total: 6, notStarted: 6 }),
        tests: aReleaseTests({ hasRun: false, linkedCases: 4 }),
      }),
      aRelease({ id: RELEASE, version: '2.5' }),
    )
    renderPage()

    await screen.findByTestId('Release.Tile.Tests')

    // The tile's meter is replaced, not accompanied: a bar beside this sentence would be the
    // contradiction the sentence exists to prevent.
    expect(screen.getByTestId('Release.Tile.Tests.NoRun')).toHaveTextContent(
      'No test run against 2.5',
    )
    expect(screen.getByTestId('Release.Tile.Tests.NoRun')).toHaveTextContent(
      'That is not zero failures — it is no evidence.',
    )
    expect(screen.getByTestId('Release.Evidence.NoRun')).toBeInTheDocument()

    // The counts are null on the wire, so nothing may render them — a `?? 0` would show `0 / 4`.
    expect(screen.getByTestId('Release.Tile.Tests')).toHaveTextContent('no run yet')
    expect(screen.queryByText('0 / 4')).not.toBeInTheDocument()
    expect(screen.queryByText(/0 failed/)).not.toBeInTheDocument()
    expect(screen.getByTestId('Release.Badge')).toHaveTextContent('Not tested')
  })
})

const IN = anIssueSummary({
  key: 'ACME-118',
  title: 'Guest checkout without an account',
  releaseState: 'IN',
  status: DONE,
})
const TARGETING = anIssueSummary({
  key: 'ACME-119',
  title: 'Apply a gift card at checkout',
  releaseState: 'TARGETING',
  status: BLOCKED,
})

describe('the header, editable while open (J3)', () => {
  it('names the stack and the state, and offers Edit while open', async () => {
    mockReads(readyish(), aRelease({ id: RELEASE, version: '2.4', stackName: 'Backend' }))
    renderPage()

    await screen.findByTestId('Release.Tile.Stories')
    expect(screen.getByTestId('Release.State')).toHaveTextContent('Open')
    expect(screen.getByTestId('Release.Stack')).toHaveTextContent('Backend')
    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
  })

  it('saves a new version and a target date, sending the date as written', async () => {
    mockReads(readyish())
    const patch = vi
      .spyOn(api, 'patch')
      .mockResolvedValue(aRelease({ id: RELEASE, version: '3.0.0', targetDate: '2026-10-01' }) as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Edit'))
    const version = await screen.findByTestId('Release.Edit.Version')
    await user.clear(version)
    await user.type(version, '3.0.0')
    await user.clear(screen.getByTestId('Release.Edit.TargetDate'))
    await user.type(screen.getByTestId('Release.Edit.TargetDate'), '2026-10-01')
    await user.click(screen.getByTestId('Release.Edit.Save'))

    await waitFor(() =>
      expect(patch).toHaveBeenCalledWith(
        `/releases/${RELEASE}`,
        { version: '3.0.0', targetDate: '2026-10-01', description: null },
        expect.anything(),
      ),
    )
    await waitFor(() => expect(screen.queryByTestId('Release.Edit.Save')).not.toBeInTheDocument())
  })

  it('shows the server’s sentence when the version is taken in the stack, and stays open (AC11)', async () => {
    drivingAFailedWrite()
    mockReads(readyish())
    vi.spyOn(api, 'patch').mockRejectedValue(
      new ApiError(409, 'Backend already has a release 2.4.0.', null, null, null, null, null, null, null, 'release-version-taken'),
    )
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Edit'))
    await user.click(await screen.findByTestId('Release.Edit.Save'))

    expect(await screen.findByTestId('Release.Edit.Error')).toHaveTextContent(
      'Backend already has a release 2.4.0.',
    )
    expect(screen.getByTestId('Release.Edit.Save')).toBeInTheDocument()
  })

  it('starts from the release as it is, clears a date as null and writes a description', async () => {
    mockReads(
      readyish(),
      aRelease({ id: RELEASE, version: '2.4', targetDate: '2026-09-18', description: 'Old words' }),
    )
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(aRelease({ id: RELEASE }) as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Edit'))
    expect(await screen.findByTestId('Release.Edit.Version')).toHaveValue('2.4')
    expect(screen.getByTestId('Release.Edit.TargetDate')).toHaveValue('2026-09-18')
    expect(screen.getByTestId('Release.Edit.Description')).toHaveValue('Old words')

    await user.clear(screen.getByTestId('Release.Edit.TargetDate'))
    await user.clear(screen.getByTestId('Release.Edit.Description'))
    await user.type(screen.getByTestId('Release.Edit.Description'), 'New words')
    await user.click(screen.getByTestId('Release.Edit.Save'))

    await waitFor(() =>
      expect(patch).toHaveBeenCalledWith(
        `/releases/${RELEASE}`,
        { version: '2.4', targetDate: null, description: 'New words' },
        expect.anything(),
      ),
    )
  })

  it('closes on Cancel without saving', async () => {
    mockReads(readyish())
    const patch = vi.spyOn(api, 'patch')
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Edit'))
    await user.click(await screen.findByTestId('Release.Edit.Cancel'))

    await waitFor(() => expect(screen.queryByTestId('Release.Edit.Save')).not.toBeInTheDocument())
    expect(patch).not.toHaveBeenCalled()
  })

  it('refuses an empty version before asking the server', async () => {
    mockReads(readyish())
    const patch = vi.spyOn(api, 'patch')
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Edit'))
    await user.clear(await screen.findByTestId('Release.Edit.Version'))
    await user.click(screen.getByTestId('Release.Edit.Save'))

    expect(await screen.findByText('Give it a version.')).toBeInTheDocument()
    expect(patch).not.toHaveBeenCalled()
  })

  it('is disabled without `project:contribute`', async () => {
    mockReads(readyish(), undefined, ['project:read'])
    renderPage()

    await screen.findByTestId('Release.Tile.Stories')
    // `PermissionGate` remounts the control it gates, so the query is inside the `waitFor`.
    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeDisabled())
  })

  it.each([
    ['CUT', 'cut'],
    ['CLOSED', 'closed'],
  ] as const)('is read-only once %s: no Edit, and the day it was %s', async (status, verb) => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status, verdict: 'READY' }),
      aRelease({
        id: RELEASE,
        status,
        cutAt: '2026-08-20T09:00:00Z',
        closedAt: status === 'CLOSED' ? '2026-08-27T09:00:00Z' : null,
      }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.Frozen')).toHaveTextContent(`${verb} `)
    expect(screen.queryByTestId('Release.Edit')).not.toBeInTheDocument()
    expect(screen.queryByText(/mark released/i)).not.toBeInTheDocument()
  })

  it.each([
    ['CUT', 'cut by Mara on 2026-08-20'],
    ['CLOSED', 'closed 2026-08-27 · cut by Mara on 2026-08-20'],
  ] as const)('names who cut it once %s', async (status, line) => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status }),
      aRelease({
        id: RELEASE,
        status,
        cutAt: '2026-08-20T09:00:00Z',
        cutBy: aUserRef({ displayName: 'Mara' }),
        closedAt: status === 'CLOSED' ? '2026-08-27T09:00:00Z' : null,
      }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.Frozen')).toHaveTextContent(line)
  })

  it('badges a closed release Closed whatever its verdict', async () => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status: 'CLOSED', verdict: 'NOT_READY' }),
      aRelease({ id: RELEASE, status: 'CLOSED', closedAt: '2026-08-27T09:00:00Z' }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.Badge')).toHaveTextContent('Closed')
  })

  it.each(['CUT', 'CLOSED'] as const)('shows no readiness panel once %s', async (status) => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status, verdict: 'NOT_READY' }),
      aRelease({ id: RELEASE, status }),
    )
    renderPage()

    await screen.findByTestId('ReleaseContents')
    expect(screen.queryByTestId('Release.Tile.Stories')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Release.Content.Loading')).not.toBeInTheDocument()
  })

  it('reads In production, since when and who marked it', async () => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status: 'CUT' }),
      aRelease({
        id: RELEASE,
        status: 'CUT',
        cutAt: '2026-08-20T09:00:00Z',
        productionAt: '2026-08-25T09:00:00Z',
        productionBy: aUserRef({ displayName: 'Nora' }),
      }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.State')).toHaveTextContent('In production')
    expect(screen.getByTestId('Release.Frozen')).toHaveTextContent(
      'in production since 2026-08-25 · marked by Nora · cut 2026-08-20',
    )
  })

  it('names who closed it', async () => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status: 'CLOSED' }),
      aRelease({
        id: RELEASE,
        status: 'CLOSED',
        closedAt: '2026-08-27T09:00:00Z',
        closedBy: aUserRef({ displayName: 'Nora' }),
      }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.Frozen')).toHaveTextContent(
      'closed by Nora on 2026-08-27',
    )
  })
})

describe('In the release and Targeting (AC9)', () => {
  it('splits the release’s issues into the two lists by their state', async () => {
    mockReads(readyish(), undefined, undefined, [IN, TARGETING])
    renderPage()

    const inList = await screen.findByTestId('Release.Issues.In')
    const targeting = screen.getByTestId('Release.Issues.Targeting')

    expect(within(inList).getByTestId('Release.Issues.In.Title')).toHaveTextContent('In the release · 1')
    expect(within(inList).getByText(/ACME-118/)).toBeInTheDocument()
    expect(within(targeting).getByTestId('Release.Issues.Targeting.Title')).toHaveTextContent('Targeting · 1')
    expect(within(targeting).getByText(/ACME-119/)).toBeInTheDocument()
    expect(within(inList).queryByText(/ACME-119/)).not.toBeInTheDocument()
  })

  it('moves a targeting issue in, with the issue’s own key', async () => {
    mockReads(readyish(), undefined, undefined, [TARGETING])
    const post = vi
      .spyOn(api, 'post')
      .mockResolvedValue(anIssue({ key: 'ACME-119', releaseState: 'IN' }) as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Issues.Targeting.Row.MoveIn')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Issues.Targeting.Row.MoveIn'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/issues/ACME-119/release/include', {}, expect.anything()),
    )
  })

  it('moves an included issue out', async () => {
    mockReads(readyish(), undefined, undefined, [IN])
    const post = vi
      .spyOn(api, 'post')
      .mockResolvedValue(anIssue({ key: 'ACME-118', releaseState: 'TARGETING' }) as never)
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Issues.In.Row.MoveOut')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Issues.In.Row.MoveOut'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/issues/ACME-118/release/exclude', {}, expect.anything()),
    )
  })

  it('shows the server’s refusal and keeps both lists', async () => {
    drivingAFailedWrite()
    mockReads(readyish(), undefined, undefined, [IN, TARGETING])
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(422, 'ACME-119 is in a release that is no longer open.', null, null, null, null, null, null, null, 'release-not-open'),
    )
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Release.Issues.Targeting.Row.MoveIn')).toBeEnabled())
    await user.click(screen.getByTestId('Release.Issues.Targeting.Row.MoveIn'))

    expect(await screen.findByTestId('Release.Issues.Refused')).toHaveTextContent(
      'ACME-119 is in a release that is no longer open.',
    )
    expect(screen.getByTestId('Release.Issues.In')).toBeInTheDocument()
  })

  it('disables Move in without `issue:write`, rather than hiding it', async () => {
    mockReads(readyish(), undefined, ['project:contribute'], [TARGETING])
    renderPage()

    await screen.findByTestId('Release.Issues.Targeting')
    await waitFor(() => expect(screen.getByTestId('Release.Issues.Targeting.Row.MoveIn')).toBeDisabled())
  })

  it.each(['CUT', 'CLOSED'] as const)('gives way to the grouped contents once %s', async (status) => {
    mockReads(
      aReleaseReadiness({ releaseId: RELEASE, status }),
      aRelease({ id: RELEASE, status, cutAt: '2026-08-20T09:00:00Z' }),
    )
    renderPage()

    await screen.findByTestId('ReleaseContents.Empty')
    expect(screen.queryByTestId('Release.Issues')).not.toBeInTheDocument()
  })

  it('says each list is empty in its own words', async () => {
    mockReads(readyish(), undefined, undefined, [])
    renderPage()

    expect(await screen.findByTestId('Release.Issues.In.Empty')).toHaveTextContent('Nothing is in this release yet.')
    expect(screen.getByTestId('Release.Issues.Targeting.Empty')).toHaveTextContent('No issue is waiting')
  })
})

describe('results posted without a stack', () => {
  it('says how many arrived and what to do about it, on the evidence panel', async () => {
    mockReads(
      aReleaseReadiness({
        releaseId: RELEASE,
        tests: aReleaseTests({ hasRun: true, linkedCases: 2, withResult: 2, passed: 2, failed: 0, blocked: 0, untested: 0, resultsWithoutStack: 4 }),
      }),
    )
    renderPage()

    expect(await screen.findByTestId('Release.Evidence.NoStack')).toHaveTextContent('4 results posted without a stack')
  })

  it('says it on the untested panel too, and is absent when there are none', async () => {
    mockReads(
      aReleaseReadiness({
        releaseId: RELEASE,
        tests: aReleaseTests({ hasRun: false, linkedCases: 1, resultsWithoutStack: 2 }),
      }),
    )
    const { unmount } = renderPage()
    expect(await screen.findByTestId('Release.Evidence.NoStack')).toHaveTextContent('2 results posted without a stack')
    unmount()

    vi.restoreAllMocks()
    mockReads(aReleaseReadiness({ releaseId: RELEASE }))
    renderPage()
    await screen.findByTestId('Release.Evidence')
    expect(screen.queryByTestId('Release.Evidence.NoStack')).not.toBeInTheDocument()
  })
})

describe('a failed readiness read', () => {
  it('shows the failed region and keeps the header, which reads the other endpoint', async () => {
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    // The subject: readiness answers 500 while the release itself loads.
    drivingAFailedRead()

    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(['project:contribute'], {}, PROJECT)
      if (/^\/releases\/[^/]+\/readiness$/.test(path)) throw new Error('readiness is down')
      if (/^\/releases\/[^/]+$/.test(path)) return aRelease({ id: RELEASE, version: '2.4' })
      if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT })
      throw new Error(`unmocked read: ${path}`)
    }) as never)

    renderPage()

    await screen.findByTestId('Release.Content.Error')
    // Two reads, and the header is the first one's: the version and the breadcrumbs survive.
    expect(screen.getByTestId('Release.Header.Title')).toHaveTextContent('Release 2.4')
    // And no badge, because there is no verdict — rather than one guessed from the status.
    expect(screen.queryByTestId('Release.Badge')).not.toBeInTheDocument()
  })
})

describe('Cut release (041, S3)', () => {
  const manager: PermissionKey[] = ['project:contribute', 'issue:write', 'release:cut']

  it('links a Manager from the open release to its cut page', async () => {
    mockReads(readyish(), aRelease({ id: RELEASE, version: '2.4' }), manager)

    renderPage()

    expect(await screen.findByRole('link', { name: 'Cut release' })).toHaveAttribute(
      'href',
      `/projects/${PROJECT}/releases/${RELEASE}/cut`,
    )
  })

  it('is not offered on a release already cut', async () => {
    mockReads(
      readyish(),
      aRelease({ id: RELEASE, version: '2.4', status: 'CUT', cutAt: '2026-09-18T09:00:00Z' }),
      manager,
    )

    renderPage()

    await screen.findByTestId('Release.State')
    expect(screen.queryByTestId('Release.Cut')).not.toBeInTheDocument()
  })
})
