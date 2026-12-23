import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseIssue, TestVerdict } from '../../api/types'
import { anAssistStatus, aReleaseContents, aReleaseIssue, aReleaseIssueCases, aTestVerdict, aTestVerdictSummary, aUserRef, anAttachment } from '../../test/fixtures'
import { aFile, holdUploads, pasteFiles } from '../../test/files'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { VerdictDrawer, type VerdictDrawerProps } from './VerdictDrawer'

/** Plan 043, S2 — the drawer's branches. The journeys are `TestingJourneys.test.tsx`'s. */

const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const PASSED = aTestVerdictSummary({ id: 'ck1', result: 'PASS', recordedBy: MILO })
const ISSUE = aReleaseIssue({ key: 'SHP-1', title: 'Saved card' })

let history: TestVerdict[]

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
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
    if (path === '/releases/rel1/issues/SHP-1/verdicts') return history
    if (path === '/releases/rel1/issues/SHP-1/cases') return aReleaseIssueCases()
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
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
