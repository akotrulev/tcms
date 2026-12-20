import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from './client'

const originalFetch = globalThis.fetch

afterEach(() => {
  globalThis.fetch = originalFetch
})

function refuse(body: Record<string, unknown>) {
  globalThis.fetch = vi.fn(
    async () =>
      new Response(JSON.stringify(body), {
        status: 409,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
  ) as unknown as typeof fetch
}

const demote = () => api.patch('/role-assignments/ra1', { roleId: 'r1' }).catch((e: unknown) => e)

describe('ApiError.problemType', () => {
  it('carries the problem’s type, which is how the two people refusals are told apart', async () => {
    refuse({ type: 'last-manager', title: 'A project needs a Manager', status: 409, detail: 'No.' })

    const error = await demote()

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).problemType).toBe('last-manager')
  })

  it('is null when the body carries none', async () => {
    refuse({ title: 'Conflict', status: 409, detail: 'No.' })

    expect(((await demote()) as ApiError).problemType).toBeNull()
  })
})
