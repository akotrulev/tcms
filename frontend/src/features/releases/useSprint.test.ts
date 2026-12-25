/** Plan 051: the sprint is a stack's open release, and `?stack=` says which stack. */
import { act, renderHook, waitFor } from '@testing-library/react'
import { createElement, type ComponentProps, type ReactNode } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { Stack } from '../../api/types'
import { aStack } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { useSprint } from './useSprint'

const WEB = aStack({ id: 'st1', name: 'Web', position: 0 })
const APP = aStack({
  id: 'st2',
  name: 'App',
  position: 1,
  openRelease: { id: 'rel2', version: '7.0', targetDate: null, status: 'OPEN' },
})

function serving(stacks: Stack[]) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/projects\/[^/]+\/stacks$/.test(path)) return stacks
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

function mount(query = '', options?: { allStacks?: boolean }) {
  const client = createTestQueryClient()
  const props = { client, route: `/sprint${query}` } as ComponentProps<typeof TestProviders>
  const wrapper = ({ children }: { children: ReactNode }) => createElement(TestProviders, props, children)
  return renderHook(
    () => ({ sprint: useSprint('p1', options), search: useLocation().search }),
    { wrapper },
  )
}

async function read(query = '', options?: { allStacks?: boolean }) {
  const view = mount(query, options)
  await waitFor(() => expect(view.result.current.sprint.state.isSuccess).toBe(true))
  return view.result
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('useSprint', () => {
  it.each([
    ['', 'st1', 'rel1'],
    ['?stack=st2', 'st2', 'rel2'],
    ['?stack=gone', 'st1', 'rel1'],
  ])('with %j is on stack %s and its open release', async (query, stackId, releaseId) => {
    serving([WEB, APP])

    const result = await read(query)

    expect(result.current.sprint.stack?.id).toBe(stackId)
    expect(result.current.sprint.release?.id).toBe(releaseId)
    expect(result.current.sprint.stacks).toHaveLength(2)
  })

  it('shows all stacks until one is picked, where the screen allows it', async () => {
    serving([WEB, APP])

    const result = await read('', { allStacks: true })

    expect(result.current.sprint.stack).toBeUndefined()
    expect(result.current.sprint.release).toBeUndefined()
  })

  it('is on the only stack even where all are allowed', async () => {
    serving([WEB])

    const result = await read('', { allStacks: true })

    expect(result.current.sprint.stack?.id).toBe('st1')
  })

  it('has no stack and no release in a project without one', async () => {
    serving([])

    const result = await read()

    expect(result.current.sprint.stack).toBeUndefined()
    expect(result.current.sprint.release).toBeUndefined()
  })

  it('writes the picked stack to the address and keeps the rest of it', async () => {
    serving([WEB, APP])
    const result = await read('?show=mine')

    act(() => result.current.sprint.selectStack('st2'))

    expect(result.current.search).toBe('?show=mine&stack=st2')
    expect(result.current.sprint.release?.id).toBe('rel2')
  })

  it('drops the stack from the address', async () => {
    serving([WEB, APP])
    const result = await read('?stack=st2', { allStacks: true })

    act(() => result.current.sprint.selectStack(undefined))

    expect(result.current.search).toBe('')
    expect(result.current.sprint.stack).toBeUndefined()
  })

  it('reports a failed read, not a project with no stack', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(500, 'boom'))

    const view = mount()

    await waitFor(() => expect(view.result.current.sprint.state.isError).toBe(true))
    expect(view.result.current.sprint.stack).toBeUndefined()
  })
})
