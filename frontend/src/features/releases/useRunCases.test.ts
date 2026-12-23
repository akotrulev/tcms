/** Plan 047: a run over linked cases for a release's version and stack. */
import { act, renderHook, waitFor } from '@testing-library/react'
import { createElement, type ComponentProps, type ReactNode } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { aRun } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { useRunCases } from './useRunCases'

const BODY = {
  name: '2.4 · PAY-1',
  releaseVersion: '2.4',
  releaseStack: 'Backend',
  caseIds: ['c1', 'c2'],
}

const notApproved = () => new ApiError(409, 'TC-1 is not approved.')

function start() {
  const client = createTestQueryClient()
  const props = { client, route: '/release' } as ComponentProps<typeof TestProviders>
  const wrapper = ({ children }: { children: ReactNode }) => createElement(TestProviders, props, children)
  return renderHook(
    () => ({
      running: useRunCases('p1', { version: '2.4', stackName: 'Backend' }),
      at: useLocation().pathname,
    }),
    { wrapper },
  )
}

const run = (hook: ReturnType<typeof start>['result']) =>
  act(() => hook.current.running.run('PAY-1', ['c1', 'c2']))

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('useRunCases', () => {
  it('creates a run for the version and stack, and opens it', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aRun({ id: 'r9' }) as never)
    const { result } = start()

    run(result)

    await waitFor(() => expect(result.current.at).toBe('/projects/p1/runs/r9'))
    expect(post).toHaveBeenCalledWith('/projects/p1/runs', BODY, expect.anything())
    expect(result.current.running.refused).toBeNull()
  })

  it('offers the override for a run refused for an unapproved case, and sends it', async () => {
    drivingAFailedWrite()
    const post = vi
      .spyOn(api, 'post')
      .mockRejectedValueOnce(notApproved())
      .mockResolvedValue(aRun({ id: 'r9' }) as never)
    const { result } = start()
    run(result)
    await waitFor(() => expect(result.current.running.refused?.text).toBe('TC-1 is not approved.'))
    expect(result.current.at).toBe('/release')

    act(() => result.current.running.refused?.runAnyway?.())

    await waitFor(() => expect(result.current.at).toBe('/projects/p1/runs/r9'))
    expect(post).toHaveBeenLastCalledWith(
      '/projects/p1/runs',
      { ...BODY, overrideApprovalGate: true },
      expect.anything(),
    )
  })

  it('does not offer the override again once it was refused too', async () => {
    drivingAFailedWrite()
    const post = vi.spyOn(api, 'post').mockRejectedValue(notApproved())
    const { result } = start()
    run(result)
    await waitFor(() => expect(result.current.running.refused?.runAnyway).toBeDefined())

    act(() => result.current.running.refused?.runAnyway?.())

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    await waitFor(() => expect(result.current.running.refused).not.toBeNull())
    expect(result.current.running.refused?.runAnyway).toBeUndefined()
  })

  it.each([
    ['another refusal', new ApiError(422, 'No case is left to run.')],
    ['a failure that is not the API’s', new Error('offline')],
  ])('says why after %s, with no override', async (_, error) => {
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(error)
    const { result } = start()

    run(result)

    await waitFor(() => expect(result.current.running.refused?.text).toBeTruthy())
    expect(result.current.running.refused?.runAnyway).toBeUndefined()
  })
})
