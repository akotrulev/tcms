/** Plan 049 FE2: asking for a digest, running it on the person's own key and following the job. */
import { act, renderHook, waitFor } from '@testing-library/react'
import { createElement, type ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { keys } from '../../api/queries/keys'
import type { AiJob } from '../../api/types'
import { anAiJob, anAiShare } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'
import { useRequestDigest } from './useRequestDigest'

const KEY = 'sk-ant-test-0000'
const REQUEST_PATH = '/projects/p1/digest/request'
const HOME_KEY = keys.homeAiShare(undefined)

const digestJob = (overrides: Partial<AiJob> = {}) =>
  anAiJob({ kind: 'digest.write', title: 'Digest — PRJ', waitingReason: 'NEEDS_A_PERSON', ...overrides })

const RUNNING: Partial<AiJob> = { state: 'RUNNING', waitingReason: null }

let sent: SentRequest[]
/** What `GET /ai-jobs/{id}` answers. */
let job: AiJob

function gateway(response: () => Response = () => new Response(null, { status: 202 }), claimed: Partial<AiJob> = RUNNING) {
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    sent.push(recording(input, init))
    const answer = response()
    if (answer.ok) job = { ...job, ...claimed }
    return answer
  })
}

const refused = (status: number, code: string) => () =>
  new Response(JSON.stringify({ code }), { status, headers: { 'content-type': 'application/json' } })

function serve(stored: AiJob = digestJob()) {
  job = stored
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/ai-jobs/aj1') return job
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const post = vi.spyOn(api, 'post').mockResolvedValue(stored as never)
  return { get, post }
}

function open() {
  const client = createTestQueryClient()
  const props = { client, userId: 'u1' } as Parameters<typeof TestProviders>[0]
  const wrapper = ({ children }: { children: ReactNode }) => createElement(TestProviders, props, children)
  return { ...renderHook(() => useRequestDigest('p1'), { wrapper }), client }
}

const ask = (view: ReturnType<typeof open>) => act(() => view.result.current.request('7d'))

const holdMyKey = () =>
  saveModelKey('u1', { key: KEY, provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

const homeIsStale = (view: ReturnType<typeof open>) => view.client.getQueryState(HOME_KEY)?.isInvalidated

beforeEach(() => {
  vi.restoreAllMocks()
  sent = []
  forgetModelKey('u1')
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('useRequestDigest', () => {
  it('asks for the period and leaves the job waiting when no key is held', async () => {
    const { post } = serve()
    gateway()
    const view = open()
    view.client.setQueryData(HOME_KEY, anAiShare())

    await ask(view)

    expect(post).toHaveBeenCalledWith(REQUEST_PATH, { since: '7d' }, expect.anything())
    expect(sent).toEqual([])
    await waitFor(() => expect(view.result.current.job?.state).toBe('WAITING'))
    expect(view.result.current.writing).toBe(false)
    expect(view.result.current.hasKey).toBe(false)
    expect(homeIsStale(view)).toBe(true)
  })

  it('runs the job on the person’s key, and reads Home again when it ends', async () => {
    serve()
    gateway()
    holdMyKey()
    const view = open()

    await ask(view)

    expect(sent.map((request) => request.url)).toEqual(['/api/assist/jobs/aj1/run'])
    expect(sent[0].headers['x-model-key']).toBe(KEY)
    await waitFor(() => expect(view.result.current.writing).toBe(true))
    view.client.setQueryData(HOME_KEY, anAiShare())
    expect(homeIsStale(view)).toBe(false)

    job = { ...job, state: 'DONE' }
    await act(() => view.client.invalidateQueries({ queryKey: keys.aiJobsRoot('p1') }))

    await waitFor(() => expect(homeIsStale(view)).toBe(true))
    expect(view.result.current.writing).toBe(false)
  })

  it('keeps reading a job that still says it waits just after the claim', async () => {
    vi.useFakeTimers()
    const { get } = serve()
    gateway(undefined, {})
    holdMyKey()
    const view = open()
    await ask(view)
    const before = get.mock.calls.length

    await act(() => vi.advanceTimersByTimeAsync(5_000))

    expect(get.mock.calls.length).toBeGreaterThan(before)
  })

  it('follows an open job that already runs, and does not run it again', async () => {
    serve(digestJob(RUNNING))
    gateway()
    holdMyKey()
    const view = open()

    await ask(view)

    expect(sent).toEqual([])
    await waitFor(() => expect(view.result.current.writing).toBe(true))
  })

  it('reports a request the server refuses and runs nothing', async () => {
    drivingAFailedWrite()
    serve()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(409, 'AI is off.'))
    gateway()
    holdMyKey()
    const view = open()

    await ask(view)

    expect(sent).toEqual([])
    expect(view.result.current.asking).toBe(false)
    expect(view.result.current.job).toBeUndefined()
  })

  it('says nothing when somebody else already took the job', async () => {
    serve()
    gateway(refused(409, 'job_not_waiting'))
    holdMyKey()
    const view = open()

    await ask(view)

    expect(sent).toHaveLength(1)
    expect(view.result.current.problem).toBeUndefined()
  })

  it('says why the gateway would not run it, and forgets that on the next request', async () => {
    serve()
    gateway(refused(400, 'byo_key_rejected'))
    holdMyKey()
    const view = open()

    await ask(view)
    const first = view.result.current.problem
    gateway()
    await ask(view)

    expect(first?.title).toBe('Your key was refused')
    expect(view.result.current.problem).toBeUndefined()
  })
})
