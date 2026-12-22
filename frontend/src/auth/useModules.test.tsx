import { renderHook, waitFor } from '@testing-library/react'
import { QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../api/client'
import { allModules, heldPermissions } from '../test/permissions'
import { createTestQueryClient } from '../test/queryClient'
import { drivingAFailedRead } from '../test/renderFailures'
import { useModules } from './useModules'

function read() {
  const client = createTestQueryClient()
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  )
  return renderHook(() => useModules(), { wrapper })
}

describe('useModules', () => {
  it('draws no module while the switches are not known', () => {
    vi.spyOn(api, 'get').mockImplementation(() => new Promise(() => {}))

    const { result } = read()

    expect(result.current.known).toBe(false)
    expect(result.current.isOn('time')).toBe(false)
  })

  it('answers what the company permissions read says', async () => {
    vi.spyOn(api, 'get').mockResolvedValue({
      ...heldPermissions([], {}, null),
      modules: allModules({ staffing: false }),
    } as never)

    const { result } = read()

    await waitFor(() => expect(result.current.known).toBe(true))
    expect(result.current.isOn('time')).toBe(true)
    expect(result.current.isOn('staffing')).toBe(false)
  })

  it('counts a module as on when the read fails, so the API is what refuses', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'boom'))

    const { result } = read()

    await waitFor(() => expect(result.current.known).toBe(true))
    expect(result.current.isOn('billing')).toBe(true)
  })
})
