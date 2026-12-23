import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { keys } from '../../api/queries/keys'
import type { Issue, PermissionKey } from '../../api/types'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions, MEMBER_KEYS } from '../../test/permissions'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import {
  anAssistStatus,
  aProjectWorkflow,
  aStack,
  aStatusRef,
  anIssue,
  anIssueType,
  projectSettings,
  aTimeRollup,
  aRefinement,
} from '../../test/fixtures'
import { IssueDetailPage } from './IssueDetailPage'

/**
 * The Stack and Release fields on an issue (plan 036, J2's issue half).
 *
 * The release is never picked by name: it is the stack's open release, and the field is the
 * issue's standing against it — Targeting, In the release — with the action that switches. The
 * issue the server returns after each write is what the screen redraws from, so the doubles answer
 * from one mutable issue the way the server would.
 */

const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })
const EPIC = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC', countsTowardCompletion: false })
const BACKEND = { id: 'st1', name: 'Backend' }
const OPEN = { id: 'rel25', version: '2.5.0', targetDate: null, status: 'OPEN' as const }

let current: Issue

function mockReads(permissions: PermissionKey[] = MEMBER_KEYS, stacks = [backendStack()]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    if (/^\/projects\/[^/]+\/workflow$/.test(path)) {
      return aProjectWorkflow({ statuses: [aStatusRef()], types: [STORY, EPIC] })
    }
    if (/^\/projects\/[^/]+\/settings$/.test(path)) return projectSettings({ projectId: 'p1' })
    if (/^\/projects\/[^/]+\/stacks(\?.*)?$/.test(path)) return stacks
    if (/^\/projects\/[^/]+\/classification$/.test(path)) return []
    if (/^\/time\/rollup\//.test(path)) return aTimeRollup()
    if (/^\/issues\/[^/]+\/(comments|test-cases|doc-links|case-suggestions)$/.test(path)) return []
    if (/^\/projects\/[^/]+\/ai-proposals\?/.test(path)) return { items: [], page: 0, size: 20, total: 0 }
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (/^\/issues\/[^/]+\/refinement$/.test(path)) return aRefinement()
    if (/^\/issues\/[^/]+$/.test(path)) return current
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function backendStack() {
  return aStack({ id: 'st1', name: 'Backend', openRelease: OPEN })
}

function renderPage(client = createTestQueryClient()) {
  return render(
    <TestProviders client={client} route="/issues/ACME-101">
      <Routes>
        <Route path="/issues/:key" element={<IssueDetailPage />} />
      </Routes>
    </TestProviders>,
  )
}

beforeEach(() => {
  vi.restoreAllMocks()
  current = anIssue({ key: 'ACME-101', type: STORY })
})

describe('Moving in and out refreshes the board (037, AC10, TP-095)', () => {
  it.each([
    ['Issue.Release.MoveIn', 'include', 'TARGETING'],
    ['Issue.Release.MoveOut', 'exclude', 'IN'],
  ] as const)('%s invalidates every board’s cards', async (testId, verb, from) => {
    current = anIssue({
      key: 'ACME-101',
      type: STORY,
      stackId: 'st1',
      stack: BACKEND,
      release: OPEN,
      releaseState: from,
    })
    mockReads()
    vi.spyOn(api, 'post').mockImplementation((async () => current) as never)
    const client = createTestQueryClient()
    const boardKey = keys.boardCards('b1', {})
    client.setQueryData(boardKey, { lanes: [] })
    const user = userEvent.setup()
    renderPage(client)

    expect(client.getQueryState(boardKey)?.isInvalidated).toBe(false)
    await waitFor(() => expect(screen.getByTestId(testId)).toBeEnabled())
    await user.click(screen.getByTestId(testId))

    await waitFor(() => expect(client.getQueryState(boardKey)?.isInvalidated).toBe(true))
    expect(api.post).toHaveBeenCalledWith(`/issues/ACME-101/release/${verb}`, {}, expect.anything())
  })
})

describe('J2 — plan and land an issue', () => {
  it('tags a stack, targets its open release, moves in and moves out', async () => {
    mockReads()
    const patch = vi.spyOn(api, 'patch').mockImplementation((async (_path: string, body: object) => {
      if ('stackId' in body) current = { ...current, stackId: 'st1', stack: BACKEND }
      if ('release' in body && body.release === 'TARGET') {
        current = { ...current, release: OPEN, releaseState: 'TARGETING' }
      }
      return current
    }) as never)
    const post = vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
      current = { ...current, releaseState: path.endsWith('/include') ? 'IN' : 'TARGETING' }
      return current
    }) as never)
    const user = userEvent.setup()
    renderPage()

    expect(await screen.findByTestId('Issue.Release.NeedsStack')).toBeInTheDocument()
    await screen.findByRole('option', { name: 'Backend' })
    await user.selectOptions(screen.getByTestId('Issue.Stack.Select'), 'st1')
    expect(patch).toHaveBeenCalledWith('/issues/ACME-101', { stackId: 'st1' }, expect.anything())

    await user.click(await screen.findByRole('button', { name: 'Target Backend 2.5.0' }))
    expect(patch).toHaveBeenCalledWith('/issues/ACME-101', { release: 'TARGET' }, expect.anything())
    expect(await screen.findByTestId('Issue.Release.State')).toHaveTextContent('Targeting')
    expect(screen.getByTestId('Issue.Release.Link')).toHaveTextContent('Backend 2.5.0')

    await user.click(screen.getByTestId('Issue.Release.MoveIn'))
    expect(post).toHaveBeenCalledWith('/issues/ACME-101/release/include', {}, expect.anything())
    await waitFor(() =>
      expect(screen.getByTestId('Issue.Release.State')).toHaveTextContent('In the release'),
    )

    await user.click(screen.getByTestId('Issue.Release.MoveOut'))
    expect(post).toHaveBeenCalledWith('/issues/ACME-101/release/exclude', {}, expect.anything())
    await waitFor(() => expect(screen.getByTestId('Issue.Release.State')).toHaveTextContent('Targeting'))
  })

  it('takes an issue out of its release without touching its stack', async () => {
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st1', stack: BACKEND, release: OPEN, releaseState: 'TARGETING' })
    mockReads()
    const patch = vi.spyOn(api, 'patch').mockImplementation((async () => {
      current = { ...current, release: null, releaseState: null }
      return current
    }) as never)
    const user = userEvent.setup()
    renderPage()

    // Re-queried: the denied branch wraps the control, so the element is replaced once allowed.
    await waitFor(() => expect(screen.getByTestId('Issue.Release.Remove')).toBeEnabled())
    await user.click(screen.getByTestId('Issue.Release.Remove'))

    expect(patch).toHaveBeenCalledWith('/issues/ACME-101', { release: 'NONE' }, expect.anything())
    expect(await screen.findByTestId('Issue.Release.None')).toBeInTheDocument()
  })

  it('clears the stack with its "none" option', async () => {
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st1', stack: BACKEND })
    mockReads()
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(anIssue({ key: 'ACME-101', type: STORY }) as never)
    const user = userEvent.setup()
    renderPage()

    await screen.findByRole('option', { name: 'Backend' })
    await user.selectOptions(screen.getByTestId('Issue.Stack.Select'), '')

    expect(patch).toHaveBeenCalledWith('/issues/ACME-101', { stackId: null }, expect.anything())
  })

  it('shows the server’s sentence when the release refuses the move', async () => {
    drivingAFailedWrite()
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st1', stack: BACKEND, release: OPEN, releaseState: 'TARGETING' })
    mockReads()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(422, 'Backend 2.5.0 was cut a moment ago.', null, null, null, null, null, null, null, 'release-frozen'),
    )
    const user = userEvent.setup()
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Issue.Release.MoveIn')).toBeEnabled())
    await user.click(screen.getByTestId('Issue.Release.MoveIn'))

    expect(await screen.findByText('Backend 2.5.0 was cut a moment ago.')).toBeInTheDocument()
  })

  it('shows the same sentence when the stack change is refused', async () => {
    drivingAFailedWrite()
    mockReads()
    vi.spyOn(api, 'patch').mockRejectedValue(
      new ApiError(422, 'Backend is archived.', null, null, null, null, null, null, null, 'stack-archived'),
    )
    const user = userEvent.setup()
    renderPage()

    await screen.findByRole('option', { name: 'Backend' })
    await user.selectOptions(screen.getByTestId('Issue.Stack.Select'), 'st1')

    expect(await screen.findByText('Backend is archived.')).toBeInTheDocument()
  })
})

describe('what the fields look like in other states', () => {
  it('shows no Stack or Release for an epic, by its level', async () => {
    current = anIssue({ key: 'ACME-101', type: EPIC })
    mockReads()
    renderPage()

    await screen.findByTestId('Issue.Details')
    expect(screen.queryByTestId('Issue.Planning')).toBeNull()
    expect(screen.queryByTestId('Issue.Stack.Select')).toBeNull()
  })

  it('shows the release read-only once it is cut, with its state', async () => {
    current = anIssue({
      key: 'ACME-101',
      type: STORY,
      stackId: 'st1',
      stack: BACKEND,
      release: { ...OPEN, version: '2.4.0', status: 'CUT' },
      releaseState: 'IN',
    })
    mockReads()
    renderPage()

    expect(await screen.findByTestId('Issue.Release.Frozen')).toHaveTextContent('Backend 2.4.0')
    expect(screen.getByTestId('Issue.Release.Frozen')).toHaveTextContent('Cut')
    expect(screen.getByTestId('Issue.Stack.Frozen')).toHaveTextContent('Backend')
    expect(screen.queryByTestId('Issue.Stack.Select')).toBeNull()
    expect(screen.queryByTestId('Issue.Release.MoveOut')).toBeNull()
  })

  it('disables both fields for a caller without issue:write, with a reason', async () => {
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st1', stack: BACKEND, release: OPEN, releaseState: 'TARGETING' })
    mockReads(['project:read'])
    renderPage()

    const select = await screen.findByTestId('Issue.Stack.Select')
    await waitFor(() => expect(select).toBeDisabled())
    expect(screen.getByTestId('Issue.Release.MoveIn')).toBeDisabled()
  })

  it('keeps an archived current stack visible and unselectable', async () => {
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st9', stack: { id: 'st9', name: 'Mobile' } })
    mockReads()
    renderPage()

    const option = await screen.findByRole('option', { name: 'Mobile (archived)' })
    expect(option).toBeDisabled()
    expect(screen.getByTestId('Issue.Stack.Select')).toHaveValue('st9')
  })

  it('offers no target when the stack has no open release', async () => {
    current = anIssue({ key: 'ACME-101', type: STORY, stackId: 'st1', stack: BACKEND })
    mockReads(MEMBER_KEYS, [aStack({ id: 'st1', name: 'Backend', openRelease: null })])
    renderPage()

    const target = await screen.findByTestId('Issue.Release.Target')
    await waitFor(() => expect(target).toHaveTextContent('No open release'))
    expect(target).toBeDisabled()
  })
})
