/** Plan 051 FE1: the sprint pulse of a project's Today, per stack's open release. */
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseProof, Stack } from '../../api/types'
import { aProofTotals, aReleaseProof, aStack } from '../../test/fixtures'
import { MANAGER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { SprintPulse } from './SprintPulse'

interface World {
  stacks?: Stack[] | Error
  proof?: ReleaseProof | Error
}

const PROOF = aReleaseProof({ totals: aProofTotals({ issues: 4, built: 3, proven: 2, failing: 1 }) })

function serve({ stacks = [aStack()], proof = PROOF }: World = {}) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MANAGER_KEYS)
    const answer = /^\/projects\/p1\/stacks$/.test(path)
      ? stacks
      : /^\/releases\/[^/]+\/proof$/.test(path)
        ? proof
        : new Error(`unmocked read: ${path}`)
    if (answer instanceof Error) throw answer
    return answer
  }) as never)
}

function open() {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <SprintPulse projectId="p1" />
    </TestProviders>,
  )
  return user
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('SprintPulse', () => {
  it('shows a skeleton until the stacks are read', () => {
    serve()
    open()

    expect(screen.getByTestId('Today.Pulse.Content.Loading')).toBeInTheDocument()
  })

  it('fails with a retry that reads the stacks again', async () => {
    drivingAFailedRead()
    const get = serve({ stacks: new ApiError(500, 'Server Error') })
    const user = open()

    await user.click(await screen.findByTestId('Today.Pulse.Content.Retry'))

    expect(get.mock.calls.length).toBeGreaterThan(1)
  })

  it('links to where a stack is added when there is none', async () => {
    serve({ stacks: [] })
    open()

    expect(await screen.findByTestId('Today.Pulse.AddStack.Link')).toHaveAttribute(
      'href',
      '/projects/p1/settings/stacks',
    )
  })

  it('shows the release’s figures and no picker for one stack', async () => {
    serve()
    open()

    expect(await screen.findByText('3 of 4')).toBeInTheDocument()
    expect(screen.getByText('2 of 4')).toBeInTheDocument()
    expect(screen.queryByTestId('Today.Pulse.StackPicker')).not.toBeInTheDocument()
  })

  it('says a release with no story is empty', async () => {
    serve({ proof: aReleaseProof() })
    open()

    expect(await screen.findByText('No story in this release yet')).toBeInTheDocument()
  })

  it('reads no proof for a stack with no open release', async () => {
    const get = serve({ stacks: [aStack({ openRelease: null })] })
    open()

    expect(await screen.findByText('No open release')).toBeInTheDocument()
    expect(get.mock.calls.map(([path]) => path)).toEqual(['/projects/p1/stacks'])
  })
})
