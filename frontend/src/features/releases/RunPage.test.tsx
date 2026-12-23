import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, ReleaseContents, RunAssumptionInput, RunbookRun } from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import {
  aCarriedCheck,
  aReleaseContents,
  aRunAssumption,
  aRunbookRun,
  aRunIssue,
  aRunResult,
  aUserRef,
  anAttachment,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { RunPage } from './RunPage'

/** Plan 045, S4 — the run page's states. The journeys are `RunbookJourneys.test.tsx`'s. */

interface World {
  run: RunbookRun
  status: ReleaseContents['status']
  keys: PermissionKey[]
}

let world: World

const MINE = anAttachment({
  id: 'att-mine',
  filename: 'mine.log',
  contentType: 'application/octet-stream',
  uploadedBy: aUserRef({ id: 'u1' }),
})
const THEIRS = anAttachment({
  id: 'att-theirs',
  filename: 'theirs.log',
  contentType: 'application/octet-stream',
  uploadedBy: aUserRef({ id: 'u2' }),
})

/** A finished run of Payments. */
const finished = (change: Partial<RunbookRun> = {}) =>
  aRunbookRun({ status: 'FINISHED', areaId: 'a-pay', finishedAt: '2026-12-22T09:47:00Z', ...change })

function read(path: string): unknown {
  if (path.startsWith('/me/permissions')) return heldPermissions(world.keys, {}, 'p1')
  if (path === '/releases/rel1/runbook-runs/rr1') return world.run
  if (path === '/releases/rel1/contents') {
    return aReleaseContents({ status: world.status, areas: [{ id: 'a-pay', name: 'Payments' }] })
  }
  throw new Error(`unmocked read: ${path}`)
}

function serve(change: Partial<World> = {}) {
  world = { run: finished(), status: 'CUT', keys: MEMBER_KEYS, ...change }
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    get: vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    del: vi.spyOn(api, 'del').mockImplementation(refuse as never),
  }
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open() {
  const user = userEvent.setup({ advanceTimers: (ms) => vi.isFakeTimers() && vi.advanceTimersByTime(ms) })
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders
            client={createTestQueryClient()}
            route="/projects/p1/releases/rel1/runs/rr1"
            userId="u1"
          >
            <Routes>
              <Route path="/projects/:projectId/releases/:releaseId/runs/:runId" element={<RunPage />} />
            </Routes>
          </TestProviders>
        </TooltipProvider>
      </SessionRecoveryContext.Provider>
    </AnnouncerProvider>,
  )
  return user
}

const facts = () => screen.findByTestId('Run.Facts')

beforeEach(() => vi.restoreAllMocks())
afterEach(() => vi.useRealTimers())

describe('the state of a run', () => {
  it('says a running run is refreshed and reads it again after ten seconds', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const { get } = serve({ run: finished({ status: 'RUNNING', finishedAt: null }) })
    open()
    await facts()
    const reads = () => get.mock.calls.filter(([path]) => path === '/releases/rel1/runbook-runs/rr1').length

    expect(screen.getByTestId('Run.RunningBanner')).toBeInTheDocument()
    expect(screen.getByText('Outcomes are worked out when the run finishes.')).toBeInTheDocument()
    expect(screen.getByText('No result yet.')).toBeInTheDocument()
    expect(screen.getByText('Not finished')).toBeInTheDocument()
    world.run = finished({ status: 'FINISHED' })
    await act(() => vi.advanceTimersByTimeAsync(10_000))

    await waitFor(() => expect(screen.queryByTestId('Run.RunningBanner')).not.toBeInTheDocument())
    expect(reads()).toBe(2)
    await act(() => vi.advanceTimersByTimeAsync(20_000))
    expect(reads()).toBe(2)
  })

  it('says why an abandoned run has no outcome', async () => {
    serve({ run: finished({ status: 'ABANDONED', finishedAt: null }) })
    open()
    await facts()

    expect(screen.getByTestId('Run.AbandonedBanner')).toBeInTheDocument()
    expect(screen.getByText('An abandoned run reports no outcome.')).toBeInTheDocument()
  })

  it('names “No area”, an unnamed assistant and what was not reported', async () => {
    serve({ run: finished({ areaId: null, assistant: null }) })
    open()
    await facts()

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Run 1: No area')
    expect(screen.getByText('Not named')).toBeInTheDocument()
    expect(screen.getByText('The run reported on no issue.')).toBeInTheDocument()
    expect(screen.getByText('The run assumed nothing.')).toBeInTheDocument()
    expect(screen.getByText('None reported.')).toBeInTheDocument()
    expect(screen.getByText('Nothing reported.')).toBeInTheDocument()
  })

  it('offers a retry when the run cannot be read', async () => {
    drivingAFailedRead()
    const { get } = serve()
    get.mockImplementation((async (path: string) => {
      if (path === '/releases/rel1/runbook-runs/rr1') throw new ApiError(500, 'Down')
      return read(path)
    }) as never)
    const user = open()
    const retry = await screen.findByTestId('Run.Content.Retry')
    get.mockImplementation((async (path: string) => read(path)) as never)

    await user.click(retry)

    expect(await facts()).toHaveTextContent('Payments')
  })
})

describe('what became of each issue', () => {
  it.each([
    [{ recorded: true }, 'Recorded'],
    [{ recorded: false }, 'No new verdict'],
    [{ recorded: false, waiting: 'PERSON_VERDICT' as const }, 'Waiting for your check:'],
    [{ recorded: false, waiting: 'FAILED' as const, resolved: true }, 'answered since'],
  ])('reads %o as “%s”', async (issue, words) => {
    serve({ run: finished({ issues: [aRunIssue(issue)] }) })
    open()

    expect(await screen.findByTestId('Run.Issues')).toHaveTextContent(words)
  })
})

describe('a result’s files', () => {
  const run = () =>
    finished({
      results: [aRunResult({ attachments: [MINE, THEIRS], carries: [aCarriedCheck({ checkId: null, checkText: null })] })],
    })

  it('offers Remove for the caller’s own file and removes it from the run', async () => {
    const { del } = serve({ run: run() })
    del.mockImplementation((async () => {
      world.run = finished({ results: [aRunResult({ attachments: [THEIRS] })] })
    }) as never)
    const user = open()
    await user.click(await screen.findByRole('button', { name: 'Remove mine.log' }))
    expect(screen.queryByRole('button', { name: 'Remove theirs.log' })).not.toBeInTheDocument()

    await user.click(screen.getByTestId('Run.RemoveFileButton.Confirm'))

    await waitFor(() => expect(screen.queryByText('mine.log')).not.toBeInTheDocument())
    expect(del.mock.calls[0][0]).toBe('/releases/rel1/runbook-runs/rr1/attachments/att-mine')
    expect(screen.getByTestId('Run.Results')).toHaveTextContent('theirs.log')
  })

  it('says a test carries an issue as a whole', async () => {
    serve({ run: run() })
    open()

    expect(await screen.findByTestId('Run.Results')).toHaveTextContent('the issue as a whole')
  })
})

describe('assumptions', () => {
  const run = () => finished({ assumptions: [aRunAssumption()] })

  it('leaves a closed release’s run read only', async () => {
    serve({
      status: 'CLOSED',
      run: finished({
        results: [aRunResult({ attachments: [MINE] })],
        assumptions: [aRunAssumption()],
      }),
    })
    open()
    await facts()

    expect(screen.getByTestId('Run.ClosedBanner')).toBeInTheDocument()
    expect(screen.getByTestId('Run.Assumptions')).toHaveTextContent('Unconfirmed')
    expect(screen.queryByTestId('Run.ConfirmButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Run.CorrectButton')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Remove/ })).not.toBeInTheDocument()
  })

  it('shows a refused confirmation beside the assumption', async () => {
    drivingAFailedWrite()
    const { put } = serve({ run: run() })
    put.mockRejectedValue(new ApiError(422, 'The release is closed.'))
    const user = open()

    await user.click(await screen.findByTestId('Run.ConfirmButton'))

    expect(await screen.findByRole('alert')).toHaveTextContent('The release is closed.')
  })

  it('keeps the reader on the assumption they confirmed', async () => {
    const { put } = serve({ run: run() })
    put.mockImplementation((async () => {
      const saved = aRunAssumption({
        confirmedBy: aUserRef({ displayName: 'Nora' }),
        confirmedAt: '2026-12-23T10:00:00Z',
      })
      world.run = finished({ assumptions: [saved] })
      return saved
    }) as never)
    const user = open()

    await user.click(await screen.findByTestId('Run.ConfirmButton'))

    await waitFor(() => expect(screen.queryByTestId('Run.ConfirmButton')).not.toBeInTheDocument())
    expect(within(screen.getByTestId('Run.Assumptions')).getByRole('listitem')).toHaveFocus()
  })

  it('saves no empty ruling, and Cancel gives the focus back to Correct', async () => {
    const { put } = serve({ run: run() })
    const user = open()
    await user.click(await screen.findByTestId('Run.CorrectButton'))

    await user.type(screen.getByRole('textbox'), '   ')
    expect(screen.getByTestId('Run.SaveRulingButton')).toBeDisabled()
    await user.click(screen.getByTestId('Run.CancelRulingButton'))

    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
    expect(screen.getByTestId('Run.CorrectButton')).toHaveFocus()
    expect(put).not.toHaveBeenCalled()
  })

  it('starts a second correction from the ruling that stands, and offers no Confirm', async () => {
    const { put } = serve({
      run: finished({
        assumptions: [
          aRunAssumption({
            confirmedBy: aUserRef({ displayName: 'Milo' }),
            confirmedAt: '2026-12-22T10:00:00Z',
            correction: 'Ten days.',
          }),
        ],
      }),
    })
    put.mockImplementation((async (_path: string, body: RunAssumptionInput) =>
      aRunAssumption({
        confirmedBy: aUserRef({ displayName: 'Nora' }),
        confirmedAt: '2026-12-23T10:00:00Z',
        correction: body.correction ?? null,
      })) as never)
    const user = open()
    const list = await screen.findByTestId('Run.Assumptions')
    expect(list).toHaveTextContent('Corrected by Milo')
    expect(screen.queryByTestId('Run.ConfirmButton')).not.toBeInTheDocument()

    await user.click(screen.getByTestId('Run.CorrectButton'))
    expect(screen.getByRole('textbox')).toHaveValue('Ten days.')
    await user.click(within(list).getByTestId('Run.SaveRulingButton'))

    await waitFor(() => expect(screen.queryByRole('textbox')).not.toBeInTheDocument())
    expect(put.mock.calls[0][1]).toEqual({ correction: 'Ten days.' })
    await waitFor(() => expect(screen.getByTestId('Run.CorrectButton')).toHaveFocus())
  })
})
