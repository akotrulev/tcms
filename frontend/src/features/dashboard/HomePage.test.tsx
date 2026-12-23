import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { HomeActivity, NeedsYou, NeedsYouItem, NeedsYouKind, Project } from '../../api/types'
import {
  aDoneItem,
  aHomeActivity,
  aHomeActor,
  aHomeIssue,
  aHomeRelease,
  aHomeRun,
  aNeedsYou,
  anAiShare,
  anAssistStatus,
  aNeedsYouItem,
  aProject,
  aUserRef,
  anAiWorkDone,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { HomePage } from './HomePage'

const PROJECTS = [aProject({ id: 'p1', key: 'PRJ', name: 'Project' })]

interface World {
  projects?: Project[]
  needsYou?: NeedsYou | Error
  activity?: HomeActivity | Error
}

function serve({ projects = PROJECTS, needsYou = aNeedsYou(), activity = aHomeActivity() }: World = {}) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects') return projects
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (/^\/home\/ai-share(\?|$)/.test(path)) return anAiShare()
    const answer = /^\/home\/needs-you(\?|$)/.test(path)
      ? needsYou
      : /^\/home\/activity(\?|$)/.test(path)
        ? activity
        : new Error(`unmocked read: ${path}`)
    if (answer instanceof Error) throw answer
    return answer
  }) as never)
}

function Address() {
  const { pathname, search } = useLocation()
  return <output data-testid="Address">{`${pathname}${search}`}</output>
}

function renderHome(route = '/') {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} route={route} userId="u1">
      <HomePage />
      <Address />
    </TestProviders>,
  )
  return user
}

const waiting = (items: NeedsYouItem[], total = items.length) => aNeedsYou({ items, total })

const rows = () => screen.queryAllByTestId('Home.NeedsYouRow')

const reads = (get: ReturnType<typeof serve>) => get.mock.calls.map(([path]) => path)

afterEach(() => {
  vi.useRealTimers()
})

describe('Home regions', () => {
  it('shows a skeleton in each region until it answers, and says so when that takes long', async () => {
    vi.useFakeTimers()
    vi.spyOn(api, 'get').mockImplementation((() => new Promise(() => {})) as never)
    renderHome()

    expect(screen.getByTestId('Home.NeedsYou.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.InProgress.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.Done.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.Digest.Content.Loading')).toBeInTheDocument()
    expect(screen.getByTestId('Home.AiShare.Content.Loading')).toBeInTheDocument()
    expect(screen.queryByText('Still loading…')).not.toBeInTheDocument()

    await act(() => vi.advanceTimersByTimeAsync(4_000))

    expect(screen.getAllByText('Still loading…')).toHaveLength(5)
  })

  it('says nothing waits, nothing is in progress and nothing was finished', async () => {
    serve()
    renderHome()

    expect(await screen.findByText('Nothing waits on you')).toBeInTheDocument()
    expect(await screen.findByText('Nothing is in progress')).toBeInTheDocument()
    expect(screen.getByText('Nothing was finished in this period')).toBeInTheDocument()
  })

  it('says there is no project in every region, and links to Projects', async () => {
    serve({ projects: [aProject({ archived: true })] })
    renderHome()

    await waitFor(() => expect(screen.getAllByText('No project yet')).toHaveLength(5))
    for (const link of screen.getAllByRole('link', { name: 'Go to Projects' })) {
      expect(link).toHaveAttribute('href', '/projects')
    }
  })

  it('fails one region alone, and reads it again on retry', async () => {
    drivingAFailedRead()
    const get = serve({
      needsYou: new ApiError(500, 'Server Error'),
      activity: aHomeActivity({ issues: [aHomeIssue()], issuesTotal: 1 }),
    })
    const user = renderHome()

    await screen.findByTestId('Home.NeedsYou.Content.Error')
    expect(screen.getByTestId('Home.InProgress.Issue')).toBeInTheDocument()
    expect(screen.queryByText('Nothing waits on you')).not.toBeInTheDocument()

    const before = reads(get).filter((path) => path === '/home/needs-you').length
    await user.click(screen.getByTestId('Home.NeedsYou.Content.Retry'))

    await waitFor(() =>
      expect(reads(get).filter((path) => path === '/home/needs-you').length).toBeGreaterThan(before),
    )
  })

  it('keeps what waits when the activity cannot be read', async () => {
    drivingAFailedRead()
    serve({ needsYou: waiting([aNeedsYouItem()]), activity: new ApiError(500, 'Server Error') })
    renderHome()

    await screen.findByTestId('Home.InProgress.Content.Error')
    expect(screen.getByTestId('Home.Done.Content.Error')).toBeInTheDocument()
    expect(await screen.findByTestId('Home.NeedsYouRow')).toBeInTheDocument()
  })
})

const item = (kind: NeedsYouKind, overrides: Partial<NeedsYouItem> = {}) =>
  aNeedsYouItem({
    kind,
    projectId: 'p1',
    releaseId: 'rel1',
    issueKey: 'PRJ-7',
    runId: 'rr1',
    findingId: 'f1',
    ...overrides,
  })

const RELEASE = '/projects/p1/releases/rel1'

describe('What waits', () => {
  it.each<[NeedsYouKind, string, string]>([
    ['VERDICT_FAILED', 'Testing failed', '/issues/PRJ-7'],
    ['RETEST', 'Ready to test again', RELEASE],
    ['RUN_CHECK', 'A run result waits for a check', `${RELEASE}/runs/rr1`],
    ['RUN_ASSUMPTION', 'A run’s assumption waits to be confirmed', `${RELEASE}/runs/rr1`],
    ['FINDING', 'A bug finding is open', `${RELEASE}/findings/f1`],
    ['FINDING_QUESTION', 'A question finding is open', `${RELEASE}/findings/f1`],
    ['AREA_UNOWNED', 'A part of a release has no tester', RELEASE],
    ['CLOSE_BLOCKED', 'A release in production cannot close yet', RELEASE],
    ['ISSUE_BLOCKED', 'An issue is blocked', '/issues/PRJ-7'],
    ['MERGE_WAITING', 'A merged issue could not enter a release', '/issues/PRJ-7'],
    ['AREA_PROPOSED', 'AI proposed a new area', '/projects/p1/settings/classification'],
    ['REFINEMENT_ITEMS', 'Proposed criteria and tasks wait for a decision', '/issues/PRJ-7'],
    ['REFINEMENT_QUESTION', 'Questions about an issue have no answer', '/issues/PRJ-7'],
    ['CASE_REVIEW', 'Proposed test cases for an issue wait for review', '/issues/PRJ-7'],
    ['CASE_PROPOSAL', 'Test case proposals wait for review', '/projects/p1/generated-cases'],
    ['REVIEW_REQUESTED', 'A review is waiting', '/my-work'],
    ['AI_WAITING', 'AI work is waiting', '/projects/p1/ai'],
    ['AI_FAILED', 'AI work failed', '/projects/p1/ai'],
  ])('says %s in plain words and links to where it is resolved', async (kind, sentence, href) => {
    serve({ needsYou: waiting([item(kind)]) })
    renderHome()

    const row = await screen.findByTestId('Home.NeedsYouRow')

    expect(row).toHaveTextContent(sentence)
    expect(row).toHaveTextContent('PRJ')
    expect(row).toHaveTextContent('PRJ-7 Sign-out clears the session')
    expect(row).toHaveAttribute('href', href)
  })

  it('says why AI work waits, and how many jobs', async () => {
    serve({
      needsYou: waiting([
        item('AI_WAITING', { waitingReason: 'BUDGET_SPENT', count: 3, issueKey: null, title: 'AI work' }),
      ]),
    })
    renderHome()

    expect(await screen.findByTestId('Home.NeedsYouRow')).toHaveTextContent(
      'AI work waits: this month’s budget is spent (3)',
    )
  })

  it('separates yours from what is open to anyone, each with its count', async () => {
    serve({
      needsYou: waiting([
        item('ISSUE_BLOCKED', { issueKey: 'PRJ-2', owner: 'ANYONE' }),
        item('VERDICT_FAILED', { issueKey: 'PRJ-3' }),
      ]),
    })
    renderHome()

    await screen.findAllByTestId('Home.NeedsYouRow')

    expect(screen.getByTestId('Home.NeedsYou')).toHaveTextContent(/Yours \(1\).*PRJ-3.*Open to anyone \(1\).*PRJ-2/)
  })

  it('draws three of one kind in one project as three rows', async () => {
    serve({ needsYou: waiting([1, 2, 3].map((n) => item('ISSUE_BLOCKED', { issueKey: `PRJ-${n}` }))) })
    renderHome()

    await waitFor(() => expect(rows()).toHaveLength(3))
    expect(screen.queryByTestId('Home.NeedsYouMore')).not.toBeInTheDocument()
  })

  it('folds four of one kind in one project into one row that opens, where the oldest stood', async () => {
    serve({
      needsYou: waiting([
        ...[1, 2].map((n) => item('ISSUE_BLOCKED', { issueKey: `PRJ-${n}` })),
        item('VERDICT_FAILED', { issueKey: 'PRJ-9' }),
        ...[3, 4].map((n) => item('ISSUE_BLOCKED', { issueKey: `PRJ-${n}` })),
      ]),
    })
    const user = renderHome()
    const fold = await screen.findByTestId('Home.NeedsYouMore')

    expect(fold).toHaveTextContent('An issue is blocked PRJ 4 items')
    expect(fold).toHaveAttribute('aria-expanded', 'false')
    expect(rows()).toHaveLength(1)
    expect(screen.getByTestId('Home.NeedsYou')).toHaveTextContent(/4 items.*PRJ-9/)

    await user.click(fold)

    expect(fold).toHaveAttribute('aria-expanded', 'true')
    expect(rows()).toHaveLength(5)
    expect(screen.getByTestId('Home.NeedsYou')).toHaveTextContent(/PRJ-1.*PRJ-2.*PRJ-3.*PRJ-4.*PRJ-9/)
  })

  it('does not fold one kind across two projects', async () => {
    serve({
      needsYou: waiting(
        ['p1', 'p1', 'p2', 'p2'].map((projectId, n) =>
          item('ISSUE_BLOCKED', { projectId, issueKey: `PRJ-${n}` }),
        ),
      ),
    })
    renderHome()

    await waitFor(() => expect(rows()).toHaveLength(4))
  })

  it('says how many there are when it shows the oldest only', async () => {
    serve({ needsYou: waiting([item('ISSUE_BLOCKED')], 340) })
    renderHome()

    expect(await screen.findByTestId('Home.NeedsYou.Capped')).toHaveTextContent('the oldest 1 of 340')
  })
})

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
    renderHome()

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
    renderHome()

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
    renderHome()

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
    renderHome()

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
    renderHome('/?since=forever')

    await screen.findByText('Nothing waits on you')

    expect(reads(get)).toContain('/home/needs-you')
    expect(reads(get)).toContain('/home/activity?since=7d')
    expect(screen.getByRole('button', { name: '7 days' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('takes both filters from the address, and writes them back to it', async () => {
    const get = serve()
    const user = renderHome('/?project=p1&since=1d')

    await screen.findByText('Nothing waits on you')
    expect(reads(get)).toContain('/home/needs-you?projectId=p1')
    expect(reads(get)).toContain('/home/activity?projectId=p1&since=1d')

    await user.click(screen.getByRole('button', { name: '30 days' }))
    expect(screen.getByTestId('Address')).toHaveTextContent('/?project=p1&since=30d')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Project' }), '')
    await user.click(screen.getByRole('button', { name: '7 days' }))

    expect(screen.getByTestId('Address')).toHaveTextContent(/^\/$/)
    await waitFor(() => expect(reads(get)).toContain('/home/activity?since=30d'))
  })

  it('does not claim every project when the address names one the list does not', async () => {
    serve()
    renderHome('/?project=p9')

    await screen.findByText('Nothing waits on you')

    expect(screen.getByRole('combobox', { name: 'Project' })).toHaveDisplayValue('Another project')
  })
})
