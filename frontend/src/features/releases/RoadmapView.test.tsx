import { render, screen, waitFor, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { PermissionKey, Roadmap } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { aRoadmap, aRoadmapEpic, aRoadmapLane, aRoadmapRelease, aStackRef } from '../../test/fixtures'
import { RoadmapView } from './RoadmapView'

/**
 * `work-timeline.html`, one lane per active stack (plan 036), and its requirements.
 *
 * 1. **AC20** — one lane per active stack, each release drawn on the day the server sends, the
 *    epics whose issues target or are in it under it; an open release with no target date is
 *    listed in its lane without a mark.
 * 2. **No lane at all is a project with no active stack**, and the screen says so and points at
 *    Settings → Stacks — it is not the screen failing, and it offers no "New release".
 * 3. **Every bar is a real `<a>`.** The mockup's closing note is *"clicking any bar opens that
 *    epic"*, and a positioned `<div>` with an `onClick` is unreachable from the keyboard.
 */

const PROJECT = 'p1'
const TODAY = '2026-09-01'

function mockReads(roadmap: Roadmap, permissions: PermissionKey[] = MEMBER_KEYS) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions, {}, PROJECT)
    if (/^\/projects\/[^/]+\/roadmap$/.test(path)) return roadmap
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderView() {
  return render(
    <TestProviders client={createTestQueryClient()} route={`/projects/${PROJECT}/work?view=timeline`}>
      <Routes>
        <Route
          path="/projects/:projectId/work"
          element={<RoadmapView projectId={PROJECT} today={TODAY} />}
        />
      </Routes>
    </TestProviders>,
  )
}

beforeEach(() => {
  vi.restoreAllMocks()
})

const BACKEND = aStackRef({ id: 'st-be', name: 'Backend' })
const FRONTEND = aStackRef({ id: 'st-fe', name: 'Frontend' })

describe('no active stack', () => {
  it('says so and links a Manager to Settings → Stacks, with no New release', async () => {
    mockReads(aRoadmap(), MANAGER_KEYS)
    renderView()

    const empty = await screen.findByTestId('Roadmap.Content.Empty')
    expect(empty).toHaveTextContent('No stack, so nothing to lay out')
    await waitFor(() => {
      expect(within(empty).getByTestId('Roadmap.Empty.AddStack.Link')).toHaveAttribute(
        'href',
        `/projects/${PROJECT}/settings/stacks`,
      )
    })
    expect(screen.queryByText(/new release/i)).not.toBeInTheDocument()
  })

  it('says the same sentence to a Member, unlinked', async () => {
    mockReads(aRoadmap(), MEMBER_KEYS)
    renderView()

    const empty = await screen.findByTestId('Roadmap.Content.Empty')
    expect(empty).toHaveTextContent('Add your first stack in Settings → Stacks')
    await waitFor(() => expect(screen.getByTestId('Roadmap.Empty.AddStack')).toBeInTheDocument())
    expect(screen.queryByTestId('Roadmap.Empty.AddStack.Link')).not.toBeInTheDocument()
  })

  it('still draws the unscheduled epics, with the note under the timeline', async () => {
    mockReads(aRoadmap({ unscheduled: [aRoadmapEpic({ key: 'ACME-190', title: 'Loyalty tie-in' })] }))
    renderView()

    await screen.findByTestId('Roadmap.Unscheduled')
    expect(screen.getByText(/no active stack, so there is no lane/)).toBeInTheDocument()
  })
})

describe('one lane per active stack (AC20)', () => {
  it('draws each stack as a lane with its open release on its target date', async () => {
    mockReads(
      aRoadmap({
        lanes: [
          aRoadmapLane({
            stack: BACKEND,
            releases: [aRoadmapRelease({ id: 'r-be', version: '2.4', date: '2026-09-18', targetDate: '2026-09-18' })],
          }),
          aRoadmapLane({
            stack: FRONTEND,
            releases: [aRoadmapRelease({ id: 'r-fe', version: '2.4', date: '2026-10-02', targetDate: '2026-10-02' })],
          }),
        ],
      }),
    )
    renderView()

    await screen.findByTestId('Roadmap.Timeline')

    expect(screen.getByTestId('Roadmap.Lane.Backend.Name')).toHaveTextContent('Backend')
    expect(screen.getByTestId('Roadmap.Lane.Frontend.Name')).toHaveTextContent('Frontend')
    // Both stacks have a 2.4: the lanes keep them apart, and each links to its own release.
    const backendBar = within(screen.getByTestId('Roadmap.Lane.Backend')).getByTestId('Roadmap.Bar.Release.Backend.2.4')
    const frontendBar = within(screen.getByTestId('Roadmap.Lane.Frontend')).getByTestId('Roadmap.Bar.Release.Frontend.2.4')
    expect(backendBar).toHaveAttribute('href', `/projects/${PROJECT}/releases/r-be`)
    expect(frontendBar).toHaveAttribute('href', `/projects/${PROJECT}/releases/r-fe`)
    expect(backendBar).toHaveAttribute('aria-label', 'Backend 2.4 · target 2026-09-18')
  })

  it('draws a cut release on its cut day and a closed one on its closed day, and says which', async () => {
    mockReads(
      aRoadmap({
        lanes: [
          aRoadmapLane({
            stack: BACKEND,
            releases: [
              aRoadmapRelease({ id: 'r-23', version: '2.3', status: 'CLOSED', date: '2026-08-07' }),
              aRoadmapRelease({ id: 'r-231', version: '2.3.1', status: 'CUT', date: '2026-08-20' }),
              aRoadmapRelease({ id: 'r-24', version: '2.4', status: 'OPEN', date: '2026-09-18', targetDate: '2026-09-18' }),
            ],
          }),
        ],
      }),
    )
    renderView()

    await screen.findByTestId('Roadmap.Timeline')
    expect(screen.getByTestId('Roadmap.Bar.Release.Backend.2.3')).toHaveAttribute('aria-label', expect.stringContaining('closed 2026-08-07'))
    expect(screen.getByTestId('Roadmap.Bar.Release.Backend.2.3.1')).toHaveAttribute('aria-label', expect.stringContaining('cut 2026-08-20'))
    expect(screen.getByTestId('Roadmap.Release.Backend.2.3')).toHaveTextContent('closed')
    expect(screen.getByTestId('Roadmap.Release.Backend.2.4')).not.toHaveTextContent(/closed|cut/)
  })

  it('lists an open release with no target date in its lane, with no mark', async () => {
    mockReads(
      aRoadmap({
        lanes: [
          aRoadmapLane({
            stack: BACKEND,
            releases: [aRoadmapRelease({ id: 'r-24', version: '2.4', date: null, targetDate: null })],
          }),
        ],
      }),
    )
    renderView()

    await screen.findByTestId('Roadmap.Timeline')
    expect(screen.getByTestId('Roadmap.Release.Backend.2.4')).toBeInTheDocument()
    expect(screen.getByTestId('Roadmap.Release.Backend.2.4.NoDate')).toHaveTextContent('no target date')
    expect(screen.queryByTestId('Roadmap.Bar.Release.Backend.2.4')).not.toBeInTheDocument()
  })

  it('draws the epics under their release, each bar a link', async () => {
    mockReads(
      aRoadmap({
        lanes: [
          aRoadmapLane({
            stack: BACKEND,
            releases: [
              aRoadmapRelease({
                id: 'r-24',
                version: '2.4',
                date: '2026-09-18',
                verdict: 'NOT_READY',
                epics: [
                  aRoadmapEpic({
                    key: 'ACME-101',
                    title: 'Checkout rebuild',
                    startDate: '2026-07-10',
                    targetDate: '2026-09-10',
                    completionPercent: 70,
                  }),
                  aRoadmapEpic({ key: 'ACME-102', title: 'Undated epic' }),
                ],
              }),
            ],
          }),
          aRoadmapLane({
            stack: FRONTEND,
            releases: [
              aRoadmapRelease({
                id: 'r-fe',
                version: '5.0',
                date: '2026-10-01',
                epics: [aRoadmapEpic({ key: 'ACME-101', title: 'Checkout rebuild', startDate: '2026-08-10', targetDate: '2026-09-30' })],
              }),
            ],
          }),
        ],
      }),
    )
    renderView()

    await screen.findByTestId('Roadmap.Timeline')

    const epicBar = screen.getByTestId('Roadmap.Bar.Epic.Backend.2.4.ACME-101')
    expect(epicBar.tagName).toBe('A')
    expect(epicBar).toHaveAttribute('href', '/issues/ACME-101')
    expect(epicBar).toHaveTextContent('ACME-101 · 70%')
    // One epic under two stacks' releases is two rows, and both are reachable.
    expect(screen.getByTestId('Roadmap.Bar.Epic.Frontend.5.0.ACME-101')).toBeInTheDocument()
    expect(screen.getByTestId('Roadmap.Bar.Epic.Backend.2.4.ACME-102.NoDates')).toHaveTextContent('no dates')
  })

  it('marks today, and says the date in the foot', async () => {
    mockReads(aRoadmap({ lanes: [aRoadmapLane({ releases: [aRoadmapRelease({ date: '2026-09-18' })] })] }))
    renderView()

    expect(await screen.findByTestId('Roadmap.Today')).toHaveTextContent('today')
    expect(screen.getByTestId('Roadmap.Today')).toHaveTextContent('2026')
  })
})

describe('the unscheduled lane', () => {
  it('bars an epic with dates and no release, and lists one with no dates at all (D-o)', async () => {
    /*
      Two shapes, one lane, and they render differently because the data differs: an epic with dates
      has a span and just nowhere else to be drawn, while one with no dates has nothing to position —
      so it is a link rather than a bar at an invented offset, which is the one thing the mockup does
      that the payload cannot support.
    */
    mockReads(
      aRoadmap({
        lanes: [aRoadmapLane({ releases: [aRoadmapRelease({ date: '2026-09-18' })] })],
        unscheduled: [
          aRoadmapEpic({
            key: 'ACME-180',
            title: 'Fraud rules',
            startDate: '2026-08-01',
            targetDate: '2026-10-01',
          }),
          aRoadmapEpic({ key: 'ACME-190', title: 'Loyalty tie-in' }),
        ],
      }),
    )
    renderView()

    await screen.findByTestId('Roadmap.Unscheduled')
    expect(screen.getByTestId('Roadmap.Bar.Unscheduled.ACME-180')).toHaveAttribute(
      'href',
      '/issues/ACME-180',
    )
    expect(screen.getByTestId('Roadmap.Undated.ACME-190')).toHaveTextContent(
      'Loyalty tie-in — no dates',
    )
  })
})

describe('a failed read', () => {
  it('shows the failed region rather than an empty timeline', async () => {
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    // The subject: the roadmap answers 500. "Broken" and "nothing here" must not look alike — which
    // matters more on this screen than anywhere else, because empty is its ordinary state.
    drivingAFailedRead()

    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(['project:contribute'], {}, PROJECT)
      if (/^\/projects\/[^/]+\/roadmap$/.test(path)) throw new Error('the roadmap is down')
      throw new Error(`unmocked read: ${path}`)
    }) as never)

    renderView()

    await screen.findByTestId('Roadmap.Content.Error')
    expect(screen.queryByTestId('Roadmap.Content.Empty')).not.toBeInTheDocument()
  })
})
