import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { CutPreview, PermissionKey, ReleaseContents, ReleaseIssue } from '../../api/types'
import {
  aCutPreview,
  aCutResult,
  anIssue,
  anIssueNeed,
  anIssueType,
  aNeedLink,
  aReleaseContents,
  aReleaseIssue,
  aStack,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { CutReleasePage } from './CutReleasePage'

/** Plan 041, S1 — the cut page. The journey is `CutJourneys.test.tsx`'s; these are its branches. */

const CHECKOUT = { id: 'a-chk', name: 'Checkout' }
const SHOPPERS = { id: 'u-sho', name: 'Shoppers' }

const issue = (n: number, overrides: Parameters<typeof aReleaseIssue>[0] = {}) =>
  aReleaseIssue({
    key: `ACME-${n}`,
    title: `Story ${n}`,
    areaId: CHECKOUT.id,
    audienceId: SHOPPERS.id,
    ...overrides,
  })

const contents = (issues: ReleaseIssue[], overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({ audiences: [SHOPPERS], areas: [CHECKOUT], issues, ...overrides })

let preview: CutPreview
let keys: PermissionKey[]

function serve(overrides: Partial<CutPreview> = {}, held: PermissionKey[] = MANAGER_KEYS) {
  keys = held
  preview = aCutPreview({ contents: contents([issue(1), issue(2)]), ...overrides })
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    if (path === '/releases/rel1/cut-preview') return preview
    if (/^\/projects\/p1\/stacks$/.test(path)) {
      return [aStack(), aStack({ id: 'st2', name: 'Frontend' })]
    }
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  const post = vi.spyOn(api, 'post')
  const patch = vi.spyOn(api, 'patch')
  return { get, post, patch }
}

function Address() {
  const { pathname, search } = useLocation()
  return <output data-testid="Address">{`${pathname}${search}`}</output>
}

function open(search = '') {
  render(
    <TestProviders
      client={createTestQueryClient()}
      route={`/projects/p1/releases/rel1/cut${search}`}
    >
      <Address />
      <Routes>
        <Route path="/projects/:projectId/releases/:releaseId/cut" element={<CutReleasePage />} />
        <Route path="/projects/:projectId/releases/:releaseId" element={<p>The release page</p>} />
      </Routes>
    </TestProviders>,
  )
  return userEvent.setup()
}

const confirm = () => screen.getByTestId('CutRelease.ConfirmButton')
const summary = () => screen.getByTestId('CutRelease.Summary')
const list = () => screen.getByTestId('CutRelease.IssueList')
const holdBack = (key: string) => screen.getByRole('checkbox', { name: `Hold back ${key}` })
const ready = () => screen.findByTestId('CutRelease.NextVersionInput')

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('who sees it', () => {
  it('tells a Member only a Manager cuts, and reads no preview', async () => {
    const { get } = serve({}, MEMBER_KEYS)

    open()

    expect(await screen.findByTestId('CutRelease.Refused')).toHaveTextContent('Only a Manager')
    expect(get.mock.calls.map(([path]) => path)).not.toContain('/releases/rel1/cut-preview')
  })

  it('shows a failed preview as failed, with a way to try again', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(MANAGER_KEYS, {}, 'p1')
      throw new ApiError(500, 'boom')
    }) as never)

    open()

    expect(await screen.findByTestId('CutRelease.Content.Error')).toBeInTheDocument()
    expect(screen.getByTestId('CutRelease.Content.Retry')).toBeEnabled()
  })
})

describe('what goes', () => {
  /* jsdom lays nothing out, so this is the condition and not the position (051). */
  it("keeps its bar above the phone's bottom bar wherever one is drawn", async () => {
    serve()

    open()
    await ready()

    expect(screen.getByTestId('CutRelease.Bar')).toHaveClass(
      'max-sm:[body:has([data-bottom-bar])_&]:bottom-[calc(3.5rem+1px+env(safe-area-inset-bottom))]',
    )
  })

  it('cannot be confirmed with nothing in the release', async () => {
    serve({ contents: contents([]) })

    open()
    await ready()

    expect(screen.getByTestId('CutRelease.Empty')).toHaveTextContent('Nothing to cut')
    expect(confirm()).toBeDisabled()
  })

  it('cannot be confirmed with everything held back, until one is let go again', async () => {
    serve()
    const user = open()
    await ready()

    await user.click(holdBack('ACME-1'))
    await user.click(holdBack('ACME-2'))

    expect(confirm()).toBeDisabled()
    expect(confirm()).toHaveAccessibleDescription(/everything is held back/i)

    await user.click(holdBack('ACME-2'))

    expect(confirm()).toBeEnabled()
    expect(summary()).toHaveTextContent('1 goes to testing · 1 held back')
  })

  it('counts one targeting issue in the singular', async () => {
    serve({ targetingCount: 1 })

    open()
    await ready()

    expect(summary()).toHaveTextContent('1 moves to the next release')
  })

  it('names the releases of the stack still in testing', async () => {
    serve({ inTesting: [{ releaseId: 'rel0', version: '2.3' }] })

    open()

    expect(await screen.findByTestId('CutRelease.InTesting')).toHaveTextContent(
      'Backend 2.3 is still in testing',
    )
  })

  it('marks what nobody has confirmed, and names a story’s tasks', async () => {
    serve({
      contents: contents([
        issue(1, {
          suggested: ['AREA'],
          proposedArea: 'Refunds',
          sortingPending: true,
          summary: 'Pay with a saved card',
          tasks: [{ key: 'ACME-9', title: 'Wire it', type: anIssueType({ level: 'TASK' }) }],
        }),
      ]),
    })

    open()
    await ready()

    expect(list()).toHaveTextContent('Suggested')
    expect(list()).toHaveTextContent('Proposed area: Refunds')
    expect(list()).toHaveTextContent('Waiting to be sorted')
    expect(list()).toHaveTextContent('Pay with a saved card')
    expect(list()).toHaveTextContent('With 1 task: ACME-9')
  })

  it('says a large area will split, counting only what goes', async () => {
    serve({ contents: contents([issue(1), issue(2), issue(3)], { areaLimit: 2 }) })
    const user = open()
    await ready()

    expect(list()).toHaveTextContent('Checkout will split into at least 2 parts')

    await user.click(holdBack('ACME-3'))

    expect(list()).not.toHaveTextContent('will split')
  })

  it('says nothing about parts where splitting is off', async () => {
    serve({ contents: contents([issue(1), issue(2), issue(3)], { areaLimit: null }) })

    open()
    await ready()

    expect(list()).not.toHaveTextContent('will split')
  })
})

describe('needs a look', () => {
  const untidy = () =>
    contents([issue(1), issue(2, { areaId: null }), issue(3, { audienceId: null })])

  it('counts each kind, and narrows the list to one, kept in the address', async () => {
    serve({ contents: untidy() })
    const user = open()
    await ready()

    const noArea = screen.getByTestId('CutRelease.Warning.NoArea')
    expect(noArea).toHaveTextContent('No area · 1')
    expect(screen.getByTestId('CutRelease.Warning.NoAudience')).toHaveTextContent('No audience · 1')

    await user.click(noArea)

    expect(noArea).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByTestId('Address')).toHaveTextContent('look=no-area')
    expect(screen.getByTestId('CutRelease.Filtered')).toHaveTextContent('Showing 1 of 3')
    expect(within(list()).getAllByRole('checkbox')).toHaveLength(1)
    expect(summary()).toHaveTextContent('3 go to testing')

    await user.click(noArea)

    expect(within(list()).getAllByRole('checkbox')).toHaveLength(3)
    expect(screen.getByTestId('Address')).not.toHaveTextContent('look=')
  })

  it('opens already narrowed from the address, even to nothing, so it can be cleared', async () => {
    serve({ contents: untidy() })
    const user = open('?look=unsorted')
    await ready()

    expect(within(list()).queryAllByRole('checkbox')).toHaveLength(0)

    await user.click(screen.getByTestId('CutRelease.Warning.Unsorted'))

    expect(within(list()).getAllByRole('checkbox')).toHaveLength(3)
  })

  it('says there is nothing where every issue is in order', async () => {
    serve()

    open()
    await ready()

    expect(screen.getByTestId('CutRelease.WarningList')).toHaveTextContent('Nothing.')
  })
})

describe('waiting outside the release', () => {
  const waiting = (stackId: string | null) => [
    { key: 'ACME-30', title: 'Late fix', reason: 'NEEDS_STACK' as const, stackId },
  ]

  it('adds a waiting issue of this stack and reads the list again', async () => {
    const { post, patch } = serve({ waiting: waiting('st1') })
    post.mockImplementation((async () => {
      preview = aCutPreview({ contents: contents([issue(1), issue(2), issue(30)]) })
      return anIssue({ key: 'ACME-30' })
    }) as never)
    const user = open()
    await ready()

    await user.click(screen.getByTestId('CutRelease.AddWaitingButton'))

    await waitFor(() => expect(holdBack('ACME-30')).toBeInTheDocument())
    expect(screen.queryByTestId('CutRelease.WaitingList')).not.toBeInTheDocument()
    expect(post).toHaveBeenCalledWith(
      '/issues/ACME-30/release/include',
      {},
      expect.anything(),
    )
    expect(patch).not.toHaveBeenCalled()
  })

  it('gives an issue with no stack the chosen one before including it', async () => {
    const { post, patch } = serve({ waiting: waiting(null) })
    patch.mockResolvedValue(anIssue({ key: 'ACME-30' }) as never)
    post.mockResolvedValue(anIssue({ key: 'ACME-30' }) as never)
    const user = open()
    await ready()

    const stack = screen.getByTestId('CutRelease.WaitingStackSelect')
    await waitFor(() => expect(within(stack).getAllByRole('option')).toHaveLength(2))
    expect(stack).toHaveDisplayValue('Backend')
    await user.selectOptions(stack, 'Frontend')
    await user.click(screen.getByTestId('CutRelease.AddWaitingButton'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(patch).toHaveBeenCalledWith(
      '/issues/ACME-30',
      { stackId: 'st2' },
      expect.anything(),
    )
    expect(patch.mock.invocationCallOrder[0]).toBeLessThan(post.mock.invocationCallOrder[0])
  })

  it('shows the server’s reason when the add is refused', async () => {
    drivingAFailedWrite()
    const { post } = serve({ waiting: waiting('st1') })
    post.mockRejectedValue(new ApiError(422, 'The workflow does not allow this move.'))
    const user = open()
    await ready()

    await user.click(screen.getByTestId('CutRelease.AddWaitingButton'))

    expect(await screen.findByTestId('CutRelease.WaitingError')).toHaveTextContent(
      'ACME-30: The workflow does not allow this move.',
    )
  })
})

describe('cutting', () => {
  const refusal = (status: number, detail: string, problemType: string) =>
    new ApiError(status, detail, null, null, null, null, null, null, null, problemType)

  it('sends nulls for an untouched version and no date, then goes to the release', async () => {
    const { post } = serve()
    post.mockResolvedValue(aCutResult() as never)
    const user = open()
    await ready()

    await user.click(confirm())

    expect(await screen.findByText('The release page')).toBeInTheDocument()
    expect(post).toHaveBeenCalledWith(
      '/releases/rel1/cut',
      {
        seenKeys: ['ACME-1', 'ACME-2'],
        holdBack: [],
        nextVersion: null,
        nextTargetDate: null,
      },
      expect.anything(),
    )
  })

  it('sends the target date given, and null for a version cleared out', async () => {
    const { post } = serve()
    post.mockResolvedValue(aCutResult() as never)
    const user = open()

    await user.clear(await ready())
    await user.type(screen.getByTestId('CutRelease.TargetDateInput'), '2027-01-15')
    await user.click(confirm())

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0][1]).toMatchObject({
      nextVersion: null,
      nextTargetDate: '2027-01-15',
    })
  })

  it('puts a taken version on its field and keeps what was typed', async () => {
    drivingAFailedWrite()
    const { post } = serve()
    post.mockRejectedValue(
      refusal(409, 'Backend already has a release 2.4.', 'release-version-taken'),
    )
    const user = open()
    const version = await ready()

    await user.clear(version)
    await user.type(version, '2.4')
    await user.click(confirm())

    await waitFor(() =>
      expect(version).toHaveAccessibleDescription('Backend already has a release 2.4.'),
    )
    expect(version).toHaveAttribute('aria-invalid', 'true')
    expect(version).toHaveFocus()
    expect(version).toHaveValue('2.4')
    expect(screen.queryByTestId('CutRelease.Error')).not.toBeInTheDocument()
  })

  it('shows any other refusal, and reads the preview again when the release is empty now', async () => {
    drivingAFailedWrite()
    const { post, get } = serve()
    post.mockRejectedValue(refusal(422, 'There is nothing to cut.', 'release-empty'))
    const user = open()
    await ready()
    const reads = () => get.mock.calls.filter(([path]) => path === '/releases/rel1/cut-preview')

    await user.click(confirm())

    expect(await screen.findByTestId('CutRelease.Error')).toHaveTextContent(
      'There is nothing to cut.',
    )
    await waitFor(() => expect(reads()).toHaveLength(2))
    expect(screen.queryByTestId('CutRelease.Changed')).not.toBeInTheDocument()
  })
})

/** Plan 042, S3 — the branches the journeys (`NeedsJourneys.test.tsx`) do not walk. */
describe('needs and a joint cut', () => {
  const web = (overrides: Parameters<typeof aNeedLink>[0] = {}) =>
    aNeedLink({
      key: 'ACME-1',
      stack: { id: 'st1', name: 'Backend' },
      releaseId: 'rel1',
      version: '2.4',
      ...overrides,
    })
  const mobile = (overrides: Parameters<typeof aNeedLink>[0] = {}) =>
    aNeedLink({
      key: 'ACME-7',
      title: 'Push notice',
      stack: { id: 'st3', name: 'Mobile' },
      releaseId: 'rel3',
      version: '1.2',
      ...overrides,
    })
  const loose = { stage: 'NOT_IN_RELEASE', releaseId: null, version: null } as const
  const needs = (needed = mobile()) => [anIssueNeed({ issue: web(), needs: needed })]

  const mobilePreview = () =>
    aCutPreview({
      contents: aReleaseContents({
        releaseId: 'rel3',
        stackId: 'st3',
        stackName: 'Mobile',
        version: '1.2',
        issues: [issue(7), issue(8)],
      }),
      nextVersion: '1.3',
      needs: needs(),
    })

  /** Both releases' previews; `mobileRead` answers the added one's. */
  function serveJoint(mobileRead: () => Promise<CutPreview> = async () => mobilePreview()) {
    const served = serve({ needs: needs() })
    const read = served.get.getMockImplementation()!
    served.get.mockImplementation((async (path: string) =>
      path === '/releases/rel3/cut-preview' ? mobileRead() : read(path)) as never)
    return served
  }

  const ack = () => screen.getByRole('checkbox', { name: 'Cut without them' })
  const needsList = () => screen.getByTestId('CutRelease.NeedsList')
  const mobileReads = (get: ReturnType<typeof serve>['get']) =>
    get.mock.calls.filter(([path]) => path === '/releases/rel3/cut-preview')

  async function addMobile(user: ReturnType<typeof open>) {
    await user.click(await screen.findByRole('button', { name: 'Cut Mobile 1.2 too' }))
    await screen.findByRole('checkbox', { name: 'Hold back ACME-7' })
  }

  it.each([
    ['has no stack', mobile({ ...loose, stack: null, mergeWaiting: 'NEEDS_STACK' })],
    ['not merged yet', mobile(loose)],
  ])('offers nothing for a needed issue that %s', async (why, needed) => {
    serve({ needs: needs(needed) })

    open()
    await ready()

    expect(needsList()).toHaveTextContent(why)
    expect(within(needsList()).queryByRole('button')).not.toBeInTheDocument()
    expect(confirm()).toBeDisabled()
    expect(confirm()).toHaveAccessibleDescription(/something needed is not in this cut/i)
  })

  it('unticks Cut without them when a pair appears that was not on screen', async () => {
    serve({
      needs: [
        ...needs(),
        anIssueNeed({ issue: web({ key: 'ACME-2' }), needs: web({ key: 'ACME-1' }) }),
      ],
    })
    const user = open()
    await ready()

    await user.click(ack())
    expect(confirm()).toBeEnabled()

    await user.click(holdBack('ACME-1'))

    expect(needsList()).toHaveTextContent('held back')
    expect(ack()).not.toBeChecked()
    expect(confirm()).toBeDisabled()
  })

  it('counts each release, and names the one with nothing left to cut', async () => {
    serveJoint()
    const user = open()
    await addMobile(user)

    await user.click(holdBack('ACME-7'))
    await user.click(holdBack('ACME-8'))

    expect(screen.getAllByTestId('CutRelease.Summary').map((line) => line.textContent)).toEqual([
      expect.stringContaining('Backend 2.4: 2 go to testing · 0 held back'),
      expect.stringContaining('Mobile 1.2: 0 go to testing · 2 held back'),
    ])
    expect(confirm()).toHaveAccessibleDescription(
      'Mobile 1.2: Everything is held back, so there is nothing to cut.',
    )
    expect(confirm()).toBeDisabled()
  })

  it('moves focus to the release it adds, and forgets its choices when it is removed', async () => {
    serveJoint()
    const user = open()
    await addMobile(user)
    expect(screen.getByRole('region', { name: 'Mobile 1.2' })).toHaveFocus()
    await user.click(holdBack('ACME-8'))

    await user.click(screen.getByRole('button', { name: 'Remove Mobile 1.2 from this cut' }))
    await addMobile(user)

    expect(holdBack('ACME-8')).not.toBeChecked()
  })

  it('cannot be confirmed while an added release is still loading', async () => {
    serveJoint(() => new Promise<CutPreview>(() => {}))
    const user = open()
    await ready()
    await user.click(ack())
    expect(confirm()).toBeEnabled()

    await user.click(screen.getByRole('button', { name: 'Cut Mobile 1.2 too' }))

    expect(await screen.findByTestId('CutRelease.AddedRelease.Loading')).toBeInTheDocument()
    expect(confirm()).toBeDisabled()
  })

  it('shows an added release that failed to load as failed, and lets it be removed', async () => {
    drivingAFailedRead()
    serveJoint(async () => {
      throw new ApiError(500, 'boom')
    })
    const user = open()
    await ready()
    await user.click(ack())

    await user.click(screen.getByRole('button', { name: 'Cut Mobile 1.2 too' }))

    expect(await screen.findByTestId('CutRelease.AddedRelease.Error')).toBeInTheDocument()
    expect(confirm()).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Remove Mobile 1.2 from this cut' }))

    expect(screen.queryByTestId('CutRelease.AddedRelease.Error')).not.toBeInTheDocument()
    expect(confirm()).toBeEnabled()
  })

  it.each([
    ['release-needs-unmet', 'Something needed is not in this cut. Check the list, then cut again.'],
    ['release-changed', 'Mobile 1.2 changed. Check the lists, then cut again.'],
  ])('keeps the added release and its ticks after %s, and reads it again', async (type, said) => {
    drivingAFailedWrite()
    const { post, get } = serveJoint()
    post.mockRejectedValue(
      new ApiError(409, 'Mobile 1.2 changed.', null, null, null, null, null, null, null, type),
    )
    const user = open()
    await addMobile(user)
    await user.click(holdBack('ACME-8'))

    await user.click(confirm())

    expect(await screen.findByTestId('CutRelease.Changed')).toHaveTextContent(said)
    await waitFor(() => expect(mobileReads(get)).toHaveLength(2))
    expect(holdBack('ACME-8')).toBeChecked()
  })

  it.each([
    [
      'a taken version',
      new ApiError(
        409,
        'Mobile already has a release 1.3.',
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        'release-version-taken',
      ),
      'Mobile already has a release 1.3.',
    ],
    [
      'a refused field',
      new ApiError(400, 'Invalid.', { nextVersion: ['Mobile: too long.'] }),
      'Mobile: too long.',
    ],
  ])('says %s of a joint cut beside the button, not on one field', async (_, refused, said) => {
    drivingAFailedWrite()
    const { post } = serveJoint()
    post.mockRejectedValue(refused)
    const user = open()
    await addMobile(user)

    await user.click(confirm())

    expect(await screen.findByTestId('CutRelease.Error')).toHaveTextContent(said)
    expect(screen.getAllByTestId('CutRelease.NextVersionInput')[0]).not.toHaveAttribute(
      'aria-invalid',
    )
  })

  it('shows why a needed issue could not be added to its release', async () => {
    drivingAFailedWrite()
    const { post } = serve({
      needs: needs(mobile({ ...loose, mergeWaiting: 'MOVE_NOT_ALLOWED' })),
    })
    post.mockRejectedValue(new ApiError(422, 'The workflow does not allow this move.'))
    const user = open()
    await ready()

    await user.click(screen.getByRole('button', { name: 'Add ACME-7 to release' }))

    expect(await screen.findByTestId('CutRelease.NeedsError')).toHaveTextContent(
      'ACME-7: The workflow does not allow this move.',
    )
  })
})
