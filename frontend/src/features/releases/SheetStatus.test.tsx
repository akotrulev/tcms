import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ComponentProps } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { AiJob } from '../../api/types'
import { anAiJob } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { AreaSheet } from './SheetStatus'

/** Plan 044, S1 — one part's sheet controls. The journeys are `PackJourneys.test.tsx`'s. */

const job = (overrides: Partial<AiJob> = {}) =>
  anAiJob({ kind: 'pack.write', subjectId: 'rel1', subjectKey: 'a-pay:1', ...overrides })

function show(overrides: Partial<ComponentProps<typeof AreaSheet>> = {}) {
  const onWrite = vi.fn()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <AreaSheet
        projectId="p1"
        releaseId="rel1"
        areaId="a-pay"
        part={1}
        label="Payments"
        written={0}
        total={2}
        closed={false}
        ai
        jobs={[]}
        asking={false}
        onWrite={onWrite}
        {...overrides}
      />
    </TestProviders>,
  )
  return { onWrite, user: userEvent.setup() }
}

const status = () => screen.getByTestId('ReleaseContents.SheetStatus')
const writeButton = () => screen.queryByTestId('ReleaseContents.WriteSheetButton')

beforeEach(() => vi.restoreAllMocks())

describe('the state of a sheet', () => {
  it.each([
    ['nothing written and no job', { written: 0, jobs: [] }, 'Not written'],
    ['some entries written', { written: 1, jobs: [] }, 'Written 1 of 2'],
    ['a queued job', { jobs: [job({ state: 'QUEUED', waitingReason: null })] }, 'Writing…'],
    ['a running job', { jobs: [job({ state: 'RUNNING', waitingReason: null })] }, 'Writing…'],
    [
      'a waiting job',
      { jobs: [job({ state: 'WAITING', waitingReason: 'NEEDS_A_PERSON' })] },
      'Waiting: It needs a person to run it',
    ],
    ['a failed job', { jobs: [job({ state: 'FAILED', waitingReason: null })] }, 'Failed'],
    [
      'a failure older than a later run',
      {
        written: 2,
        jobs: [
          job({ id: 'new', state: 'DONE', waitingReason: null }),
          job({ id: 'old', state: 'FAILED', waitingReason: null }),
        ],
      },
      'Written 2 of 2',
    ],
    ['only another part’s job', { jobs: [job({ subjectKey: 'a-pay:2' })] }, 'Not written'],
  ])('reads %s', (_, props, text) => {
    show(props)

    expect(status()).toHaveTextContent(text)
  })

  it('retries the job that failed', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(job({ id: 'aj9' }) as never)
    const { user } = show({ jobs: [job({ id: 'aj9', state: 'FAILED', waitingReason: null })] })

    await user.click(screen.getByRole('button', { name: 'Retry writing Payments' }))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith('/projects/p1/ai-jobs/aj9/retry', undefined, expect.anything()),
    )
  })
})

describe('Write', () => {
  it('asks for this part where entries are missing', async () => {
    const { user, onWrite } = show({ written: 1 })

    await user.click(screen.getByRole('button', { name: 'Write what to check: Payments' }))

    expect(onWrite).toHaveBeenCalledWith({ areaId: 'a-pay', part: 1 })
  })

  it('is offered for a part that waits to be redrafted', () => {
    show({ written: 2, jobs: [job({ state: 'WAITING' })] })

    expect(writeButton()).toBeInTheDocument()
  })

  it.each([
    ['every entry is written', { written: 2 }],
    ['the writing failed', { jobs: [job({ state: 'FAILED', waitingReason: null })] }],
  ])('is not offered when %s', (_, props) => {
    show(props)

    expect(writeButton()).not.toBeInTheDocument()
  })

  it.each([
    ['the part is being written', { jobs: [job({ state: 'RUNNING', waitingReason: null })] }],
    ['a request is on its way', { asking: true }],
  ])('does nothing while %s', async (_, props) => {
    const { user, onWrite } = show(props)

    await user.click(screen.getByTestId('ReleaseContents.WriteSheetButton'))

    expect(writeButton()).toHaveAttribute('aria-disabled', 'true')
    expect(onWrite).not.toHaveBeenCalled()
  })
})

describe('what a part offers', () => {
  it('links What to check to the part’s pack', () => {
    show({ areaId: null, part: 2 })

    expect(screen.getByTestId('ReleaseContents.OpenSheetButton')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/pack?area=none&part=2',
    )
  })

  it('shows no state and no Write with AI off, and keeps Copy prompt', () => {
    show({ ai: false })

    expect(screen.queryByTestId('ReleaseContents.SheetStatus')).not.toBeInTheDocument()
    expect(writeButton()).not.toBeInTheDocument()
    expect(screen.getByTestId('ReleaseContents.CopyPromptButton')).toBeInTheDocument()
  })

  it('offers What to check only on a closed release', () => {
    show({ closed: true })

    expect(screen.getByTestId('ReleaseContents.OpenSheetButton')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.SheetStatus')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.CopyPromptButton')).not.toBeInTheDocument()
    expect(writeButton()).not.toBeInTheDocument()
  })
})
