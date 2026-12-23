/** Plan 049 FE2 (TP-103): Home's AI share region. */
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { useAiShare } from '../../api/queries'
import type { AiShare } from '../../api/types'
import { aBaseline, aChangeCounts, aProjectAiShare, aShareWeek, anAiShare } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { AiShareRegion } from './AiShareRegion'

const serve = (answer: AiShare | Error) =>
  vi.spyOn(api, 'get').mockImplementation((async () => {
    if (answer instanceof Error) throw answer
    return answer
  }) as never)

function Region() {
  return <AiShareRegion query={useAiShare(undefined)} noProject={false} />
}

function open() {
  const user = userEvent.setup()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <Region />
    </TestProviders>,
  )
  return user
}

const MIXED = aChangeCounts({ ai: 1, people: 2, automatic: 1, percent: 25 })

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('AiShareRegion', () => {
  it('says there were no changes, and never 0%, where there is no figure', async () => {
    serve(anAiShare({ projects: [aProjectAiShare()] }))
    open()

    const project = await screen.findByTestId('Home.AiShare.Project')

    expect(project).toHaveTextContent('No changes')
    expect(screen.getByTestId('Home.AiShare')).toHaveTextContent('No changes in the last 30 days.')
    expect(screen.getByTestId('Home.AiShare')).not.toHaveTextContent('%')
  })

  it('says a week’s share and counts in text', async () => {
    serve(
      anAiShare({
        last30Days: MIXED,
        weeks: [aShareWeek({ weekStart: '2027-01-11' }), aShareWeek({ weekStart: '2027-01-18', counts: MIXED })],
        projects: [aProjectAiShare({ last30Days: MIXED })],
      }),
    )
    open()

    const [quiet, busy] = await screen.findAllByTestId('Home.AiShare.Week')

    expect(quiet).toHaveTextContent('2027-01-11 No changes')
    expect(busy).toHaveTextContent('2027-01-18 25% AI 1 · People 2 · Automatic 1')
  })

  it.each([
    ['measuring', aBaseline({ day: 8 }), 'measuring, day 8 of 30'],
    ['measured', aBaseline({ day: null, counts: MIXED }), 'Baseline 25%'],
    ['measured with no change', aBaseline({ day: null, counts: aChangeCounts() }), 'Baseline: no changes'],
  ])('says the baseline of a project that is %s', async (_, baseline, words) => {
    serve(anAiShare({ projects: [aProjectAiShare({ baseline })] }))
    open()

    expect(await screen.findByTestId('Home.AiShare.Project')).toHaveTextContent(words)
  })

  it('says there is nothing to measure with no project row', async () => {
    serve(anAiShare())
    open()

    expect(await screen.findByText('No project to measure')).toBeInTheDocument()
  })

  it('fails with a retry that reads it again', async () => {
    drivingAFailedRead()
    const get = serve(new ApiError(500, 'Server Error'))
    const user = open()

    await user.click(await screen.findByTestId('Home.AiShare.Content.Retry'))

    expect(get.mock.calls.length).toBeGreaterThan(1)
  })
})
