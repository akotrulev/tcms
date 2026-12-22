import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { toast as sonner } from 'sonner'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AiJob, PackWriteResult } from '../../api/types'
import { anAiJob, anAiJobPage, aPackWriteResult } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'
import { useWritePacks } from './useWritePacks'

/** Plan 044, S1 — writing on the person's key. The journeys are `PackJourneys.test.tsx`'s. */

const KEY = 'sk-ant-test-0000'

const waiting = (id: string, subjectKey: string) =>
  anAiJob({ id, kind: 'pack.write', subjectId: 'rel1', subjectKey, waitingReason: 'NEEDS_A_PERSON' })

let jobs: AiJob[]
let sent: SentRequest[]

/** The gateway: each claim is answered by `answer`, and a claimed job reads as running. */
function gateway(answer: (jobId: string) => Response | Promise<Response> = () => claimed()) {
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const id = /\/api\/assist\/jobs\/([^/]+)\/run$/.exec(String(input))?.[1] ?? ''
    sent.push(recording(input, init))
    const response = await answer(id)
    if (response.status === 202) {
      jobs = jobs.map((job) => (job.id === id ? { ...job, state: 'RUNNING', waitingReason: null } : job))
    }
    return response
  })
}

const claimed = () => new Response(null, { status: 202 })
const refused = (status: number, code: string) =>
  new Response(JSON.stringify({ code }), { status, headers: { 'content-type': 'application/json' } })

const claimedIds = () => sent.map((request) => request.url.split('/').at(-2))

function serve(parts: PackWriteResult['parts'] = []) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/projects/p1/ai-jobs?')) return anAiJobPage({ items: jobs, total: jobs.length })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return vi.spyOn(api, 'post').mockResolvedValue(aPackWriteResult({ parts }) as never)
}

async function open() {
  const client = createTestQueryClient()
  const view = renderHook(() => useWritePacks('p1', 'rel1', { enabled: true }), {
    wrapper: ({ children }: { children: ReactNode }) => (
      <TestProviders client={client} userId="u1">
        {children}
      </TestProviders>
    ),
  })
  await waitFor(() => expect(view.result.current.jobs.data).toBeDefined())
  return view
}

const haveKey = () =>
  saveModelKey('u1', { key: KEY, provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

beforeEach(() => {
  vi.restoreAllMocks()
  jobs = [waiting('aj-pay', 'a-pay:1'), waiting('aj-chk', 'a-chk:1')]
  sent = []
  forgetModelKey('u1')
})

afterEach(() => vi.unstubAllGlobals())

describe('without a key', () => {
  it('asks for the writing, asks for a key and runs nothing', async () => {
    const post = serve([{ areaId: 'a-pay', part: 1 }])
    gateway()
    const view = await open()

    await act(async () => view.result.current.write())

    await waitFor(() => expect(view.result.current.asking).toBe(false))
    expect(post).toHaveBeenCalledWith('/releases/rel1/pack/write', {}, expect.anything())
    expect(view.result.current.needsKey).toBe(true)
    expect(sent).toEqual([])
    act(() => view.result.current.closeKeyPrompt())
    expect(view.result.current.needsKey).toBe(false)
  })
})

describe('with a key', () => {
  beforeEach(haveKey)

  it('claims one job at a time, sending the key to the gateway only', async () => {
    const post = serve([{ areaId: 'a-pay', part: 1 }])
    let release = (_: Response) => {}
    gateway((id) => (id === 'aj-pay' ? new Promise<Response>((done) => (release = done)) : claimed()))
    const view = await open()

    await act(async () => view.result.current.write())
    await waitFor(() => expect(claimedIds()).toEqual(['aj-pay']))
    await act(async () => release(claimed()))

    await waitFor(() => expect(claimedIds()).toEqual(['aj-pay', 'aj-chk']))
    expect(sent.map((request) => request.headers['x-model-key'])).toEqual([KEY, KEY])
    expect(JSON.stringify(post.mock.calls)).not.toContain(KEY)
  })

  it('names the part it was asked for and leaves the others waiting', async () => {
    const post = serve([{ areaId: 'a-chk', part: 1 }])
    gateway()
    const view = await open()

    await act(async () => view.result.current.write({ areaId: 'a-chk', part: 1 }))

    await waitFor(() => expect(claimedIds()).toEqual(['aj-chk']))
    expect(post).toHaveBeenCalledWith(
      '/releases/rel1/pack/write',
      { areaId: 'a-chk', part: 1 },
      expect.anything(),
    )
    await waitFor(() => expect(view.result.current.jobs.data?.[1].state).toBe('RUNNING'))
    expect(claimedIds()).toEqual(['aj-chk'])
  })

  it('runs a follow-up job of a part it was asked for, and no other part’s', async () => {
    jobs = [waiting('aj-pay', 'a-pay:1')]
    serve([{ areaId: 'a-pay', part: 1 }])
    gateway()
    const view = await open()
    await act(async () => view.result.current.write({ areaId: 'a-pay', part: 1 }))
    await waitFor(() => expect(view.result.current.jobs.data?.[0].state).toBe('RUNNING'))

    jobs = [waiting('aj-pay-2', 'a-pay:1'), waiting('aj-new', 'a-chk:1')]
    await act(async () => void (await view.result.current.jobs.refetch()))

    await waitFor(() => expect(view.result.current.jobs.data?.[0].state).toBe('RUNNING'))
    expect(claimedIds()).toEqual(['aj-pay', 'aj-pay-2'])
  })

  it('goes on to the next job when one was taken by somebody else', async () => {
    serve()
    gateway((id) => (id === 'aj-pay' ? refused(409, 'job-not-claimable') : claimed()))
    const view = await open()

    await act(async () => view.result.current.write())

    await waitFor(() => expect(claimedIds()).toEqual(['aj-pay', 'aj-chk']))
    expect(view.result.current.problem).toBeUndefined()
  })

  it('stops at a refused key and says so', async () => {
    serve()
    gateway(() => refused(422, 'byo_key_rejected'))
    const view = await open()

    await act(async () => view.result.current.write())

    await waitFor(() => expect(view.result.current.problem?.title).toBe('Your key was refused'))
    expect(claimedIds()).toEqual(['aj-pay'])
  })

  it('says there is nothing to write when no part is missing or waiting', async () => {
    jobs = []
    serve([])
    gateway()
    const said = vi.spyOn(sonner, 'info')
    const view = await open()

    await act(async () => view.result.current.write())

    await waitFor(() => expect(said).toHaveBeenCalledWith('Nothing to write', expect.anything()))
    expect(sent).toEqual([])
  })

  it('runs nothing when the request is refused', async () => {
    drivingAFailedWrite()
    const post = serve()
    post.mockRejectedValue(new ApiError(422, 'This release is closed.'))
    gateway()
    const view = await open()

    await act(async () => view.result.current.write())

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(sent).toEqual([])
  })
})
