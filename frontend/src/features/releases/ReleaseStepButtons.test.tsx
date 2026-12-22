import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, ReleaseContents } from '../../api/types'
import { aCarriedIssue, aReleaseContents, aSmokeTest, aTestVerdictSummary } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { CarriedList } from './CarriedList'
import { ReleaseStepButtons } from './ReleaseStepButtons'

/** Plan 043, S1 — which steps a release offers, undoing production, and the carried list. */

const AT = '2026-12-22T09:00:00Z'
const cut = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({ status: 'CUT', productionAt: AT, ...overrides })

let keys: PermissionKey[]

function open(contents: ReleaseContents) {
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <ReleaseStepButtons projectId="p1" contents={contents} fallback={{ current: null }} />
    </TestProviders>,
  )
  return { user: userEvent.setup() }
}

const offered = () => screen.queryAllByRole('button').map((button) => button.textContent)

beforeEach(() => {
  vi.restoreAllMocks()
  keys = MEMBER_KEYS
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

describe('the steps offered', () => {
  it.each<[string, Partial<ReleaseContents>, string[]]>([
    ['cut', { productionAt: null }, ['Mark in production']],
    ['in production', {}, ['Record smoke test', 'Close release', 'Undo production']],
    ['closed', { status: 'CLOSED' }, []],
  ])('for a release %s', (_, overrides, expected) => {
    open(cut(overrides))

    expect(offered()).toEqual(expected)
  })

  it('are disabled without project:contribute', async () => {
    keys = []
    open(cut({ smokeTest: aSmokeTest() }))

    await vi.waitFor(() =>
      expect(screen.getByRole('button', { name: 'Close release' })).toBeDisabled(),
    )
  })

  it('gives the focus back to Undo production on Cancel, having written nothing', async () => {
    const del = vi.spyOn(api, 'del')
    const { user } = open(cut())
    const undo = await screen.findByRole('button', { name: 'Undo production' })
    await vi.waitFor(() => expect(undo).toBeEnabled())

    await user.click(undo)
    await user.click(screen.getByTestId('ReleaseStep.Undo.Cancel'))

    await vi.waitFor(() => expect(undo).toHaveFocus())
    expect(del).not.toHaveBeenCalled()
  })

  it('confirms before undoing production, and shows why it was refused', async () => {
    drivingAFailedWrite()
    const del = vi
      .spyOn(api, 'del')
      .mockRejectedValue(new ApiError(422, 'The release is closed.'))
    const { user } = open(cut())

    await user.click(await screen.findByRole('button', { name: 'Undo production' }))
    expect(del).not.toHaveBeenCalled()
    await user.click(screen.getByTestId('ReleaseStep.Undo.Submit'))

    expect(await screen.findByTestId('ReleaseStep.Undo.Failed')).toHaveTextContent(
      'The release is closed.',
    )
  })
})

describe('the carried list', () => {
  const show = (carried: Parameters<typeof CarriedList>[0]['carried']) =>
    render(
      <TestProviders client={createTestQueryClient()}>
        <CarriedList projectId="p1" carried={carried} />
      </TestProviders>,
    )

  it('names each issue, its verdict and where it went', () => {
    show([aCarriedIssue({ key: 'SHP-5', version: '2.5.0', verdict: aTestVerdictSummary({ result: 'FAIL' }) })])

    expect(screen.getByTestId('ReleaseContents.CarriedList')).toHaveTextContent(
      /SHP-5.*Failed.*Screen checked.*now in 2\.5\.0/,
    )
  })

  it('is absent when nothing was carried', () => {
    show([])

    expect(screen.queryByTestId('ReleaseContents.CarriedList')).not.toBeInTheDocument()
  })
})
