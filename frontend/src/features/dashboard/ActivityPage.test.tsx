import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { HomeActivity, Project } from '../../api/types'
import {
  aDoneItem,
  aHomeActivity,
  aHomeActor,
  aHomeIssue,
  aHomeRelease,
  aHomeRun,
  anAiShare,
  anAssistStatus,
  aProject,
  aUserRef,
  anAiWorkDone,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { ActivityPage } from './ActivityPage'

const PROJECTS = [aProject({ id: 'p1', key: 'PRJ', name: 'Project' })]

/**
 * Plan 051: the regions Home had beside what waited, now on Activity. What waited is Today's, and is
 * covered in `../today/`.
 */

interface World {
  projects?: Project[]
  activity?: HomeActivity | Error
}

function serve({ projects = PROJECTS, activity = aHomeActivity() }: World = {}) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects') return projects
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (/^\/home\/ai-share(\?|$)/.test(path)) return anAiShare()
    const answer = /^\/home\/activity(\?|$)/.test(path) ? activity : new Error(`unmocked read: ${path}`)
    if (answer instanceof Error) throw answer
    return answer
  }) as never)
}

function Address() {
  const { pathname, search } = useLocation()
  return <output data-testid="Address">{`${pathname}${search}`}</output>
}

function renderActivity(route = '/activity') {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} route={route} userId="u1">
      <ActivityPage />
      <Address />
    </TestProviders>,
  )
  return user
}

const reads = (get: ReturnType<typeof serve>) => get.mock.calls.map(([path]) => path)

afterEach(() => {
  vi.useRealTimers()
})

describe('Activity regions', () => {
  it('shows a skeleton in each region until it answers, and says so when that takes long', async () => {
    vi.useFakeTimers()
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)
    renderActivity()

    expect(screen.getByTestId('Home.InProgress.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.Done.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.Digest.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.AiShare.Content.Loading')).toBeInTheDocument()
    expect(screen.queryByText('Still loading…')).not.toBeInTheDocument()

    await act(() => vi.advanceTimersByTimeAsync(4_000))

    expect(screen.getAllByText('Still loading…')).toHaveLength(4)
  })

  it('says nothing is in progress and nothing was finished', async () => {
    serve()
    renderActivity()

    expect(await screen.findByText('Nothing is in progress')).toBeInTheDocument()
    expect(screen.getByText('Nothing was finished in this period')).toBeInTheDocument()
  })

  it('says there is no project in every region, and links to Projects', async () => {
    serve({ projects: [aProject({ archived: true })] })
    renderActivity()

    await waitFor(() => expect(screen.getAllByText('No project yet')).toHaveLength(4))
    for (const link of screen.getAllByRole('link', { name: 'Go to Projects' })) {
      expect(link).toHaveAttribute('href', '/projects')
    }
  })

  it('fails the regions of one read alone, and reads it again on retry', async () => {
    drivingAFailedRead()
    const get = serve({ activity: new ApiError(500, 'Server Error') })
    const user = renderActivity()

    await screen.findByTestId('Home.InProgress.Content.Error')
    expect(screen.getByTestId('Home.Done.Content.Error')).toBeInTheDocument()
    expect(await screen.findByText('No project to measure')).toBeInTheDocument()
    expect(screen.queryByText('Nothing is in progress')).not.toBeInTheDocument()

    const activityReads = () => reads(get).filter((path) => path.startsWith('/home/activity')).length
    const before = activityReads()
    await user.click(screen.getByTestId('Home.InProgress.Content.Retry'))

    await waitFor(() => expect(activityReads()).toBeGreaterThan(before))
  })
})

const RELEASE = '/projects/p1/releases/rel1'

describe('In progress', () => {
  const activity = aHomeActivity({
    issues: [
      aHomeIssue({ summary: 'Signing out ends the session', blocked: true, role: 'IN_REVIEW' }),
      aHomeIssue({ issueKey: 'PRJ-2', assignee: null }),
    ],
    issuesTotal: 101,
    releases: [aHomeRelease({ passed: 3, failed: 1, toTest: 2, inProduction: true })],
    runs: [aHomeRun(), aHomeRun({ runId: 'rr2', projectKey: 'GONE', areaName: null, part: 2 })],
    aiQueued: 2,
    aiRunning: 1,
  })

  it('reads an issue by its summary, else its title, with who has it and whether it is blocked', async () => {
    serve({ activity })
    renderActivity()

    const [first, second] = await screen.findAllByTestId('Home.InProgress.Issue')

    expect(first).toHaveTextContent('Signing out ends the session')
    expect(first).toHaveTextContent('Blocked')
    expect(first).toHaveTextContent('In review')
    expect(second).toHaveTextContent('Sign-out clears the session')
    expect(second).toHaveTextContent('Unassigned')
    expect(within(second).getByRole('link')).toHaveAttribute('href', '/issues/PRJ-2')
    expect(screen.getByTestId('Home.InProgress.Capped')).toHaveTextContent('Showing 2 of 101 issues')
  })

  it('shows a release with its counts, runs with their starter, and AI work as two counts', async () => {
    serve({ activity })
    renderActivity()

    const release = await screen.findByTestId('Home.InProgress.Release')
    expect(release).toHaveTextContent('3 passed, 1 failed, 2 to test')
    expect(release).toHaveTextContent('In production')
    expect(within(release).getByRole('link')).toHaveAttribute('href', RELEASE)

    const [run, ofAnUnlisted] = screen.getAllByTestId('Home.InProgress.Run')
    await waitFor(() =>
      expect(within(run).getByRole('link')).toHaveAttribute('href', `${RELEASE}/runs/rr1`),
    )
    expect(run).toHaveTextContent('Started by')
    expect(ofAnUnlisted).toHaveTextContent('No area, part 2')
    expect(within(ofAnUnlisted).queryByRole('link')).not.toBeInTheDocument()

    expect(screen.getByTestId('Home.InProgress.Ai')).toHaveTextContent('2 queued, 1 running')
  })
})

describe('Done', () => {
  it('links each line to what it names, and draws plain text where the line names no screen', async () => {
    serve({
      activity: aHomeActivity({
        done: [
          aDoneItem(),
          aDoneItem({ kind: 'RELEASE_CUT', issueKey: null, releaseId: 'rel1', title: 'Web 2.4' }),
          aDoneItem({ kind: 'RELEASE_CLOSED', issueKey: null, releaseId: 'rel2', title: 'Web 2.3' }),
          aDoneItem({ kind: 'RUNBOOK_RUN', issueKey: null, releaseId: 'rel1', runId: 'rr1', title: 'Checks' }),
          aDoneItem({ kind: 'TEST_RUN', issueKey: null, testRunId: 'tr1', title: 'Nightly' }),
          aDoneItem({ kind: 'FINDING_LOGGED', issueKey: null, releaseId: 'rel1', findingId: 'f1', title: 'Rounding' }),
          aDoneItem({ kind: 'RUNBOOK_RUN', issueKey: null, runId: 'rr9', title: 'No release' }),
        ],
        doneTotal: 7,
      }),
    })
    renderActivity()

    const links = await screen.findAllByTestId('Home.Done.Link')

    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/issues/PRJ-1',
      RELEASE,
      '/projects/p1/releases/rel2',
      `${RELEASE}/runs/rr1`,
      '/projects/p1/runs/tr1',
      `${RELEASE}/findings/f1`,
    ])
    expect(screen.getByText('No release').closest('a')).toBeNull()
    expect(screen.queryByTestId('Home.Done.Capped')).not.toBeInTheDocument()
  })

  it('groups by UTC day, names who and marks what AI changed, and counts AI work', async () => {
    serve({
      activity: aHomeActivity({
        done: [
          aDoneItem({
            at: '2027-01-20T00:00:00Z',
            withAi: true,
            by: aHomeActor({ kind: 'ASSISTANT', user: aUserRef({ displayName: 'Nora' }) }),
          }),
          aDoneItem({ issueKey: 'PRJ-2', at: '2027-01-19T23:59:59Z', by: aHomeActor({ kind: 'CI', user: null }) }),
        ],
        doneTotal: 250,
        aiWork: [anAiWorkDone({ count: 37 }), anAiWorkDone({ jobKind: 'something.new' })],
      }),
    })
    renderActivity()

    const [first, second] = await screen.findAllByTestId('Home.Done.Row')

    expect(first).toHaveTextContent('by Nora’s assistant')
    expect(first).toHaveTextContent('with AI')
    expect(second).toHaveTextContent('by CI')
    expect(second).not.toHaveTextContent('with AI')
    expect(screen.getByTestId('Home.Done')).toHaveTextContent(/2027-01-20.*PRJ-1.*2027-01-19.*PRJ-2/)
    expect(screen.getByTestId('Home.Done.Capped')).toHaveTextContent('newest 2 of 250')
    const [known, unknown] = screen.getAllByTestId('Home.Done.AiWork.Row')
    expect(known).toHaveTextContent('Criteria and tasks proposed: 37')
    expect(unknown).toHaveTextContent('something.new: 1')
  })
})

describe('The filters', () => {
  it('reads every project over 7 days when the address names neither', async () => {
    const get = serve()
    renderActivity('/activity?since=forever')

    await screen.findByText('Nothing is in progress')

    expect(reads(get)).toContain('/home/activity?since=7d')
    expect(screen.getByRole('button', { name: '7 days' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('takes both filters from the address, and writes them back to it', async () => {
    const get = serve()
    const user = renderActivity('/activity?project=p1&since=1d')

    await screen.findByText('Nothing is in progress')
    expect(reads(get)).toContain('/home/activity?projectId=p1&since=1d')

    await user.click(screen.getByRole('button', { name: '30 days' }))
    expect(screen.getByTestId('Address')).toHaveTextContent('/activity?project=p1&since=30d')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Project' }), '')
    await user.click(screen.getByRole('button', { name: '7 days' }))

    expect(screen.getByTestId('Address')).toHaveTextContent(/^\/activity$/)
    await waitFor(() => expect(reads(get)).toContain('/home/activity?since=30d'))
  })

  it('does not claim every project when the address names one the list does not', async () => {
    serve()
    renderActivity('/activity?project=p9')

    await screen.findByText('Nothing is in progress')

    expect(screen.getByRole('combobox', { name: 'Project' })).toHaveDisplayValue('Another project')
  })
})
