/** Plan 051: starting or continuing the testing of a story before its release is cut. */
import { act, renderHook, waitFor } from '@testing-library/react'
import { createElement, type ComponentProps, type ReactNode } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ProofIssue, TestExecutionSummary, TestRunDetail } from '../../api/types'
import { servingADriftedBody } from '../../test/contractDoubles'
import {
  aProofCase,
  aProofIssue,
  aReleaseProof,
  aRun,
  aTodayItem,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { casesToRun, runnerAddress, useStartTesting, type StartTestingInput } from './useStartTesting'

const FROM = '/projects/p1/board?issue=PRJ-1'
const BACK = encodeURIComponent(FROM)

const ISSUE = aProofIssue({
  key: 'PRJ-1',
  proof: 'TO_TEST',
  cases: [
    aProofCase({ caseId: 'c1', caseKey: 'TC-1', outcome: 'PASSED' }),
    aProofCase({ caseId: 'c2', caseKey: 'TC-2', outcome: 'STALE' }),
    aProofCase({ caseId: 'c3', caseKey: 'TC-3', outcome: 'NOT_RUN' }),
  ],
})
const PROOF = aReleaseProof({ version: '2.4', stackName: 'Web', issues: [ISSUE] })
const OPEN = { ...ISSUE, openRun: { runId: 'r1', runKey: 'TR-1' } }
const BODY = { name: '2.4 · PRJ-1', releaseVersion: '2.4', releaseStack: 'Web', caseIds: ['c2', 'c3'] }

const PASSED = { id: 's1', name: 'Passed', kind: 'PASSED' as const, color: '#000000', countsAsPass: true, isFinal: true }

function row(n: number, status: TestExecutionSummary['status'] = null): TestExecutionSummary {
  return {
    id: `ex${n}`,
    caseId: `c${n}`,
    caseKey: `TC-${n}`,
    caseTitle: 'A case',
    caseVersionNo: 1,
    status,
    assignee: null,
    executedBy: null,
    executedAt: null,
    durationMs: null,
    defects: [],
    quarantined: false,
  }
}

const detail = (id: string, executions: TestExecutionSummary[], run = {}): TestRunDetail => ({
  ...aRun({ id, ...run }),
  executions,
})

/** The open run is `r1`; a run made by the hook is `r9`. */
function serving({ open = detail('r1', []), made = detail('r9', [row(3), row(2)]) } = {}) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/releases\/[^/]+\/proof$/.test(path)) return PROOF
    if (/^\/projects\/p1\/runs\/r1$/.test(path)) return open
    if (/^\/projects\/p1\/runs\/r9$/.test(path)) return made
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

const creating = () => vi.spyOn(api, 'post').mockResolvedValue(aRun({ id: 'r9' }) as never)

function mount() {
  const client = createTestQueryClient()
  const props = { client, route: '/board' } as ComponentProps<typeof TestProviders>
  const wrapper = ({ children }: { children: ReactNode }) => createElement(TestProviders, props, children)
  return renderHook(
    () => {
      const location = useLocation()
      return { testing: useStartTesting(), at: location.pathname + location.search }
    },
    { wrapper },
  )
}

const story = (issue: ProofIssue = ISSUE): StartTestingInput => ({ proof: PROOF, issue, from: FROM })

const runner = (runId: string, executionId: string) =>
  `/projects/p1/runs/${runId}/executions/${executionId}?mode=focus&from=${BACK}`

function start(input: StartTestingInput) {
  const view = mount()
  act(() => view.result.current.testing.start(input))
  return view.result
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('runnerAddress', () => {
  it('opens the runner in focus, with the way back encoded', () => {
    const address = runnerAddress({ projectId: 'p1', runId: 'r1', executionId: 'ex1', from: FROM })

    expect(address).toBe(runner('r1', 'ex1'))
  })

  it('names no way back where none is given', () => {
    const address = runnerAddress({ projectId: 'p1', runId: 'r1', executionId: 'ex1' })

    expect(address).toBe('/projects/p1/runs/r1/executions/ex1?mode=focus')
  })
})

describe('casesToRun', () => {
  it.each(['FAILED', 'BLOCKED_OR_SKIPPED', 'NOT_RUN', 'STALE'] as const)('takes a %s case', (outcome) => {
    expect(casesToRun(aProofIssue({ cases: [aProofCase({ outcome })] }))).toHaveLength(1)
  })

  it('leaves a passed one', () => {
    expect(casesToRun(aProofIssue({ cases: [aProofCase({ outcome: 'PASSED' })] }))).toEqual([])
  })
})

describe('useStartTesting', () => {
  it('makes a run of the cases to run and opens the first by case key', async () => {
    serving()
    const post = creating()

    const result = start(story())

    await waitFor(() => expect(result.current.at).toBe(runner('r9', 'ex2')))
    expect(post).toHaveBeenCalledWith('/projects/p1/runs', BODY, expect.anything())
    expect(result.current.testing.refused).toBeNull()
  })

  it('continues the open run on the story’s first case without a result', async () => {
    serving({ open: detail('r1', [row(1), row(2, PASSED), row(3)]) })
    const post = creating()

    const result = start(story(OPEN))

    await waitFor(() => expect(result.current.at).toBe(runner('r1', 'ex3')))
    expect(post).not.toHaveBeenCalled()
  })

  it.each([
    ['is closed', detail('r1', [row(2)], { status: 'COMPLETED' })],
    ['has a result for every case of the story', detail('r1', [row(2, PASSED), row(3, PASSED)])],
  ])('makes a new run when the open one %s', async (_, open) => {
    serving({ open })
    const post = creating()

    const result = start(story(OPEN))

    await waitFor(() => expect(result.current.at).toBe(runner('r9', 'ex2')))
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('reads the release’s proof for a Today item and continues its run', async () => {
    const get = serving({ open: detail('r1', [row(3)]) })

    const result = start({
      item: aTodayItem({ kind: 'CASES_TO_RUN', testRunId: 'r1', releaseId: 'rel1' }),
      from: FROM,
    })

    await waitFor(() => expect(result.current.at).toBe(runner('r1', 'ex3')))
    expect(get).toHaveBeenCalledWith('/releases/rel1/proof', expect.anything())
  })

  it('makes a run for a Today item with no unfinished one', async () => {
    serving()
    const post = creating()

    const result = start({ item: aTodayItem({ kind: 'CASES_TO_RUN' }), from: FROM })

    await waitFor(() => expect(result.current.at).toBe(runner('r9', 'ex2')))
    expect(post).toHaveBeenCalledWith('/projects/p1/runs', BODY, expect.anything())
  })

  it.each([
    ['the story left it', { issueKey: 'PRJ-404' }],
    ['the item names no release', { releaseId: null }],
  ])('says so when %s', async (_, gone) => {
    serving()

    const result = start({ item: aTodayItem(gone), from: FROM })

    await waitFor(() =>
      expect(result.current.testing.refused?.text).toBe('This story is no longer in its release.'),
    )
  })

  it('runs exactly the named cases anew, whatever is open', async () => {
    const get = serving({ made: detail('r9', [row(1)]) })
    const post = creating()

    const result = start({ ...story(OPEN), caseIds: ['c1'] })

    await waitFor(() => expect(result.current.at).toBe(runner('r9', 'ex1')))
    expect(post).toHaveBeenCalledWith('/projects/p1/runs', { ...BODY, caseIds: ['c1'] }, expect.anything())
    expect(get).not.toHaveBeenCalledWith('/projects/p1/runs/r1', expect.anything())
  })

  it('opens the run page when the run it made has nothing left to record', async () => {
    serving({ made: detail('r9', [row(2, PASSED)]) })
    creating()

    const result = start(story())

    await waitFor(() => expect(result.current.at).toBe('/projects/p1/runs/r9'))
  })

  it('makes nothing where no case is left to run', async () => {
    const post = vi.spyOn(api, 'post')

    const result = start(story(aProofIssue({ cases: [aProofCase({ outcome: 'PASSED' })] })))

    await waitFor(() =>
      expect(result.current.testing.refused).toMatchObject({
        issueKey: 'PRJ-1',
        text: 'No case of this story is left to run.',
      }),
    )
    expect(post).not.toHaveBeenCalled()
  })

  it('offers the override for a run refused for an unapproved case, and sends it', async () => {
    drivingAFailedWrite()
    serving()
    const post = creating().mockRejectedValueOnce(new ApiError(409, 'TC-2 is not approved.'))
    const result = start(story())
    await waitFor(() => expect(result.current.testing.refused?.text).toBe('TC-2 is not approved.'))
    expect(result.current.at).toBe('/board')
    expect(result.current.testing.starting).toBe(false)

    act(() => result.current.testing.refused?.runAnyway?.())

    await waitFor(() => expect(result.current.at).toBe(runner('r9', 'ex2')))
    expect(post).toHaveBeenLastCalledWith(
      '/projects/p1/runs',
      { ...BODY, overrideApprovalGate: true },
      expect.anything(),
    )
  })

  it('says why after another refusal, with no override', async () => {
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(422, 'No case is left to run.'))

    const result = start(story())

    await waitFor(() => expect(result.current.testing.refused?.text).toBe('No case is left to run.'))
    expect(result.current.testing.refused?.runAnyway).toBeUndefined()
  })

  it('keeps one idempotency key for a retry and takes another for another run', async () => {
    drivingAFailedWrite()
    serving()
    const post = creating().mockRejectedValueOnce(new ApiError(503, 'Later.'))
    const view = mount()
    const again = (input: StartTestingInput) => act(() => view.result.current.testing.start(input))
    const key = (call: number) => post.mock.calls[call]?.[2]?.idempotencyKey

    again(story())
    await waitFor(() => expect(view.result.current.testing.refused).not.toBeNull())
    again(story())
    await waitFor(() => expect(view.result.current.at).toBe(runner('r9', 'ex2')))
    again({ ...story(), caseIds: ['c3'] })
    await waitFor(() => expect(post).toHaveBeenCalledTimes(3))

    expect(key(1)).toBe(key(0))
    expect(key(2)).not.toBe(key(1))
    await waitFor(() => expect(view.result.current.testing.starting).toBe(false))
  })

  it('says so when the proof cannot be read', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'boom'))

    const result = start({ item: aTodayItem(), from: FROM })

    await waitFor(() => expect(result.current.testing.refused?.text).toBeTruthy())
    expect(result.current.at).toBe('/board')
  })

  it('treats a run of the wrong shape as a failure', async () => {
    servingADriftedBody()
    vi.spyOn(api, 'get').mockResolvedValue({} as never)

    const result = start(story(OPEN))

    await waitFor(() => expect(result.current.testing.refused?.text).toBeTruthy())
    expect(result.current.at).toBe('/board')
  })
})
