import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  Finding,
  FindingUpdate,
  PermissionKey,
  ReleaseContents,
  RunbookRun,
  RunSummary,
} from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import {
  aFinding,
  aFindingMark,
  aFindingNote,
  aFindingSummary,
  aFindingSummaryPage,
  aReleaseContents,
  aReleaseIssue,
  aRunbookRun,
  aRunResult,
  aRunSummary,
  aStack,
  aUserRef,
  anAttachment,
} from '../../test/fixtures'
import { AUTOMATION_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { FindingPage } from './FindingPage'

/** Plan 046, S3 — the finding page's branches. J3 and J4 step 2 are `FindingJourneys.test.tsx`'s. */

vi.mock('../../notifications/toast', () => ({ toast: vi.fn() }))

const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const BASE = '/releases/rel1/findings/fn1'

interface World {
  finding: Finding
  contents: ReleaseContents
  run: RunbookRun
  runs: RunSummary[]
  keys: PermissionKey[]
}

let world: World

const shot = (id: string, filename: string, uploadedBy = NORA) =>
  anAttachment({
    id,
    filename,
    uploadedBy,
    contentType: 'application/octet-stream',
    url: `/api/v1/releases/rel1/findings/fn1/attachments/${id}/content`,
  })

/** A complete open bug found in DPT-1, recorded by Milo. */
const found = (overrides: Partial<Finding> = {}) =>
  aFinding({
    number: 1,
    title: 'Total is wrong',
    missing: [],
    owner: MILO,
    createdBy: MILO,
    steps: '1. Refund.',
    expected: 'The total reads 90.',
    decidedBy: 'DPT-1',
    actual: 'The total reads 45.',
    account: 'anna',
    noFileReason: 'Seen on screen.',
    foundInKey: 'DPT-1',
    ...overrides,
  })

function serve(change: Partial<World> = {}) {
  world = {
    finding: found(),
    contents: aReleaseContents({
      status: 'CUT',
      issues: [aReleaseIssue({ key: 'DPT-1', title: 'Refunds' })],
    }),
    run: aRunbookRun({ areaId: null, part: 1, environment: 'stage', build: '2.4.0+318' }),
    runs: [],
    keys: MEMBER_KEYS,
    ...change,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    const url = new URL(path, 'http://tcms.test')
    if (url.pathname === '/me/permissions') return heldPermissions(world.keys, {}, 'p1')
    if (path === BASE) return world.finding
    if (path === '/releases/rel1/contents') return world.contents
    if (path === '/releases/rel1/runbook-runs/rr1') return world.run
    if (url.pathname === '/releases/rel1/runbook-runs') return world.runs
    if (path === '/projects/p1/members') return [NORA]
    if (path.startsWith('/projects/p1/stacks')) return [aStack({ id: 'st1', name: 'Backend' })]
    if (url.pathname === '/projects/p1/findings') {
      return aFindingSummaryPage({
        items: [
          aFindingSummary({ id: 'fn1', number: 1 }),
          aFindingSummary({ id: 'fn2', number: 2, title: 'Fee is wrong' }),
          aFindingSummary({ id: 'fn3', number: 3, title: 'Gone', status: 'CLOSED', closeReason: 'DUPLICATE' }),
        ],
        total: 3,
      })
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    del: vi.spyOn(api, 'del').mockImplementation(refuse as never),
    upload: vi.spyOn(api, 'upload').mockImplementation(refuse as never),
  }
}

/** The server stores what it answers, so the read that follows a write agrees with it. */
const stores = (finding: Finding) => {
  world.finding = finding
  return finding
}

const refusal = (status: number, detail: string, problemType: string | null = null, fieldErrors: Record<string, string[]> | null = null) =>
  new ApiError(status, detail, fieldErrors, null, null, null, null, null, null, problemType)

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function Address() {
  return <output data-testid="Address">{useLocation().pathname}</output>
}

function open(path = 'fn1') {
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders
            client={createTestQueryClient()}
            route={`/projects/p1/releases/rel1/findings/${path}`}
            userId={NORA.id}
          >
            <Address />
            <Routes>
              <Route
                path="/projects/:projectId/releases/:releaseId/findings/:findingId"
                element={<FindingPage />}
              />
            </Routes>
          </TestProviders>
        </TooltipProvider>
      </SessionRecoveryContext.Provider>
    </AnnouncerProvider>,
  )
  return userEvent.setup()
}

const id = (testId: string) => screen.findByTestId(testId)
const textbox = (name: RegExp | string) => screen.findByRole('textbox', { name })
const facts = () => id('Finding.Facts')

async function press(user: ReturnType<typeof userEvent.setup>, testId: string) {
  await user.click(await id(testId))
}

describe('reading a finding', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('shows its facts, its report and who recorded it', async () => {
    serve({ finding: found({ testKey: 'T4', byAssistant: true, severity: 'HIGH', stackId: 'st1', sameAsKey: 'DPT-9', stillFails: true }) })
    open()

    const shown = await facts()
    expect(shown).toHaveTextContent('To verify')
    expect(shown).toHaveTextContent('High')
    expect(shown).toHaveTextContent('Run 1 · T4')
    expect(shown).toHaveTextContent('Milo with an assistant')
    expect(within(shown).getByRole('link', { name: 'DPT-1' })).toHaveAttribute('href', '/issues/DPT-1')
    const report = screen.getByTestId('Finding.Report')
    expect(report).toHaveTextContent('The total reads 45.')
    expect(report).toHaveTextContent('The found-in bug still fails')
    expect(within(report).getByRole('link', { name: 'DPT-9' })).toBeInTheDocument()
    await waitFor(() => expect(report).toHaveTextContent('Backend'))
    expect(screen.queryByTestId('Finding.MissingList')).not.toBeInTheDocument()
    expect(screen.getByTestId('Finding.Files')).toHaveTextContent('No file: Seen on screen.')
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Finding 1: Total is wrong')
  })

  it('names the parts that are missing, in words', async () => {
    serve({ finding: found({ missing: ['ACCOUNT', 'EVIDENCE'], account: null, noFileReason: null, foundInKey: null }) })
    open()

    const missing = await id('Finding.MissingList')
    expect(missing).toHaveTextContent('Not complete')
    expect(missing).toHaveTextContent('Account')
    expect(missing).toHaveTextContent('A file, or why there is none')
    expect(await facts()).toHaveTextContent('No issue')
    expect(screen.getByTestId('Finding.Files')).toHaveTextContent('No file yet.')
  })

  it('says it could not be read', async () => {
    drivingAFailedRead()
    serve()
    vi.spyOn(api, 'get').mockRejectedValue(new ApiError(404, 'Not found'))
    open()

    expect(await id('Finding.Content.Error')).toBeInTheDocument()
  })

  it('disables every action for somebody who may not contribute', async () => {
    serve({ keys: AUTOMATION_KEYS })
    open()

    await waitFor(() => expect(screen.getByTestId('Finding.CloseButton')).toBeDisabled())
    expect(screen.getByTestId('Finding.EditButton')).toBeDisabled()
    expect(screen.getByTestId('Finding.OwnerSelect')).toBeDisabled()
  })

  it('keeps a logged report read-only, says who verified it and leaves notes open', async () => {
    serve({
      finding: found({ status: 'LOGGED', outcome: 'NEW_BUG', issueKey: 'DPT-31', verifiedBy: NORA, verifiedAt: '2026-12-22T10:15:00Z' }),
    })
    open()

    const outcome = await id('Finding.Outcome')
    expect(outcome).toHaveTextContent('Verified by Nora')
    expect(outcome).toHaveTextContent('Logged as a new bug: DPT-31')
    for (const testId of ['Finding.EditButton', 'Finding.VerifyButton', 'Finding.CloseButton', 'Finding.ReopenButton']) {
      expect(screen.queryByTestId(testId)).not.toBeInTheDocument()
    }
    expect(screen.getByTestId('Finding.NoteEditor')).toBeEnabled()
  })

  it.each([
    ['added to an existing issue', { outcome: 'EXISTING' as const, issueKey: 'DPT-31' }],
    ['whose issue was deleted', { outcome: 'NEW_BUG' as const, issueKey: null }],
  ])('offers to reopen a logged finding %s', async (_name, logged) => {
    serve({ finding: found({ status: 'LOGGED', ...logged }) })
    open()

    expect(await id('Finding.ReopenButton')).toBeEnabled()
  })

  it('says a release that closed still takes the finding', async () => {
    serve({ contents: aReleaseContents({ status: 'CLOSED' }) })
    open()

    expect(await id('Finding.ClosedBanner')).toHaveTextContent('can still be completed')
    expect(await id('Finding.EditButton')).toBeEnabled()
  })

  it.each([
    ['a ruled bug', { ruledBy: NORA, ruledAt: '2026-12-22T10:15:00Z' }, 'Ruled a bug by Nora'],
    [
      'one closed as not reproducible',
      { status: 'CLOSED' as const, closeReason: 'CANNOT_REPRODUCE' as const, closedBy: NORA, closeNote: 'Twice, no.' },
      'Closed as cannot reproduce by Nora',
    ],
    [
      'a duplicate',
      { status: 'CLOSED' as const, closeReason: 'DUPLICATE' as const, closedBy: NORA, duplicateOf: aFindingMark({ id: 'fn2', number: 2, title: 'Fee is wrong' }) },
      'Duplicate of #2 Fee is wrong',
    ],
  ])('says who decided %s', async (_name, decided, says) => {
    serve({ finding: found(decided) })
    open()

    expect(await id('Finding.Outcome')).toHaveTextContent(says)
  })
})

describe('editing the report', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('sends the whole report with what was typed, and returns to reading', async () => {
    const { put } = serve()
    put.mockImplementation((async (_path: string, body: FindingUpdate) =>
      stores(found({ account: body.account ?? null, rowVersion: 2 }))) as never)
    const user = open()

    await press(user, 'Finding.EditButton')
    const account = await textbox('Account')
    await user.clear(account)
    await user.type(account, 'tester.anna')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Fix side' }), 'st1')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Severity' }), 'LOW')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Kind' }), 'QUESTION')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Found in' }), '')
    await user.type(screen.getByRole('textbox', { name: 'Looks like' }), 'DPT-9')
    await user.click(screen.getByRole('checkbox', { name: 'The found-in bug still fails' }))
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() => expect(screen.queryByTestId('Finding.SaveButton')).not.toBeInTheDocument())
    expect(put).toHaveBeenCalledTimes(1)
    expect(put.mock.calls[0][0]).toBe(BASE)
    expect(put.mock.calls[0][1]).toEqual(
      expect.objectContaining({
        rowVersion: 1,
        title: 'Total is wrong',
        steps: '1. Refund.',
        account: 'tester.anna',
        stackId: 'st1',
        severity: 'LOW',
        kind: 'QUESTION',
        foundInKey: null,
        sameAsKey: 'DPT-9',
        stillFails: true,
      }),
    )
    expect(screen.getByTestId('Finding.EditButton')).toHaveFocus()
  })

  it('drops what was typed on Cancel', async () => {
    const { put } = serve()
    const user = open()

    await press(user, 'Finding.EditButton')
    await user.type(await textbox('Account'), ' and Milo')
    await user.click(screen.getByTestId('Finding.CancelButton'))

    expect(await id('Finding.EditButton')).toHaveFocus()
    expect(screen.getByTestId('Finding.Report')).not.toHaveTextContent('and Milo')
    expect(put).not.toHaveBeenCalled()
  })

  it('asks for a title before sending anything', async () => {
    const { put } = serve()
    const user = open()

    await press(user, 'Finding.EditButton')
    const title = await textbox('Title')
    await user.clear(title)
    await user.click(screen.getByTestId('Finding.SaveButton'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Give it a title.')
    expect(title).toHaveFocus()
    expect(title).toHaveAttribute('aria-invalid', 'true')
    expect(put).not.toHaveBeenCalled()
  })

  it('puts a field error on its field and keeps what was typed', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(refusal(400, 'Bad request', null, { build: ['At most 100 characters.'] }))
    const user = open()

    await press(user, 'Finding.EditButton')
    await user.type(await textbox('Build'), 'x')
    await user.click(screen.getByTestId('Finding.SaveButton'))

    const build = screen.getByRole('textbox', { name: 'Build' })
    await waitFor(() => expect(build).toHaveAttribute('aria-invalid', 'true'))
    expect(build).toHaveFocus()
    expect(screen.getByText('At most 100 characters.')).toBeInTheDocument()
    expect(build).toHaveValue('2.4.0+118x')
  })

  it('shows the other change on finding-changed, keeps what was typed and sends it over theirs', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockImplementationOnce((async () => {
      stores(found({ actual: 'No total at all.', rowVersion: 4 }))
      throw refusal(409, 'Somebody else changed this finding.', 'finding-changed')
    }) as never)
    put.mockImplementationOnce((async (_path: string, body: FindingUpdate) =>
      stores(found({ actual: body.actual ?? null, account: body.account ?? null, rowVersion: 5 }))) as never)
    const user = open()

    await press(user, 'Finding.EditButton')
    await user.type(await textbox('Account'), ' two')
    await user.click(screen.getByTestId('Finding.SaveButton'))

    const theirs = await id('Finding.TheirChanges')
    await waitFor(() => expect(theirs).toHaveTextContent('No total at all.'))
    expect(screen.getByRole('textbox', { name: 'Account' })).toHaveValue('anna two')
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() => expect(screen.queryByTestId('Finding.SaveButton')).not.toBeInTheDocument())
    expect(put.mock.calls[1][1]).toEqual(
      expect.objectContaining({ rowVersion: 4, actual: 'No total at all.', account: 'anna two' }),
    )
  })

  it('adds an uploaded file with the save, and holds the save while it goes up', async () => {
    const { put, upload } = serve()
    let land = () => {}
    upload.mockImplementation((() =>
      new Promise((resolve) => {
        land = () => resolve(shot('d1', 'log.txt'))
      })) as never)
    put.mockImplementation((async () => stores(found({ rowVersion: 2 }))) as never)
    const user = open()

    await press(user, 'Finding.EditButton')
    await user.upload(await id('Finding.Files.Input'), new File(['x'], 'log.txt'))
    expect(screen.getByText('Uploading…')).toBeInTheDocument()
    expect(screen.getByTestId('Finding.SaveButton')).toBeDisabled()
    land()
    await waitFor(() => expect(screen.getByTestId('Finding.SaveButton')).toBeEnabled())
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(put.mock.calls[0][1]).toEqual(expect.objectContaining({ draftIds: ['d1'] }))
  })

  it('takes a file back out before saving, and says why one failed', async () => {
    drivingAFailedWrite()
    const { put, upload } = serve()
    upload.mockResolvedValueOnce(shot('d1', 'log.txt') as never)
    upload.mockRejectedValueOnce(new ApiError(507, 'Full'))
    put.mockImplementation((async () => stores(found({ rowVersion: 2 }))) as never)
    const user = open()

    await press(user, 'Finding.EditButton')
    const input = await id('Finding.Files.Input')
    await user.upload(input, new File(['x'], 'log.txt'))
    await user.click(await screen.findByRole('button', { name: 'Do not add log.txt' }))
    await user.upload(input, new File(['x'], 'big.txt'))
    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(screen.getByTestId('Finding.SaveButton')).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Remove big.txt' }))
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(put.mock.calls[0][1]).not.toHaveProperty('draftIds')
  })

  it('refuses a file over the limit without sending it', async () => {
    const { upload } = serve()
    const user = open()

    await press(user, 'Finding.EditButton')
    const big = new File(['x'], 'huge.mp4')
    Object.defineProperty(big, 'size', { value: 101 * 1024 * 1024 })
    await user.upload(await id('Finding.Files.Input'), big)

    expect(await screen.findByRole('alert')).toHaveTextContent('100 MB')
    expect(upload).not.toHaveBeenCalled()
  })
})

describe('files', () => {
  beforeEach(() => vi.restoreAllMocks())

  const cited = () => ({
    finding: found({ testId: 'rt4', attachments: [shot('own', 'mine.txt'), shot('run', 'run.txt')] }),
    run: aRunbookRun({ results: [aRunResult({ testId: 'rt4', attachments: [shot('run', 'run.txt')] })] }),
  })

  it('removes a file of its own and not the cited result’s', async () => {
    const { del } = serve(cited())
    del.mockImplementation((async () => {
      stores(found({ testId: 'rt4', attachments: [shot('run', 'run.txt')], rowVersion: 2 }))
    }) as never)
    const user = open()

    await user.click(await screen.findByRole('button', { name: 'Remove mine.txt' }))
    expect(screen.queryByRole('button', { name: 'Remove run.txt' })).not.toBeInTheDocument()
    await user.click(screen.getByTestId('Finding.Files.RemoveButton.Confirm'))

    await waitFor(() => expect(del).toHaveBeenCalledWith(`${BASE}/attachments/own`, expect.anything()))
    await waitFor(() => expect(screen.queryByText('mine.txt')).not.toBeInTheDocument())
  })

  it.each([
    ['a closed release', { contents: aReleaseContents({ status: 'CLOSED' }) }],
    ['a logged finding', { finding: found({ status: 'LOGGED', outcome: 'NEW_BUG', issueKey: 'DPT-31', attachments: [shot('own', 'mine.txt')] }) }],
  ])('offers no removal on %s', async (_name, change) => {
    serve({ finding: found({ attachments: [shot('own', 'mine.txt')] }), ...change })
    open()

    await id('Finding.Files')
    await facts()
    expect(screen.queryByRole('button', { name: 'Remove mine.txt' })).not.toBeInTheDocument()
  })
})

describe('owner and notes', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('assigns the finding, sending the version it read', async () => {
    const { put } = serve()
    put.mockImplementation((async () => stores(found({ owner: NORA, rowVersion: 2 }))) as never)
    const user = open()

    await screen.findByRole('option', { name: 'Nora (me)' })
    expect(screen.getByTestId('Finding.OwnerSelect')).toHaveDisplayValue('Milo')
    await user.selectOptions(screen.getByTestId('Finding.OwnerSelect'), 'u1')

    await waitFor(() => expect(screen.getByTestId('Finding.OwnerSelect')).toHaveDisplayValue('Nora (me)'))
    expect(put).toHaveBeenCalledWith(`${BASE}/owner`, { ownerId: 'u1', rowVersion: 1 }, expect.anything())
  })

  it('leaves it with nobody, and says why a refused change did not take', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(refusal(409, 'Somebody else changed this finding.', 'finding-changed'))
    const user = open()

    await screen.findByRole('option', { name: 'Nora (me)' })
    await user.selectOptions(screen.getByTestId('Finding.OwnerSelect'), '')

    expect(await screen.findByRole('alert')).toHaveTextContent('Somebody else changed this finding.')
    expect(put.mock.calls[0][1]).toEqual({ ownerId: null, rowVersion: 1 })
  })

  it('lists the notes and adds one naming a later run', async () => {
    const note = aFindingNote({ body: 'Seen on stage.', runId: 'rr3', runNumber: 3, byAssistant: true })
    const { post } = serve({
      finding: found({ notes: [note] }),
      runs: [aRunSummary({ id: 'rr3', number: 3 }), aRunSummary({ id: 'rr1', number: 1 })],
    })
    post.mockImplementation((async () => aFindingNote({ id: 'fnn2', body: 'Again.' })) as never)
    const user = open()

    const shown = await id('Finding.Note')
    expect(shown).toHaveTextContent('Seen on stage.')
    expect(shown).toHaveTextContent('with an assistant')
    expect(within(shown).getByRole('link', { name: 'Seen again in run 3' })).toBeInTheDocument()
    expect(screen.getByTestId('Finding.AddNoteButton')).toBeDisabled()

    const box = screen.getByTestId('Finding.NoteEditor')
    await user.type(box, 'Again.')
    await user.selectOptions(await id('Finding.NoteRunSelect'), 'rr3')
    expect(within(screen.getByTestId('Finding.NoteRunSelect')).queryByRole('option', { name: 'Run 1' })).not.toBeInTheDocument()
    await user.click(screen.getByTestId('Finding.AddNoteButton'))

    await waitFor(() => expect(box).toHaveValue(''))
    expect(post).toHaveBeenCalledWith(`${BASE}/notes`, { body: 'Again.', runId: 'rr3' }, expect.anything())
  })

  it('keeps a note that was refused', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(new ApiError(500, 'boom'))
    const user = open()

    const box = await id('Finding.NoteEditor')
    await user.type(box, 'Again.')
    await user.click(screen.getByTestId('Finding.AddNoteButton'))

    expect(await screen.findByRole('alert')).toBeInTheDocument()
    expect(box).toHaveValue('Again.')
    expect(post.mock.calls[0][1]).toEqual({ body: 'Again.', runId: null })
  })
})

describe('ruling, closing and reopening', () => {
  beforeEach(() => vi.restoreAllMocks())

  const question = () => found({ kind: 'QUESTION', expected: null, decidedBy: null })

  it('offers a question its ruling and no verification', async () => {
    serve({ finding: question() })
    open()

    expect(await id('Finding.RuleBugButton')).toBeEnabled()
    expect(screen.getByTestId('Finding.NotABugButton')).toBeEnabled()
    expect(screen.queryByTestId('Finding.VerifyButton')).not.toBeInTheDocument()
  })

  it('needs both what was expected and what decides it', async () => {
    const { put } = serve({ finding: question() })
    const user = open()

    await press(user, 'Finding.RuleBugButton')
    await user.click(screen.getByRole('button', { name: 'Save ruling' }))

    expect(screen.getAllByRole('alert')).toHaveLength(2)
    expect(put).not.toHaveBeenCalled()
  })

  it('shows the other change in the dialog and keeps the ruling typed', async () => {
    drivingAFailedWrite()
    const { put } = serve({ finding: question() })
    put.mockImplementationOnce((async () => {
      stores({ ...question(), actual: 'Refused now.', rowVersion: 3 })
      throw refusal(409, 'Somebody else changed this finding.', 'finding-changed')
    }) as never)
    const user = open()

    await press(user, 'Finding.RuleBugButton')
    await user.type(await textbox('Expected result'), 'It is refused.')
    await user.type(screen.getByRole('textbox', { name: 'Decided by' }), 'Ruling by Nora')
    await user.click(screen.getByRole('button', { name: 'Save ruling' }))

    const dialog = screen.getByRole('dialog')
    await waitFor(() => expect(dialog).toHaveTextContent('Refused now.'))
    expect(within(dialog).getByRole('textbox', { name: 'Expected result' })).toHaveValue('It is refused.')
  })

  it('needs a note to close as cannot reproduce, then closes', async () => {
    const { put } = serve()
    put.mockImplementation((async () =>
      stores(found({ status: 'CLOSED', closeReason: 'CANNOT_REPRODUCE', closedBy: NORA, closeNote: 'Tried twice.', rowVersion: 2 }))) as never)
    const user = open()

    await press(user, 'Finding.CloseButton')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Close as' }), 'CANNOT_REPRODUCE')
    await user.click(screen.getByRole('button', { name: 'Close finding' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Say why.')
    expect(put).not.toHaveBeenCalled()

    await user.type(screen.getByRole('textbox', { name: 'Note' }), 'Tried twice.')
    await user.click(screen.getByRole('button', { name: 'Close finding' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(put).toHaveBeenCalledWith(
      `${BASE}/closure`,
      { rowVersion: 1, reason: 'CANNOT_REPRODUCE', note: 'Tried twice.' },
      expect.anything(),
    )
    expect(await id('Finding.Outcome')).toHaveTextContent('Tried twice.')
  })

  it('closes as a duplicate of another finding, never of itself or of a duplicate', async () => {
    const { put } = serve()
    put.mockImplementation((async () =>
      stores(found({ status: 'CLOSED', closeReason: 'DUPLICATE', closedBy: NORA, duplicateOf: aFindingMark({ id: 'fn2', number: 2 }), rowVersion: 2 }))) as never)
    const user = open()

    await press(user, 'Finding.CloseButton')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Close as' }), 'DUPLICATE')
    await user.click(screen.getByRole('button', { name: 'Close finding' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Pick the finding it repeats.')

    await screen.findByRole('option', { name: 'Backend 2.4 #2 Fee is wrong' })
    expect(screen.queryByRole('option', { name: /#1 |#3 / })).not.toBeInTheDocument()
    await user.selectOptions(screen.getByRole('combobox', { name: 'Duplicate of' }), 'fn2')
    await user.click(screen.getByRole('button', { name: 'Close finding' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(put.mock.calls[0][1]).toEqual({ rowVersion: 1, reason: 'DUPLICATE', note: null, duplicateOfId: 'fn2' })
  })

  it('keeps the dialog and says why a close was refused', async () => {
    drivingAFailedWrite()
    const { put } = serve()
    put.mockRejectedValue(refusal(422, 'The finding is not open.', 'finding-not-open'))
    const user = open()

    await press(user, 'Finding.CloseButton')
    await user.type(screen.getByRole('textbox', { name: 'Note' }), 'Intended.')
    await user.click(screen.getByRole('button', { name: 'Close finding' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The finding is not open.')
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByTestId('Finding.CloseButton')).toHaveFocus()
  })

  const closed = () => found({ status: 'CLOSED', closeReason: 'CANNOT_REPRODUCE', closedBy: NORA, rowVersion: 2 })

  it('reopens a closed finding', async () => {
    const { del } = serve({ finding: closed() })
    del.mockImplementation((async () => stores(found({ rowVersion: 3 }))) as never)
    const user = open()

    await press(user, 'Finding.ReopenButton')

    expect(await id('Finding.CloseButton')).toBeInTheDocument()
    expect(del).toHaveBeenCalledWith(`${BASE}/closure?rowVersion=2`, expect.anything())
  })

  it('says why a finding could not be reopened', async () => {
    drivingAFailedWrite()
    const { del } = serve({ finding: closed() })
    del.mockRejectedValue(refusal(422, 'It cannot be reopened.', 'finding-not-open'))
    const user = open()

    await press(user, 'Finding.ReopenButton')

    expect(await screen.findByRole('alert')).toHaveTextContent('It cannot be reopened.')
  })
})

describe('a new finding', () => {
  beforeEach(() => vi.restoreAllMocks())

  it('needs a run', async () => {
    serve()
    open('new')

    expect(await id('Finding.NoRun')).toHaveTextContent('written from a run')
  })

  it('is not recorded on a closed release', async () => {
    serve({ contents: aReleaseContents({ status: 'CLOSED' }) })
    open('new?runId=rr1')

    expect(await id('Finding.ClosedBanner')).toHaveTextContent('no new finding')
    expect(screen.queryByTestId('Finding.SaveButton')).not.toBeInTheDocument()
  })

  it('cites no test the run has no result of, and takes its environment and build', async () => {
    serve()
    open('new?runId=rr1&testId=rt9')

    expect(await screen.findByText('That test has no result in run 1, so none is cited.')).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Title' })).toHaveValue('')
    expect(screen.getByRole('textbox', { name: 'Environment' })).toHaveValue('stage')
    expect(screen.getByRole('textbox', { name: 'Build' })).toHaveValue('2.4.0+318')
  })

  it('asks for a title, and sends a retry under the same intent', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValueOnce(new ApiError(500, 'boom'))
    post.mockImplementationOnce((async () => stores(found({ id: 'fn1' }))) as never)
    const user = open('new?runId=rr1')

    await press(user, 'Finding.SaveButton')
    expect(await screen.findByRole('alert')).toHaveTextContent('Give it a title.')
    expect(post).not.toHaveBeenCalled()

    await user.type(screen.getByRole('textbox', { name: 'Title' }), 'Total is wrong')
    await user.click(screen.getByTestId('Finding.SaveButton'))
    await screen.findByRole('alert')
    await user.click(screen.getByTestId('Finding.SaveButton'))

    await waitFor(() =>
      expect(screen.getByTestId('Address')).toHaveTextContent('/projects/p1/releases/rel1/findings/fn1'),
    )
    expect(post.mock.calls[0][2]?.idempotencyKey).toBe(post.mock.calls[1][2]?.idempotencyKey)
    expect(post.mock.calls[1][1]).toEqual(
      expect.objectContaining({ runId: 'rr1', testId: null, title: 'Total is wrong', foundInKey: null }),
    )
  })
})
