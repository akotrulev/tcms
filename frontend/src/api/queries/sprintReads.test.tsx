/** Plan 051: Today, a release's proof and its changes. */
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query'
import { renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { servingADriftedBody } from '../../test/contractDoubles'
import { aReleaseChanges, aReleaseProof, aToday } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { api } from '../client'
import { keys } from './keys'
import { useReleaseChanges, useReleaseProof } from './releases'
import { useToday } from './today'

let client: QueryClient

const wrapper = ({ children }: { children: ReactNode }) => (
  <QueryClientProvider client={client}>{children}</QueryClientProvider>
)

beforeEach(() => {
  vi.restoreAllMocks()
  client = createTestQueryClient()
})

function answering(path: RegExp, body: unknown) {
  return vi.spyOn(api, 'get').mockImplementation((async (asked: string) => {
    if (path.test(asked)) return body
    throw new Error(`unmocked read: ${asked}`)
  }) as typeof api.get)
}

describe('Today', () => {
  it.each([
    [undefined, '/home/today'],
    ['p1', '/home/today?projectId=p1'],
  ])('reads what is next for project %s', async (projectId, path) => {
    const get = answering(/^\/home\/today(\?|$)/, aToday())

    const { result } = renderHook(() => useToday(projectId), { wrapper })

    await waitFor(() => expect(result.current.data).toEqual(aToday()))
    expect(get).toHaveBeenCalledWith(path, expect.objectContaining({ timeoutMs: 10_000 }))
    expect(client.getQueryData(keys.homeToday(projectId))).toEqual(aToday())
  })
})

describe('a release’s proof and changes', () => {
  it.each([
    ['proof', useReleaseProof, aReleaseProof()],
    ['changes', useReleaseChanges, aReleaseChanges()],
  ])('reads its %s', async (name, useRead, body) => {
    const get = answering(new RegExp(`^/releases/[^/]+/${name}$`), body)

    const { result } = renderHook(() => useRead('rel1'), { wrapper })

    await waitFor(() => expect(result.current.data).toEqual(body))
    expect(get).toHaveBeenCalledWith(
      `/releases/rel1/${name}`,
      expect.objectContaining({ timeoutMs: 10_000 }),
    )
  })

  it.each([
    ['proof', useReleaseProof],
    ['changes', useReleaseChanges],
  ])('asks for no %s without a release', (_, useRead) => {
    const get = vi.spyOn(api, 'get')

    const { result } = renderHook(() => useRead(undefined), { wrapper })

    expect(result.current.fetchStatus).toBe('idle')
    expect(get).not.toHaveBeenCalled()
  })
})

describe('an answer of the wrong shape', () => {
  it.each<[string, () => { isError: boolean }]>([
    ['Today', () => useToday()],
    ['the proof', () => useReleaseProof('rel1')],
    ['the changes', () => useReleaseChanges('rel1')],
  ])('is a failure of %s, never an empty one', async (_, useRead) => {
    servingADriftedBody()
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockResolvedValue({} as never)

    const { result } = renderHook(useRead, { wrapper })

    await waitFor(() => expect(result.current.isError).toBe(true))
  })
})
