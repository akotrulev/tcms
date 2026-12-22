import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { ReleaseContents, SmokeTest } from '../../api/types'
import { aReleaseContents, aSmokeTest, aUserRef, anAttachment } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { SmokeTestDrawer } from './SmokeTestDrawer'

/** Plan 043, S2 — the smoke test drawer's branches. */

const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const THEIRS = aSmokeTest({ id: 'ck2', result: 'FAIL', note: 'Login is down', recordedBy: MILO })
const CUT = aReleaseContents({ status: 'CUT', productionAt: '2026-12-22T09:00:00Z' })

let history: SmokeTest[]

function open(contents: ReleaseContents = CUT) {
  const onClose = vi.fn()
  const client = createTestQueryClient()
  const drawer = (current: ReleaseContents) => (
    <TestProviders client={client} userId={MILO.id}>
      <SmokeTestDrawer projectId="p1" contents={current} onClose={onClose} opener={null} />
    </TestProviders>
  )
  const view = render(drawer(contents))
  return {
    onClose,
    user: userEvent.setup(),
    reread: (current: ReleaseContents) => view.rerender(drawer(current)),
  }
}

const radio = (name: string) => screen.getByRole('radio', { name })
const note = () => screen.getByRole('textbox', { name: 'Note' })
const save = () => screen.getByRole('button', { name: 'Save' })

beforeEach(() => {
  vi.restoreAllMocks()
  history = []
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS, {}, 'p1')
    if (path === '/releases/rel1/smoke-tests') return history
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

describe('the smoke test drawer', () => {
  it('needs a note for a failure', async () => {
    const { user } = open()

    await user.click(radio('Failed'))

    expect(save()).toBeDisabled()
    expect(screen.getByText('Say why in the note.')).toBeInTheDocument()
  })

  it('replaces the one the person saw', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(aSmokeTest() as never)
    const { user, onClose } = open({ ...CUT, smokeTest: aSmokeTest({ id: 'ck1' }) })

    await user.click(radio('Passed'))
    await user.click(save())

    expect(post.mock.calls[0]?.slice(0, 2)).toEqual([
      '/releases/rel1/smoke-tests',
      { result: 'PASS', note: null, replaces: 'ck1' },
    ])
    expect(onClose).toHaveBeenCalled()
  })

  it('shows somebody else’s, keeps what was typed and replaces theirs next', async () => {
    drivingAFailedWrite()
    const post = vi
      .spyOn(api, 'post')
      .mockRejectedValueOnce(
        new ApiError(409, 'Changed.', null, null, null, null, null, null, null, 'check-changed'),
      )
      .mockResolvedValue(aSmokeTest() as never)
    const { user, reread } = open()
    await user.click(radio('Passed'))
    await user.type(note(), 'Fine here')
    await user.click(save())
    reread({ ...CUT, smokeTest: THEIRS })

    expect(await screen.findByTestId('Verdict.Changed')).toHaveTextContent(
      'Milo recorded Failed while you were here.',
    )
    expect(note()).toHaveValue('Fine here')
    await user.click(save())
    expect(post.mock.calls[1]?.[1]).toEqual({ result: 'PASS', note: 'Fine here', replaces: 'ck2' })
  })

  it('shows another refusal under the note', async () => {
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(422, 'Not in production.'))
    const { user, onClose } = open()

    await user.click(radio('Passed'))
    await user.click(save())

    expect(await screen.findByRole('alert')).toHaveTextContent('Not in production.')
    expect(onClose).not.toHaveBeenCalled()
  })

  it('lets its uploader remove a file from an earlier one', async () => {
    history = [
      aSmokeTest({
        id: 'ck1',
        note: '[log.txt](attachment:att1)',
        attachments: [anAttachment({ id: 'att1', filename: 'log.txt', uploadedBy: MILO })],
      }),
    ]
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    const { user } = open()

    await user.click(await screen.findByRole('button', { name: 'Remove log.txt' }))
    await user.click(screen.getByRole('button', { name: 'Remove file' }))

    expect(del.mock.calls[0]?.[0]).toBe('/releases/rel1/smoke-tests/ck1/attachments/att1')
  })
})
