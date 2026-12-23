/** Plan 047: one request an issue, and each job run on the person's key. */
import { act, renderHook, waitFor } from '@testing-library/react'
import { createElement, type ComponentProps, type ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { AiJob } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { anAiJob, anAiJobPage } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { saveModelKey } from '../assistant/keyStore'
import { useSuggestCases } from './useSuggestCases'

function serve(jobs: AiJob[] = []) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/projects/p1/ai-jobs?')) return anAiJobPage({ items: jobs, total: jobs.length })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return vi.spyOn(api, 'post').mockImplementation((async (path: string) => ({
    jobId: `aj-${path.split('/')[2]}`,
  })) as never)
}

/** The gateway, answering each run with the next of `statuses`. */
function gateway(...statuses: number[]) {
  const run: string[] = []
  vi.stubGlobal('fetch', async (input: RequestInfo | URL) => {
    run.push(String(input))
    const status = statuses[run.length - 1] ?? 202
    return new Response(status === 202 ? null : '{}', {
      status,
      headers: { 'content-type': 'application/problem+json' },
    })
  })
  return run
}

const saveKey = () =>
  saveModelKey('u1', { key: 'sk-ant-test', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })

function start() {
  const client = createTestQueryClient()
  const props = { client, userId: 'u1' } as ComponentProps<typeof TestProviders>
  const wrapper = ({ children }: { children: ReactNode }) => createElement(TestProviders, props, children)
  return renderHook(() => useSuggestCases('p1', { enabled: true }), { wrapper })
}

describe('useSuggestCases', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
    window.sessionStorage.clear()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('asks once an issue and runs each job on the key', async () => {
    const post = serve()
    const run = gateway()
    saveKey()
    const { result } = start()

    act(() => result.current.suggest(['PAY-1', 'PAY-2']))

    await waitFor(() =>
      expect(run).toEqual(['/api/assist/jobs/aj-PAY-1/run', '/api/assist/jobs/aj-PAY-2/run']),
    )
    expect(post).toHaveBeenCalledTimes(2)
    expect(result.current.needsKey).toBe(false)
  })

  it('goes on past a job somebody else took', async () => {
    serve()
    const run = gateway(409)
    saveKey()
    const { result } = start()

    act(() => result.current.suggest(['PAY-1', 'PAY-2']))

    await waitFor(() => expect(run).toHaveLength(2))
    expect(result.current.problem).toBeUndefined()
  })

  it('stops at any other refusal and says why', async () => {
    serve()
    const run = gateway(503)
    saveKey()
    const { result } = start()

    act(() => result.current.suggest(['PAY-1', 'PAY-2']))

    await waitFor(() => expect(result.current.problem).toBeDefined())
    expect(run).toHaveLength(1)
  })

  it('runs nothing without a key, and says one is needed', async () => {
    const post = serve()
    const run = gateway()
    const { result } = start()

    act(() => result.current.suggest(['PAY-1']))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(result.current.needsKey).toBe(true)
    expect(run).toEqual([])
    act(() => result.current.closeKeyPrompt())
    expect(result.current.needsKey).toBe(false)
  })

  it('runs the jobs that were queued when one request is refused', async () => {
    drivingAFailedWrite()
    const post = serve()
    post.mockRejectedValueOnce(new ApiError(409, 'AI is switched off'))
    const run = gateway()
    saveKey()
    const { result } = start()

    act(() => result.current.suggest(['PAY-1', 'PAY-2']))

    await waitFor(() => expect(run).toEqual(['/api/assist/jobs/aj-PAY-2/run']))
  })

  it.each([
    ['QUEUED', { state: 'looking' }],
    ['RUNNING', { state: 'looking' }],
    ['CANCELLED', null],
  ] as const)('reads a %s job of the issue', async (state, expected) => {
    serve([anAiJob({ kind: 'case.suggest', subjectKey: 'PAY-1', state })])
    const { result } = start()

    await waitFor(() => expect(api.get).toHaveBeenCalled())

    await waitFor(() => expect(result.current.runOf('PAY-1')).toEqual(expected))
  })

  it('ignores jobs of other issues and other kinds', async () => {
    serve([
      anAiJob({ id: 'a', kind: 'case.suggest', subjectKey: 'PAY-2', state: 'RUNNING' }),
      anAiJob({ id: 'b', kind: 'pack.write', subjectKey: 'PAY-1', state: 'RUNNING' }),
    ])
    const { result } = start()

    await waitFor(() => expect(result.current.runOf('PAY-2')).toEqual({ state: 'looking' }))

    expect(result.current.runOf('PAY-1')).toBeNull()
  })
})
