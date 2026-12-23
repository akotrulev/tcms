import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseIssue, RunbookRun, TestVerdict } from '../../api/types'
import {
  anAssistStatus,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aTestVerdict,
  aTestVerdictSummary,
  aUserRef,
  anAttachment,
  aCarriedCheck,
  aRunIssue,
  aRunMark,
  aRunRef,
  aRunResult,
  aRunbookRun,
  anIssueType,
} from '../../test/fixtures'
import { aFile, holdUploads, pasteFiles } from '../../test/files'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { VerdictDrawer, type VerdictDrawerProps } from './VerdictDrawer'

/** Plan 043, S2 — the drawer's branches. The journeys are `TestingJourneys.test.tsx`'s. */

const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const PASSED = aTestVerdictSummary({ id: 'ck1', result: 'PASS', recordedBy: MILO })
const ISSUE = aReleaseIssue({ key: 'SHP-1', title: 'Saved card' })

let history: TestVerdict[]
let runs: Record<string, RunbookRun>

function open(props: Partial<VerdictDrawerProps> = {}) {
  const all: VerdictDrawerProps = {
    projectId: 'p1',
    releaseId: 'rel1',
    release: aReleaseContents({ status: 'CUT' }),
    issue: ISSUE,
    saving: false,
    onRecord: vi.fn().mockResolvedValue(undefined),
    onClear: vi.fn().mockResolvedValue(undefined),
    onClose: vi.fn(),
    opener: null,
    ...props,
  }
  const client = createTestQueryClient()
  const drawer = (issue: ReleaseIssue) => (
    <TestProviders client={client} userId={MILO.id}>
      <VerdictDrawer {...all} issue={issue} />
    </TestProviders>
  )
  const view = render(drawer(all.issue))
  return {
    ...all,
    user: userEvent.setup(),
    /** The row as a refetch under the drawer now reads it. */
    reread: (issue: ReleaseIssue) => view.rerender(drawer(issue)),
  }
}

const radio = (name: string) => screen.getByRole('radio', { name })
const note = () => screen.getByRole('textbox', { name: 'Note' })
const save = () => screen.getByRole('button', { name: 'Save' })
const clear = () => screen.getByRole('button', { name: 'Clear' })

beforeEach(() => {
  vi.restoreAllMocks()
  history = []
  runs = {}
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
    if (path === '/releases/rel1/issues/SHP-1/verdicts') return history
    if (path === '/releases/rel1/issues/SHP-1/cases') return aReleaseIssueCases()
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    const run = runs[/^\/releases\/rel1\/runbook-runs\/(rr\d)$/.exec(path)?.[1] ?? '']
    if (run) return run
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

describe('what Save waits for', () => {
  it('asks for a result, then the surface, then nothing more for a pass', async () => {
    const { user, onRecord, onClose } = open()
    expect(save()).toBeDisabled()
    expect(screen.getByText('Choose a result.')).toBeInTheDocument()

    await user.click(radio('Passed'))
    expect(screen.getByText('Choose Screen checked, API only or Evidence only.')).toBeInTheDocument()
    await user.click(radio('API only'))
    await user.click(save())

    expect(onRecord).toHaveBeenCalledWith({
      result: 'PASS',
      checked: 'API_ONLY',
      note: null,
      replaces: null,
    })
    expect(onClose).toHaveBeenCalled()
  })

  it('asks a failed verdict to say why', async () => {
    const { user } = open()

    await user.click(radio('Failed'))
    await user.click(radio('Screen checked'))

    expect(screen.getByText('Say why in the note.')).toBeInTheDocument()
    expect(save()).toBeDisabled()
  })

  it('takes no surface for Not tested, and sends none', async () => {
    const { user, onRecord } = open()
    await user.click(radio('Screen checked'))
    await user.click(radio('Not tested'))

    expect(radio('Screen checked')).toBeDisabled()
    expect(radio('Screen checked')).not.toBeChecked()
    await user.type(note(), 'No device')
    await user.click(save())

    expect(onRecord).toHaveBeenCalledWith(
      expect.objectContaining({ result: 'NOT_TESTED', checked: null, note: 'No device' }),
    )
  })

  it('refuses a note past 20,000 characters', async () => {
    const { user } = open()
    await user.click(radio('Not tested'))
    await user.click(note())
    await user.paste('x'.repeat(20_001))

    expect(screen.getByText('The note is over 20,000 characters.')).toBeInTheDocument()
    expect(save()).toBeDisabled()
  })

  it('waits for a file that is still uploading', async () => {
    const uploads = holdUploads()
    const { user } = open()
    await user.click(radio('Passed'))
    await user.click(radio('API only'))

    await pasteFiles(note(), [aFile('shot.png')])

    expect(uploads).toHaveLength(1)
    expect(screen.getByText('Waiting for the files.')).toBeInTheDocument()
    expect(save()).toBeDisabled()
  })

  it('reads Saving… and holds both writes while one is on its way', () => {
    open({ saving: true, issue: aReleaseIssue({ key: 'SHP-1', verdict: PASSED }) })

    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
    expect(clear()).toBeDisabled()
  })
})

describe('refusals', () => {
  it('keeps what was typed and shows the server’s sentence', async () => {
    const onRecord = vi.fn().mockRejectedValue(new ApiError(422, 'The release is closed.'))
    const { user, onClose } = open({ onRecord })
    await user.click(radio('Failed'))
    await user.click(radio('Screen checked'))
    await user.type(note(), 'Crashes')

    await user.click(save())

    expect(await screen.findByText('The release is closed.')).toBeInTheDocument()
    expect(note()).toHaveValue('Crashes')
    expect(onClose).not.toHaveBeenCalled()
  })

  it.each([
    ['theirs', PASSED, /Milo recorded Passed while you were here/, 'ck1'],
    ['that it is gone', null, /The verdict changed while you were here/, null],
  ])('shows %s after check-changed, and replaces that one next', async (_what, verdict, said, id) => {
    const onRecord = vi.fn().mockResolvedValue(undefined)
    onRecord.mockRejectedValueOnce(
      new ApiError(409, 'Changed', null, null, null, null, null, null, null, 'check-changed'),
    )
    const { user, reread } = open({ onRecord })
    await user.click(radio('Passed'))
    await user.click(radio('API only'))
    reread(aReleaseIssue({ key: 'SHP-1', verdict }))

    await user.click(save())
    expect(await screen.findByText(said)).toBeInTheDocument()
    await user.click(save())

    expect(onRecord).toHaveBeenNthCalledWith(1, expect.objectContaining({ replaces: null }))
    expect(onRecord).toHaveBeenNthCalledWith(2, expect.objectContaining({ replaces: id }))
  })
})

describe('clearing', () => {
  it.each([
    ['there is no verdict', null],
    ['it is already cleared', aTestVerdictSummary({ result: 'CLEARED' })],
  ])('is off when %s', (_when, verdict) => {
    open({ issue: aReleaseIssue({ key: 'SHP-1', verdict }) })

    expect(clear()).toBeDisabled()
  })

  it('names the verdict it clears and closes', async () => {
    const { user, onClear, onClose } = open({
      issue: aReleaseIssue({ key: 'SHP-1', verdict: PASSED }),
    })

    await user.click(clear())

    expect(onClear).toHaveBeenCalledWith('ck1')
    expect(onClose).toHaveBeenCalled()
  })
})

describe('a closed release (047 with 045’s run panel)', () => {
  it('draws neither the run panel nor the form for an issue a run reported on', () => {
    open({
      release: aReleaseContents({ status: 'CLOSED' }),
      issue: aReleaseIssue({ key: 'SHP-1', run: aRunMark() }),
    })

    expect(screen.queryByTestId('Verdict.RunPanel')).not.toBeInTheDocument()
    expect(screen.queryByRole('radio', { name: 'Passed' })).not.toBeInTheDocument()
  })
})

describe('history and closing', () => {
  it('says when nothing was recorded', async () => {
    open()

    expect(await screen.findByText('Nothing recorded yet')).toBeInTheDocument()
  })

  it('lists each verdict with its note and the files its note shows', async () => {
    history = [
      aTestVerdict({
        id: 'ck2',
        result: 'FAIL',
        checked: 'SCREEN',
        recordedBy: MILO,
        note: 'Broke [trace.zip](attachment:att1)',
        attachments: [
          anAttachment({
            id: 'att1',
            filename: 'trace.zip',
            contentType: 'application/zip',
            uploadedBy: MILO,
          }),
        ],
      }),
      aTestVerdict({ id: 'ck1', result: 'CLEARED', checked: null, note: null }),
    ]
    open()

    const section = await screen.findByTestId('Verdict.History')

    expect(await screen.findByRole('button', { name: 'Remove trace.zip' })).toBeInTheDocument()
    expect(section).toHaveTextContent(/Failed.*Screen checked.*by Milo.*Broke/)
    expect(section).toHaveTextContent('Cleared')
  })

  it('gives the focus back to what opened it when closed', async () => {
    const opener = document.body.appendChild(document.createElement('button'))
    const onClose = vi.fn()
    const view = render(
      <TestProviders client={createTestQueryClient()}>
        <VerdictDrawer
          projectId="p1"
          releaseId="rel1"
          release={aReleaseContents({ status: 'CUT' })}
          issue={ISSUE}
          saving={false}
          onRecord={vi.fn()}
          onClear={vi.fn()}
          onClose={onClose}
          opener={opener}
        />
      </TestProviders>,
    )

    await userEvent.setup().click(screen.getByRole('button', { name: 'Close' }))
    expect(onClose).toHaveBeenCalled()
    view.unmount()

    await vi.waitFor(() => expect(opener).toHaveFocus())
    opener.remove()
  })
})

describe('from the run (plan 045)', () => {
  const carried = (issueKey: string, checkText: string | null) =>
    aCarriedCheck({ issueKey, checkText, checkId: checkText && `id-${checkText}` })
  const TASKED = aReleaseIssue({
    key: 'SHP-1',
    title: 'Saved card',
    tasks: [{ key: 'SHP-2', title: 'Encrypt it', type: anIssueType({ level: 'TASK' }) }],
    run: aRunMark({ result: 'NOT_TESTED', waiting: 'MUST_TEST_SCREEN' }),
  })
  const first = () =>
    aRunbookRun({
      id: 'rr1',
      number: 1,
      status: 'FINISHED',
      finishedAt: '2026-12-22T09:47:00Z',
      build: '2.4.0+318',
      environment: 'staging',
      results: [
        aRunResult({
          testId: 'rt1',
          key: 'T1',
          title: 'Save a card',
          observed: 'Card listed',
          attachments: [anAttachment({ filename: 'card.log', contentType: 'text/plain' })],
          carries: [carried('SHP-1', 'The card is kept.'), carried('SHP-1', 'Only the last four digits show.')],
        }),
        aRunResult({
          testId: 'rt2',
          key: 'T2',
          title: 'Read the store',
          outcome: 'NOT_RUN',
          checked: null,
          observed: 'No access',
          carries: [carried('SHP-2', null)],
        }),
        aRunResult({ testId: 'rt3', key: 'T3', title: 'Another story', carries: [carried('SHP-9', 'x')] }),
      ],
      issues: [
        aRunIssue({
          key: 'SHP-1',
          result: 'NOT_TESTED',
          checked: null,
          note: 'Half of it ran.',
          notRun: ['T2'],
        }),
      ],
    })

  const panel = () => screen.getByTestId('Verdict.RunPanel')
  const useIt = () => screen.findByTestId('Verdict.UseRunButton')

  it('shows nothing of a run for an issue no run reported on', () => {
    open()

    expect(screen.queryByTestId('Verdict.RunPanel')).not.toBeInTheDocument()
  })

  it('shows the outcome, why it waits and each check’s tests, a task’s among them', async () => {
    runs = { rr1: first() }
    open({ issue: TASKED })

    await useIt()

    expect(panel()).toHaveTextContent('From run 1')
    expect(panel()).toHaveTextContent('Waiting for your check: it is must-test and has a screen')
    expect(panel()).toHaveTextContent('Half of it ran.')
    expect(panel()).toHaveTextContent('Not run: T2')
    expect(panel()).toHaveTextContent(/The card is kept\.\s*Only the last four digits show\.\s*T1\s*Save a card\s*Passed\s*Screen checked\s*Card listed/)
    expect(panel()).toHaveTextContent(/SHP-2 as a whole\s*T2\s*Read the store\s*Not run\s*No access/)
    expect(panel()).not.toHaveTextContent('Another story')
    expect(within(panel()).getByRole('button', { name: 'Download card.log' })).toBeInTheDocument()
  })

  it('fills the result and the note, leaves what was checked, and links the run', async () => {
    runs = { rr1: first() }
    const { user, onRecord } = open({ issue: TASKED })

    await user.click(await useIt())

    expect(radio('Not tested')).toBeChecked()
    expect(note()).toHaveValue(
      'From run 1, build 2.4.0+318 on staging:\n- T1 Save a card: Passed. Card listed\n'
        + '- T2 Read the store: Not run. No access\nNot run: T2\nHalf of it ran.',
    )
    expect(screen.getByText('Saving records this from run 1.')).toBeInTheDocument()

    await user.click(save())
    expect(onRecord).toHaveBeenCalledWith(expect.objectContaining({ result: 'NOT_TESTED', runId: 'rr1' }))
  })

  it('keeps what was typed, and adds the run’s words only once', async () => {
    runs = { rr1: first() }
    const { user } = open({ issue: TASKED })
    await user.type(note(), 'Mine first.')

    await user.click(await useIt())
    const filled = (note() as HTMLTextAreaElement).value
    await user.click(await useIt())

    expect(filled).toMatch(/^Mine first\.\n\nFrom run 1/)
    expect(note()).toHaveValue(filled)
  })

  it('shows the earlier failure beside the later pass, and links the one that was used', async () => {
    runs = {
      rr1: aRunbookRun({
        id: 'rr1',
        number: 1,
        results: [aRunResult({ outcome: 'FAILED', carries: [carried('SHP-1', 'The card is kept.')] })],
        issues: [aRunIssue({ key: 'SHP-1', result: 'FAIL' })],
      }),
      rr2: aRunbookRun({ id: 'rr2', number: 2, issues: [aRunIssue({ key: 'SHP-1' })] }),
    }
    const issue = aReleaseIssue({
      key: 'SHP-1',
      run: aRunMark({ runId: 'rr2', number: 2, failedRun: aRunRef({ runId: 'rr1', number: 1 }) }),
    })
    const { user, onRecord } = open({ issue })

    await user.click(await screen.findByTestId('Verdict.UseFailedRunButton'))
    await user.click(radio('API only'))
    await user.click(save())

    expect(panel()).toHaveTextContent('From run 2')
    expect(screen.getByTestId('Verdict.RunLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/runs/rr2',
    )
    expect(screen.getByTestId('Verdict.FailedRunLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/runs/rr1',
    )
    expect(screen.getByText('Saving records this from run 1.')).toBeInTheDocument()
    expect(onRecord).toHaveBeenCalledWith(expect.objectContaining({ result: 'FAIL', runId: 'rr1' }))
  })

  it('offers nothing to use from a run that does not report the issue', async () => {
    runs = { rr1: aRunbookRun({ id: 'rr1' }) }
    open({ issue: aReleaseIssue({ key: 'SHP-1', run: aRunMark() }) })

    await within(panel()).findByText('2.4.0+118 on staging')

    expect(screen.queryByTestId('Verdict.UseRunButton')).not.toBeInTheDocument()
  })

  it('says the run could not be read, and reads it again on a press', async () => {
    drivingAFailedRead()
    const { user } = open({ issue: TASKED })

    const retry = await screen.findByTestId('Verdict.RunRegion.Retry')
    runs = { rr1: first() }
    await user.click(retry)

    expect(await useIt()).toBeInTheDocument()
  })

  it('names a run’s verdict in the history as the assistant’s', async () => {
    history = [aTestVerdict({ recordedBy: MILO, runId: 'rr1', runNumber: 3, byRun: true })]
    open()

    expect(await screen.findByText('by Milo’s assistant, run 3')).toBeInTheDocument()
  })
})
