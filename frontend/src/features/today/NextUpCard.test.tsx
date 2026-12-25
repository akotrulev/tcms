/** Plan 051 FE1: the next-up card's four states and its two buttons. */
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { useToday } from '../../api/queries'
import type { Today } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { aToday, aTodayItem } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { NextUpCard } from './NextUpCard'

const serve = (answer: Today | Error | Promise<never>) =>
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS)
    const body = await answer
    if (body instanceof Error) throw body
    return body
  }) as never)

function Card({ showProject }: { showProject: boolean }) {
  return <NextUpCard query={useToday(undefined)} showProject={showProject} />
}

function open(showProject = true) {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <TooltipProvider>
        <Card showProject={showProject} />
      </TooltipProvider>
    </TestProviders>,
  )
  return user
}

const next = (overrides: Parameters<typeof aTodayItem>[0]) =>
  aToday({ nextUp: aTodayItem(overrides), yoursTotal: 1 })

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('NextUpCard', () => {
  it('shows a skeleton until it is answered', () => {
    serve(new Promise<never>(() => {}))
    open()

    expect(screen.getByTestId('Today.NextUp.Content.Loading')).toBeInTheDocument()
  })

  it('fails with a retry that reads it again', async () => {
    drivingAFailedRead()
    const get = serve(new ApiError(500, 'Server Error'))
    const user = open()

    await user.click(await screen.findByTestId('Today.NextUp.Content.Retry'))

    expect(get.mock.calls.length).toBeGreaterThan(1)
  })

  it('says nothing is next', async () => {
    serve(aToday())
    open()

    expect(await screen.findByText('Nothing is next')).toBeInTheDocument()
    expect(screen.queryByTestId('Today.NextUp.Action')).not.toBeInTheDocument()
  })

  it('names the project across projects, and not inside one', async () => {
    serve(next({ projectKey: 'PRJ' }))
    open(false)

    const card = await screen.findByRole('heading', { level: 2 })

    expect(card).toHaveTextContent('PRJ-1')
    expect(screen.getByTestId('Today.NextUp')).not.toHaveTextContent(/PRJ(?!-)/)
  })

  it('has no second button where the main one already goes to the story', async () => {
    serve(next({ kind: 'VERDICT_FAILED' }))
    open()

    expect(await screen.findByTestId('Today.NextUp.Action')).toHaveAttribute('href', '/issues/PRJ-1')
    expect(screen.queryByTestId('Today.NextUp.Open')).not.toBeInTheDocument()
  })

  it('opens the story as a second button where the main one goes elsewhere', async () => {
    serve(next({ kind: 'RETEST' }))
    open()

    expect(await screen.findByTestId('Today.NextUp.Open')).toHaveAttribute('href', '/issues/PRJ-1')
  })

  it('names a subject that is no issue by its title, with no second button', async () => {
    serve(next({ kind: 'CASE_PROPOSAL', issueKey: null, title: 'Test case proposals' }))
    open()

    expect(await screen.findByRole('heading', { level: 2 })).toHaveTextContent('Test case proposals')
    expect(screen.queryByTestId('Today.NextUp.Open')).not.toBeInTheDocument()
  })
})
