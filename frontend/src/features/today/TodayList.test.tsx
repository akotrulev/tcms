/** Plan 051 FE1: one of Today's two lists, its four states and its count. */
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { useToday } from '../../api/queries'
import type { NeedsYouOwner, Today } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { aToday, aTodayItem } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { TodayList } from './TodayList'

const serve = (answer: Today | Error | Promise<never>) =>
  vi.spyOn(api, 'get').mockImplementation((async () => {
    const body = await answer
    if (body instanceof Error) throw body
    return body
  }) as never)

function List({ owner, showProject }: { owner: NeedsYouOwner; showProject: boolean }) {
  return <TodayList owner={owner} query={useToday(undefined)} showProject={showProject} />
}

function open(owner: NeedsYouOwner = 'YOU', showProject = true) {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <TooltipProvider>
        <List owner={owner} showProject={showProject} />
      </TooltipProvider>
    </TestProviders>,
  )
  return user
}

const items = (count: number) =>
  Array.from({ length: count }, (_, index) => aTodayItem({ kind: 'RETEST', issueKey: `PRJ-${index + 2}` }))

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('TodayList', () => {
  it('shows a skeleton, and no count, until it is answered', () => {
    serve(new Promise<never>(() => {}))
    open()

    expect(screen.getByTestId('Today.Yours.Content.Loading')).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent(/^Waiting on you$/)
  })

  it('fails with a retry that reads it again', async () => {
    drivingAFailedRead()
    const get = serve(new ApiError(500, 'Server Error'))
    const user = open('ANYONE')

    await user.click(await screen.findByTestId('Today.Open.Content.Retry'))

    expect(get.mock.calls.length).toBeGreaterThan(1)
  })

  it.each<[NeedsYouOwner, string]>([
    ['YOU', 'Nothing waits on you'],
    ['ANYONE', 'Nothing is open to anyone'],
  ])('says so when %s has nothing', async (owner, words) => {
    serve(aToday())
    open(owner)

    expect(await screen.findByText(words)).toBeInTheDocument()
  })

  it('counts every item but the next one, and says when it shows the first only', async () => {
    serve(aToday({ nextUp: aTodayItem(), yours: items(2), yoursTotal: 340 }))
    open()

    expect(await screen.findAllByTestId('Today.Row')).toHaveLength(2)
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent('Waiting on you339')
    expect(screen.getByTestId('Today.Yours.Capped')).toHaveTextContent('Showing the first 2 of 339.')
  })

  it('names each row’s project across projects, and not inside one', async () => {
    serve(aToday({ yours: items(1), yoursTotal: 1 }))
    open('YOU', false)

    expect(await screen.findByTestId('Today.Row')).not.toHaveTextContent(/PRJ(?!-)/)
    expect(screen.queryByTestId('Today.Yours.Capped')).not.toBeInTheDocument()
  })
})
