/** Plan 048 FE1: asking for a proposal and running the job on the person's own key. */
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { aRefinementRequest } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { recording, type SentRequest } from '../assistant/testSupport'
import { useRequestRefinement } from './useRequestRefinement'

const KEY = 'sk-ant-test-0000'
const REQUEST_PATH = '/issues/PRJ-2/refinement/request'

let sent: SentRequest[]

function gateway(response: () => Response = () => new Response(null, { status: 202 })) {
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    sent.push(recording(input, init))
    return response()
  })
}

const refused = (status: number, code: string) => () =>
  new Response(JSON.stringify({ code }), { status, headers: { 'content-type': 'application/json' } })

const serve = () => vi.spyOn(api, 'post').mockResolvedValue(aRefinementRequest({ jobId: 'aj7' }) as never)

function open() {
  const client = createTestQueryClient()
  return renderHook(() => useRequestRefinement('p1'), {
    wrapper: ({ children }: { children: ReactNode }) => (
      <TestProviders client={client} userId="u1">
        {children}
      </TestProviders>
    ),
  })
}

async function ask(view: ReturnType<typeof open>, note?: string) {
  let taken: boolean | undefined
  await act(async () => {
    taken = await view.result.current.request('PRJ-2', note)
  })
  return taken
}

const holdMyKey = () =>
  saveModelKey('u1', { key: KEY, provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

beforeEach(() => {
  vi.restoreAllMocks()
  sent = []
  forgetModelKey('u1')
})

afterEach(() => vi.unstubAllGlobals())

describe('useRequestRefinement', () => {
  it('asks with the note and leaves the job waiting when no key is held', async () => {
    const post = serve()
    gateway()
    const view = open()

    const taken = await ask(view, 'split the import')

    expect(taken).toBe(true)
    expect(post).toHaveBeenCalledWith(REQUEST_PATH, { note: 'split the import' }, expect.anything())
    expect(sent).toEqual([])
    expect(view.result.current.pollUntil).toBe(0)
  })

  it('asks with an empty body when there is no note', async () => {
    const post = serve()
    gateway()

    await ask(open())

    expect(post).toHaveBeenCalledWith(REQUEST_PATH, {}, expect.anything())
  })

  it('runs the job it was answered, on the person’s key, and watches the list for it', async () => {
    serve()
    gateway()
    holdMyKey()
    const view = open()

    await ask(view)

    expect(sent.map((request) => request.url)).toEqual(['/api/assist/jobs/aj7/run'])
    expect(sent[0].headers['x-model-key']).toBe(KEY)
    expect(view.result.current.pollUntil).toBeGreaterThan(Date.now())
    expect(view.result.current.problem).toBeUndefined()
  })

  it('reports a request the server refuses and runs nothing', async () => {
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(409, 'AI is off.'))
    gateway()
    holdMyKey()
    const view = open()

    const taken = await ask(view)

    expect(taken).toBe(false)
    expect(sent).toEqual([])
    await waitFor(() => expect(view.result.current.asking).toBe(false))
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
