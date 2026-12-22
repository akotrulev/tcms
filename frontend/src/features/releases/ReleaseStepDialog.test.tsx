import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseContents, Stack } from '../../api/types'
import {
  aNeedLink,
  aReleaseContents,
  aReleaseIssue,
  aReleaseStepResult,
  aSmokeTest,
  aStack,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { ReleaseStepDialog } from './ReleaseStepDialog'
import type { ReleaseStep } from './releaseSteps'

/** Plan 043, S3 — the dialog's branches. The journeys are `TestingJourneys.test.tsx`'s. */

const AT = '2026-12-22T09:00:00Z'
const cut = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({
    status: 'CUT',
    version: '2.4.0',
    productionAt: AT,
    smokeTest: aSmokeTest(),
    ...overrides,
  })
const elsewhere = (stage: 'CUT' | 'PRODUCTION') =>
  aNeedLink({
    key: 'WEB-7',
    title: 'Refund page',
    stage,
    releaseId: 'rel2',
    stack: { id: 'st2', name: 'Frontend' },
    version: '3.1.0',
  })
const needing = (stage: 'CUT' | 'PRODUCTION') =>
  aReleaseIssue({ key: 'API-1', testState: 'PASSED', needs: [elsewhere(stage)] })

let contents: Record<string, ReleaseContents>
let stacks: Stack[]

function open(step: ReleaseStep) {
  const onClose = vi.fn()
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <ReleaseStepDialog projectId="p1" releaseId="rel1" step={step} onClose={onClose} opener={null} />
    </TestProviders>,
  )
  return { onClose, user: userEvent.setup() }
}

const confirm = () => screen.getByTestId('ReleaseStep.ConfirmButton')

beforeEach(() => {
  vi.restoreAllMocks()
  contents = { rel1: cut() }
  stacks = []
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/stacks') return stacks
    const id = /^\/releases\/(rel\d)\/contents$/.exec(path)?.[1]
    if (id && contents[id]) return contents[id]
    throw new ApiError(500, 'boom')
  }) as never)
})

describe('closing', () => {
  it('lists what stops it and keeps the confirm disabled', async () => {
    contents.rel1 = cut({ smokeTest: null })
    open('close')

    expect(await screen.findByTestId('ReleaseStep.Blockers')).toHaveTextContent(
      'No smoke test is recorded',
    )
    expect(confirm()).toBeDisabled()
  })

  it('names the next release, or says only that there is one when the stack is not read', async () => {
    contents.rel1 = cut({ issues: [aReleaseIssue({ key: 'API-1', testState: 'FAILED' })] })
    open('close')

    expect(await screen.findByTestId('ReleaseStep.UnpassedList')).toHaveTextContent(
      'moves to the next release',
    )
  })

  it('says so when every issue has passed', async () => {
    stacks = [aStack()]
    open('close')

    expect(await screen.findByTestId('ReleaseStep.UnpassedList')).toHaveTextContent(
      'Every issue has passed.',
    )
  })

  it('shows a release that cannot be read as failed, with nothing to confirm', async () => {
    drivingAFailedRead()
    contents = {}
    open('close')

    expect(await screen.findByTestId('ReleaseStep.Content.Error')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseStep.ConfirmButton')).not.toBeInTheDocument()
  })

  it('does not offer a release that is not ready to close', async () => {
    contents = {
      rel1: cut({ issues: [needing('PRODUCTION')] }),
      rel2: cut({ releaseId: 'rel2', smokeTest: null }),
    }
    open('close')

    expect(await screen.findByText('Frontend 3.1.0 is not ready to close.')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseStep.AlsoButton')).not.toBeInTheDocument()
  })

  it('shows a release that cannot be read, in the offer alone', async () => {
    drivingAFailedRead()
    contents = { rel1: cut({ issues: [needing('PRODUCTION')] }) }
    open('close')

    expect(await screen.findByTestId('ReleaseStep.Offered.Error')).toBeInTheDocument()
    expect(screen.getByTestId('ReleaseStep.NeedsList')).toHaveTextContent('WEB-7')
  })
})

describe('marking in production', () => {
  it('takes the other cut release with it, and sends both', async () => {
    contents = {
      rel1: cut({ productionAt: null, issues: [needing('CUT')] }),
      rel2: cut({
        releaseId: 'rel2',
        stackName: 'Frontend',
        version: '3.1.0',
        productionAt: null,
        issues: [aReleaseIssue({ key: 'WEB-7', testState: 'TO_TEST' })],
      }),
    }
    const put = vi.spyOn(api, 'put').mockResolvedValue(aReleaseStepResult() as never)
    const { user, onClose } = open('production')

    await user.click(
      await screen.findByRole('button', { name: 'Mark Frontend 3.1.0 in production too' }),
    )
    await waitFor(() => expect(confirm()).toBeEnabled())
    await user.click(confirm())

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(put.mock.calls[0]?.slice(0, 2)).toEqual([
      '/releases/rel1/production',
      { unpassedKeys: [], acknowledgedNeeds: [], also: [{ releaseId: 'rel2', unpassedKeys: ['WEB-7'] }] },
    ])
  })

  it('shows a refusal in the server’s words and stays open', async () => {
    drivingAFailedWrite()
    contents.rel1 = cut({ productionAt: null })
    vi.spyOn(api, 'put').mockRejectedValue(
      new ApiError(422, 'This release is already in production.'),
    )
    const { user, onClose } = open('production')

    await waitFor(() => expect(confirm()).toBeEnabled())
    await user.click(confirm())

    expect(await screen.findByTestId('ReleaseStep.Refusal')).toHaveTextContent(
      'This release is already in production.',
    )
    expect(onClose).not.toHaveBeenCalled()
  })

  it('closes without a write on Cancel', async () => {
    const { user, onClose } = open('production')

    await user.click(await screen.findByTestId('ReleaseStep.CancelButton'))

    expect(onClose).toHaveBeenCalled()
  })
})
