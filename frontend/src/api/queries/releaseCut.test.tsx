import { QueryClientProvider, type QueryClient } from '@tanstack/react-query'
import { renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { aReleaseArea, aReleaseContents, aReleaseIssue } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { api } from '../client'
import { keys } from './keys'
import { useMoveReleaseIssue, useReleaseContents, useSetReleaseArea } from './releases'

/** Plan 041 — the contents, owner and part hooks, ahead of the page that draws them. */

let client: QueryClient

const wrapper = ({ children }: { children: ReactNode }) => (
  <QueryClientProvider client={client}>{children}</QueryClientProvider>
)

beforeEach(() => {
  vi.restoreAllMocks()
  client = createTestQueryClient()
})

describe('a release’s contents', () => {
  it('are read from the release', async () => {
    const get = vi.spyOn(api, 'get').mockResolvedValue(aReleaseContents() as never)

    const { result } = renderHook(() => useReleaseContents('rel1'), { wrapper })

    await waitFor(() => expect(result.current.data).toEqual(aReleaseContents()))
    expect(get).toHaveBeenCalledWith('/releases/rel1/contents', expect.anything())
  })

  it('are read again after an area’s owner changes', async () => {
    client.setQueryData(keys.releaseContents('rel1'), aReleaseContents())
    const put = vi.spyOn(api, 'put').mockResolvedValue(aReleaseArea() as never)
    const input = { areaId: null, part: 1, ownerId: 'u1', name: null }

    const { result } = renderHook(() => useSetReleaseArea('rel1'), { wrapper })
    await result.current.mutateAsync(input)

    expect(put).toHaveBeenCalledWith('/releases/rel1/areas', input, expect.anything())
    expect(client.getQueryState(keys.releaseContents('rel1'))?.isInvalidated).toBe(true)
  })

  it('are replaced by the answer to a part move', async () => {
    const moved = aReleaseContents({ issues: [aReleaseIssue({ part: 2 })] })
    const put = vi.spyOn(api, 'put').mockResolvedValue(moved as never)

    const { result } = renderHook(() => useMoveReleaseIssue('rel1'), { wrapper })
    await result.current.mutateAsync({ key: 'ACME-1', input: { part: 2 } })

    expect(put).toHaveBeenCalledWith(
      '/releases/rel1/issues/ACME-1/part',
      { part: 2 },
      expect.anything(),
    )
    expect(client.getQueryData(keys.releaseContents('rel1'))).toEqual(moved)
  })
})
