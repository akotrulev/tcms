import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  AiJob,
  PackEntry,
  PackEntryInput,
  PackIssue,
  ReleaseContents,
  ReleasePack,
  RunSummary,
} from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { toast } from '../../notifications/toast'
import {
  aNeedLink,
  aPackCheck,
  aPackCheckTest,
  aPackEntry,
  aPackIssue,
  aPackPrompt,
  aPackWriteResult,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleasePack,
  aRunSummary,
  aTestVerdictSummary,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { PackViewPage } from './PackViewPage'

/** Plan 044, S2 — the view's branches. The journeys are `PackJourneys.test.tsx`'s. */

vi.mock('../../notifications/toast', () => ({ toast: vi.fn() }))

const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const PART = '/projects/p1/releases/rel1/pack?area=a-pay&part=1'
const AFTER_A_POLL = { timeout: 8_000 }

interface World {
  ai: boolean
  pack: ReleasePack
  status: ReleaseContents['status']
  jobs: AiJob[]
  /** Null is a release that counts no run of the part. */
  runs: RunSummary[] | null
}

let world: World

const issue = (key: string, entry: Partial<PackEntry> | null = {}, rest: Partial<PackIssue> = {}) =>
  aPackIssue({
    key,
    title: `Card ${key}`,
    entry: entry === null ? null : aPackEntry({ body: `Check ${key}.`, ...entry }),
    ...rest,
  })

const packOf = (issues: PackIssue[], rest: Partial<ReleasePack> = {}) =>
  aReleasePack({ areaId: 'a-pay', areaName: 'Payments', issues, ...rest })

const writingJob = (change: Partial<AiJob> = {}) =>
  anAiJob({ kind: 'pack.write', subjectId: 'rel1', subjectKey: 'a-pay:1', ...change })

function read(path: string): unknown {
  if (path === '/assist') return world.ai ? anAssistStatus() : anAssistStatus({ enabled: false, models: [] })
  if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
  if (path.startsWith('/releases/rel1/pack?')) return world.pack
  if (path.startsWith('/releases/rel1/pack/prompt?')) return aPackPrompt({ text: 'Test Payments.' })
  if (path === '/releases/rel1/contents') {
    const issues = world.pack.issues.map(({ key }) => aReleaseIssue({ key, title: `Card ${key}` }))
    const releaseAreas = world.runs
      ? [aReleaseArea({ areaId: 'a-pay', part: 1, runCount: world.runs.length })]
      : []
    return aReleaseContents({ status: world.status, issues, releaseAreas })
  }
  if (path.startsWith('/projects/p1/ai-jobs?')) {
    return anAiJobPage({ items: world.jobs, total: world.jobs.length })
  }
  if (path.endsWith('/verdicts')) return []
  if (path === '/releases/rel1/runbook-runs?areaId=a-pay&part=1' && world.runs) return world.runs
  throw new Error(`unmocked read: ${path}`)
}

function serve(change: Partial<World> = {}) {
  world = { ai: true, pack: packOf([issue('PAY-1')]), status: 'CUT', jobs: [], runs: null, ...change }
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    get: vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
  }
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(route = PART) {
  const user = userEvent.setup()
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders client={createTestQueryClient()} route={route} userId="u1">
            <Routes>
              <Route path="/projects/:projectId/releases/:releaseId/pack" element={<PackViewPage />} />
            </Routes>
          </TestProviders>
        </TooltipProvider>
      </SessionRecoveryContext.Provider>
    </AnnouncerProvider>,
  )
  return user
}

const entries = () => screen.findAllByTestId('Pack.Entry')
const button = (name: string) => screen.getByRole('button', { name })
const findButton = (name: string) => screen.findByRole('button', { name })
const body = (key: string) => screen.getByRole('textbox', { name: `What to check: ${key}` })

/** The server's answer to a save: the entry as sent, held by Milo. */
const saves = async (path: string, input: PackEntryInput) => {
  const key = path.split('/')[4]
  const saved = issue(key, {
    body: input.body,
    questions: input.questions,
    evidenceOnly: input.evidenceOnly,
    held: true,
    editedBy: MILO,
    lockVersion: (input.lockVersion ?? -1) + 1,
  })
  world.pack = { ...world.pack, issues: world.pack.issues.map((each) => (each.key === key ? saved : each)) }
  return saved
}

const conflict = (type: string, detail: string, status = 409) =>
  new ApiError(status, detail, null, null, null, null, null, null, null, type)

beforeEach(() => {
  vi.restoreAllMocks()
  vi.mocked(toast).mockClear()
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('what the view shows', () => {
  it('draws the part, each entry’s state and marks, and evidence only under its own heading', async () => {
    serve({
      pack: packOf(
        [
          issue('PAY-1', { changedSince: true, beforeFix: true }, {
            testState: 'RETEST',
            mustTest: true,
            needs: [aNeedLink({ key: 'PAY-9' })],
            failed: aTestVerdictSummary({ result: 'FAIL', recordedBy: MILO, note: 'A cent short.' }),
          }),
          issue('PAY-2', { evidenceOnly: true, editedBy: MILO }),
        ],
        { owner: MILO, parts: 2, testState: 'IN_TEST' },
      ),
    })
    open()

    const [first, second] = await entries()
    expect(screen.getByRole('heading', { level: 1, name: 'What to check: Payments' })).toBeInTheDocument()
    expect(screen.getByText(/part 1 of 2/)).toBeInTheDocument()
    expect(screen.getByText('Owner: Milo')).toBeInTheDocument()
    expect(screen.getByText('In test')).toBeInTheDocument()
    expect(first).toHaveTextContent('Ready to re-test')
    expect(first).toHaveTextContent('Must test')
    expect(first).toHaveTextContent('Needs PAY-9')
    expect(first).toHaveTextContent('Drafted')
    expect(first).toHaveTextContent('The issue changed since this was written')
    expect(first).toHaveTextContent('Written before the fix')
    expect(within(first).getByTestId('Pack.FailedVerdict')).toHaveTextContent('A cent short.')
    expect(second).toHaveTextContent('Edited by Milo')
    expect(screen.getByTestId('Pack.EvidenceOnly')).toHaveTextContent('Close by evidence')
    expect(screen.getByTestId('Pack.OpenQuestions')).toHaveTextContent('No open question.')
  })

  it('reads the part with no area without an area, and says Close by evidence', async () => {
    const { get } = serve({
      pack: aReleasePack({ evidenceOnly: true, issues: [issue('PAY-1', { evidenceOnly: true })] }),
    })
    open('/projects/p1/releases/rel1/pack?area=none&part=1')

    await entries()
    expect(screen.getByRole('heading', { level: 1, name: 'What to check: No area' })).toBeInTheDocument()
    expect(screen.getByText('Nobody owns it')).toBeInTheDocument()
    expect(get.mock.calls.map(([path]) => path)).toContain('/releases/rel1/pack?part=1')
  })

  it('is read only on a closed release, and still copies the prompt', async () => {
    serve({ status: 'CLOSED' })
    open()

    await entries()
    expect(screen.getByText('Closed, read only')).toBeInTheDocument()
    expect(screen.queryByTestId('Pack.RecordButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.EditButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.RedraftButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.RedraftAllButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.EvidenceSwitch')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.NoteEditButton')).not.toBeInTheDocument()
    expect(screen.getByTestId('Pack.CopyPromptButton')).toBeInTheDocument()
  })

  it('shows no AI control, and reads no AI work, with AI off', async () => {
    const { get } = serve({ ai: false, jobs: [writingJob()] })
    open()

    await entries()
    expect(screen.queryByTestId('Pack.RedraftButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.RedraftAllButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Pack.WritingBanner')).not.toBeInTheDocument()
    expect(get.mock.calls.filter(([path]) => String(path).includes('ai-jobs'))).toEqual([])
  })

  it('offers a retry when the pack cannot be read', async () => {
    drivingAFailedRead()
    const { get } = serve()
    get.mockImplementation((async (path: string) => {
      if (path.startsWith('/releases/rel1/pack?')) throw new ApiError(500, 'Broken.')
      return read(path)
    }) as never)
    const user = open()

    const retry = await screen.findByTestId('Pack.Content.Retry')
    get.mockImplementation((async (path: string) => read(path)) as never)
    await user.click(retry)

    expect(await entries()).toHaveLength(1)
  })

  it('says it cannot tell whether entries are being written, and keeps the sheet', async () => {
    drivingAFailedRead()
    const { get } = serve()
    get.mockImplementation((async (path: string) => {
      if (path.includes('ai-jobs')) throw new ApiError(500, 'Broken.')
      return read(path)
    }) as never)
    const user = open()

    expect(await screen.findByTestId('Pack.WritingUnknown')).toBeInTheDocument()
    expect(await entries()).toHaveLength(1)
    get.mockImplementation((async (path: string) => read(path)) as never)
    await user.click(button('Try again'))

    await waitFor(() => expect(screen.queryByTestId('Pack.WritingUnknown')).not.toBeInTheDocument())
  })
})

describe('writing by a job', () => {
  it('says why entries wait, and leaves another part’s job out', async () => {
    serve({ jobs: [writingJob(), writingJob({ id: 'aj2', subjectKey: 'a-pay:2', state: 'RUNNING' })] })
    open()

    expect(await screen.findByTestId('Pack.WritingBanner'))
      .toHaveTextContent('Entries are waiting to be written: No server agent is set up.')
  })

  it('reads the pack again while writing and once it ends, over no open editor', { timeout: 30_000 }, async () => {
    serve({ jobs: [writingJob({ state: 'RUNNING', waitingReason: null })] })
    const user = open()
    expect(await screen.findByTestId('Pack.WritingBanner')).toHaveTextContent('Entries are being written.')
    await user.click(await findButton('Edit: PAY-1'))
    await user.type(body('PAY-1'), ' Mine.')

    world.pack = packOf([issue('PAY-1', { body: 'Rewritten.' }), issue('PAY-2')])

    await waitFor(() => expect(screen.getAllByTestId('Pack.Entry')).toHaveLength(2), AFTER_A_POLL)
    expect(body('PAY-1')).toHaveValue('Check PAY-1. Mine.')

    world.jobs = [writingJob({ state: 'DONE', waitingReason: null })]
    world.pack = packOf([issue('PAY-1'), issue('PAY-2'), issue('PAY-3')])

    await waitFor(() => expect(screen.getAllByTestId('Pack.Entry')).toHaveLength(3), AFTER_A_POLL)
    await waitFor(() => expect(screen.queryByTestId('Pack.WritingBanner')).not.toBeInTheDocument())
  })

  it('asks for a drafted entry again without a question, and for every entry nobody holds', async () => {
    const { post } = serve()
    post.mockResolvedValue(aPackWriteResult({ parts: [{ areaId: 'a-pay', part: 1 }] }) as never)
    const user = open()

    await user.click(await findButton('Redraft: PAY-1'))
    await waitFor(() => expect(toast).toHaveBeenCalledWith('Redraft asked for', { variant: 'success' }))
    await user.click(button('Redraft all'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(post.mock.calls[0][1]).toEqual({ areaId: 'a-pay', part: 1, keys: ['PAY-1'] })
    expect(post.mock.calls[1][1]).toEqual({ areaId: 'a-pay', part: 1, redraft: true })
  })

  it('says so when a person holds every entry', async () => {
    const { post } = serve()
    post.mockResolvedValue(aPackWriteResult() as never)
    const user = open()

    await user.click(await findButton('Redraft all'))

    await waitFor(() =>
      expect(toast).toHaveBeenCalledWith('Nothing to redraft: a person edited every entry', {
        variant: 'info',
      }),
    )
  })
})

describe('saving an entry', () => {
  it('writes a missing one by hand from the headings, and puts the focus back', async () => {
    const { put } = serve({ pack: packOf([issue('PAY-1', null)]) })
    put.mockImplementation(saves as never)
    const user = open()

    await user.click(await findButton('Write by hand: PAY-1'))
    expect((body('PAY-1') as HTMLTextAreaElement).value).toContain('**Where to see it**')
    expect(button('Save')).toBeDisabled()
    await user.type(body('PAY-1'), 'The total is right.')
    await user.click(button('Save'))

    await waitFor(() => expect(button('Edit: PAY-1')).toHaveFocus())
    expect(put.mock.calls[0][0]).toBe('/releases/rel1/issues/PAY-1/sheet')
    expect(put.mock.calls[0][1]).not.toHaveProperty('lockVersion')
    expect(screen.getByTestId('Pack.Entry')).toHaveTextContent('Edited by Milo')
  })

  it('discards what was typed on Cancel', async () => {
    const { put } = serve()
    const user = open()

    await user.click(await findButton('Edit: PAY-1'))
    await user.type(body('PAY-1'), ' Never.')
    await user.click(button('Cancel'))

    expect(screen.getByTestId('Pack.Entry')).not.toHaveTextContent('Never.')
    expect(put).not.toHaveBeenCalled()
  })

  it('keeps what was typed beside a refusal', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(conflict('release-frozen', 'The release is closed.', 422))
    const user = open()

    await user.click(await findButton('Edit: PAY-1'))
    await user.type(body('PAY-1'), ' Kept.')
    await user.click(button('Save'))

    expect(await screen.findByRole('alert')).toHaveTextContent('The release is closed.')
    expect(body('PAY-1')).toHaveValue('Check PAY-1. Kept.')
  })

  it('says the entry changed when the other text cannot be read', async () => {
    drivingAFailedWrite()
    drivingAFailedRead()
    const { put, get } = serve()
    put.mockImplementation((async () => {
      get.mockImplementation((async (path: string) => {
        if (path.startsWith('/releases/rel1/pack?')) throw new ApiError(500, 'Broken.')
        return read(path)
      }) as never)
      throw conflict('entry-changed', 'Somebody else saved this entry.')
    }) as never)
    const user = open()

    await user.click(await findButton('Edit: PAY-1'))
    await user.click(button('Save'))

    expect(await screen.findByText('Somebody else saved this entry.')).toBeInTheDocument()
    expect(body('PAY-1')).toHaveValue('Check PAY-1.')
  })

  it('marks an entry evidence only and keeps the focus on the switch as the entry moves', async () => {
    const { put } = serve({ pack: packOf([issue('PAY-1', { lockVersion: 2 }), issue('PAY-2')]) })
    put.mockImplementation(saves as never)
    const user = open()
    const toggle = () => screen.getByRole('switch', { name: 'Close by evidence: PAY-1' })

    await entries()
    await user.click(toggle())

    await waitFor(() => expect(screen.getByTestId('Pack.EvidenceOnly')).toBeInTheDocument())
    expect(toggle()).toBeChecked()
    expect(toggle()).toHaveFocus()
    expect(put.mock.calls[0][1]).toEqual({
      body: 'Check PAY-1.',
      questions: [],
      evidenceOnly: true,
      lockVersion: 2,
    })
  })

  it('says why a mark was not saved', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(conflict('release-frozen', 'The release is closed.', 422))
    const user = open()

    await entries()
    await user.click(screen.getByRole('switch', { name: 'Close by evidence: PAY-1' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The release is closed.')
    expect(screen.getByRole('switch', { name: 'Close by evidence: PAY-1' })).not.toBeChecked()
  })
})

describe('the tester note', () => {
  const noted = (note: string | null) => packOf([issue('PAY-1')], { note })

  it('saves the note for the part and returns the focus', async () => {
    const { put } = serve()
    put.mockResolvedValue(noted('Use a sandbox card.') as never)
    const user = open()

    await user.click(await findButton('Edit the tester note'))
    await user.type(screen.getByRole('textbox', { name: 'Tester note' }), 'Use a sandbox card.')
    await user.click(button('Save'))

    await waitFor(() => expect(button('Edit the tester note')).toHaveFocus())
    expect(screen.getByTestId('Pack.Note')).toHaveTextContent('Use a sandbox card.')
    expect(put.mock.calls[0]).toEqual([
      '/releases/rel1/pack/note',
      { areaId: 'a-pay', part: 1, note: 'Use a sandbox card.' },
      expect.anything(),
    ])
  })

  it('clears it with a blank one', async () => {
    const { put } = serve({ pack: noted('Old.') })
    put.mockResolvedValue(noted(null) as never)
    const user = open()

    await user.click(await findButton('Edit the tester note'))
    await user.clear(screen.getByRole('textbox', { name: 'Tester note' }))
    await user.click(button('Save'))

    expect(await screen.findByText('No note.')).toBeInTheDocument()
    expect(put.mock.calls[0][1]).toEqual({ areaId: 'a-pay', part: 1, note: null })
  })

  it('keeps what was typed beside a refusal, and drops it on Cancel', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(conflict('release-frozen', 'The release is closed.', 422))
    const user = open()

    await user.click(await findButton('Edit the tester note'))
    await user.type(screen.getByRole('textbox', { name: 'Tester note' }), 'Kept.')
    await user.click(button('Save'))
    expect(await screen.findByRole('alert')).toHaveTextContent('The release is closed.')
    expect(screen.getByRole('textbox', { name: 'Tester note' })).toHaveValue('Kept.')
    await user.click(button('Cancel'))

    expect(screen.getByText('No note.')).toBeInTheDocument()
  })

  it('takes no more than 2,000 characters', async () => {
    serve({ pack: noted('a'.repeat(2_000)) })
    const user = open()

    await user.click(await findButton('Edit the tester note'))
    await user.type(screen.getByRole('textbox', { name: 'Tester note' }), 'b')

    expect(button('Save')).toBeDisabled()
    expect(screen.getByText('The note is over 2,000 characters.')).toBeInTheDocument()
  })
})

describe('copying the prompt', () => {
  it('writes within the press where the browser takes a later text', async () => {
    serve()
    const user = open()
    const written: Promise<Blob>[] = []
    vi.stubGlobal(
      'ClipboardItem',
      class {
        constructor(items: Record<string, Promise<Blob>>) {
          written.push(items['text/plain'])
        }
      },
    )
    const write = vi.spyOn(navigator.clipboard, 'write').mockImplementation(async () => {
      await written[0]
    })

    await user.click(await findButton('Copy prompt'))

    await waitFor(() => expect(toast).toHaveBeenCalledWith('Prompt copied', { variant: 'success' }))
    expect(write).toHaveBeenCalledOnce()
    await expect(written[0].then((blob) => blob.text())).resolves.toBe('Test Payments.')
  })

  it('shows the prompt selected when the clipboard is refused, and returns the focus', async () => {
    serve()
    const user = open()
    vi.stubGlobal('ClipboardItem', undefined)
    vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValue(new Error('denied'))

    await user.click(await findButton('Copy prompt'))

    const text = await screen.findByRole('textbox', { name: 'Prompt' })
    expect(text).toHaveValue('Test Payments.')
    expect(text).toHaveFocus()
    expect((text as HTMLTextAreaElement).selectionEnd).toBe('Test Payments.'.length)
    await user.click(within(screen.getByRole('dialog')).getByTestId('Pack.CopyPromptButton.Close'))
    await waitFor(() => expect(button('Copy prompt')).toHaveFocus())
  })

  it('shows no prompt when it cannot be read', async () => {
    drivingAFailedRead()
    const { get } = serve()
    get.mockImplementation((async (path: string) => {
      if (path.includes('/pack/prompt')) throw new ApiError(500, 'Broken.')
      return read(path)
    }) as never)
    const user = open()
    vi.stubGlobal('ClipboardItem', undefined)
    const write = vi.spyOn(navigator.clipboard, 'writeText')

    await user.click(await findButton('Copy prompt'))

    await waitFor(() => expect(button('Copy prompt')).toHaveAttribute('aria-busy', 'false'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(write).not.toHaveBeenCalled()
    expect(toast).not.toHaveBeenCalled()
  })
})

describe('runbook tests and runs (plan 045)', () => {
  const checked = issue('PAY-1', { lockVersion: 2 }, {
    checks: [
      aPackCheck({
        checkId: 'c1',
        text: 'A refund needs two people.',
        tests: [
          aPackCheckTest({ testId: 'rt1', key: 'T1', title: 'Refund', outcome: 'FAILED', runId: 'rr1', runNumber: 2 }),
          aPackCheckTest({ testId: 'rt2', key: 'T2', title: 'Late refund' }),
        ],
      }),
      aPackCheck({ checkId: 'c2', text: 'A receipt is sent.', tests: [] }),
    ],
  })

  const noScreen = () => screen.getByRole('switch', { name: 'No screen shows it: PAY-1' })
  const evidence = () => screen.getByRole('switch', { name: 'Close by evidence: PAY-1' })

  it('lists each check with its tests and their latest result, or No test', async () => {
    serve({ pack: packOf([checked]) })
    open()
    await entries()

    const list = screen.getByTestId('Pack.CheckList')

    expect(list).toHaveTextContent(/A refund needs two people\.\s*T1\s*Refund\s*Failed\s*Run 2/)
    expect(list).toHaveTextContent(/T2\s*Late refund\s*No result in this release/)
    expect(list).toHaveTextContent(/A receipt is sent\.\s*No test/)
  })

  it('links a test’s key to its runbook and its run to the run’s record', async () => {
    serve({ pack: packOf([checked]) })
    open()
    await entries()

    expect(screen.getByRole('link', { name: 'T1' })).toHaveAttribute(
      'href',
      `/projects/p1/runbooks/a-pay?test=${checked.checks[0].tests[0].testId}`,
    )
    expect(screen.getByTestId('Pack.CheckRunLink')).toHaveAttribute(
      'href',
      `/projects/p1/releases/rel1/runs/${checked.checks[0].tests[0].runId}`,
    )
    expect(screen.getByTestId('Pack.RunbookLink')).toHaveAttribute('href', '/projects/p1/runbooks/a-pay')
  })

  it('draws no list for an entry with no readable check', async () => {
    serve()
    open()
    await entries()

    expect(screen.queryByTestId('Pack.CheckList')).not.toBeInTheDocument()
  })

  it('saves No screen shows it, set at once, and leaves the other switch as it was', async () => {
    const { put } = serve({ pack: packOf([checked]) })
    let answer: () => void = () => {}
    put.mockImplementation((async (path: string, input: PackEntryInput) => {
      await new Promise<void>((resolve) => (answer = resolve))
      return saves(path, input)
    }) as never)
    const user = open()
    await entries()

    await user.click(noScreen())
    await waitFor(() => expect(noScreen()).toBeChecked())
    expect(evidence()).not.toBeChecked()
    await user.click(evidence())
    answer()

    await waitFor(() => expect(noScreen()).toHaveAttribute('aria-disabled', 'false'))
    expect(put).toHaveBeenCalledTimes(1)
    expect(put.mock.calls[0][1]).toEqual({
      body: 'Check PAY-1.',
      questions: [],
      evidenceOnly: false,
      noScreen: true,
      lockVersion: 2,
    })
  })

  it('says No screen shows it on a closed release, with no switch', async () => {
    serve({ status: 'CLOSED', pack: packOf([issue('PAY-1', { noScreen: true })]) })
    open()

    const [entry] = await entries()

    expect(entry).toHaveTextContent('No screen shows it')
    expect(screen.queryByTestId('Pack.NoScreenSwitch')).not.toBeInTheDocument()
  })

  it('lists the part’s runs with their state and who started them', async () => {
    serve({
      runs: [
        aRunSummary({ id: 'rr2', number: 2, startedBy: MILO, build: '2.4.0+2', environment: 'staging' }),
        aRunSummary({ id: 'rr1', number: 1, status: 'FINISHED', finishedAt: '2026-12-22T09:47:00Z' }),
      ],
    })
    open()

    const [second, first] = within(await screen.findByTestId('Pack.RunList')).getAllByRole('listitem')

    expect(second).toHaveTextContent(/Run 2\s*Running\s*by Milo\s*2\.4\.0\+2 on staging/)
    expect(first).toHaveTextContent(/Run 1\s*Finished/)
    expect(within(first).getByTestId('Pack.RunLink')).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/runs/rr1',
    )
  })

  it('asks for no run of a part the release counts none of', async () => {
    const { get } = serve()
    open()
    await entries()

    expect(screen.queryByTestId('Pack.RunList')).not.toBeInTheDocument()
    expect(get.mock.calls.filter(([path]) => String(path).includes('runbook-runs'))).toEqual([])
  })

  it('offers a retry when the runs cannot be read, and keeps the sheet', async () => {
    drivingAFailedRead()
    const { get } = serve({ runs: [aRunSummary()] })
    get.mockImplementation((async (path: string) => {
      if (path.includes('runbook-runs')) throw new ApiError(500, 'Broken.')
      return read(path)
    }) as never)
    open()

    expect(await screen.findByTestId('Pack.Runs.Retry')).toBeInTheDocument()
    expect(await entries()).toHaveLength(1)
  })
})
