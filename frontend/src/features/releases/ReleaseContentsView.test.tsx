import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useLocation } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { PermissionKey, ReleaseContents } from '../../api/types'
import {
  aCaseCounts,
  aCaseSuggestionRequest,
  aNeedLink,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  aPackWriteResult,
  aRun,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aRunMark,
  aSmokeTest,
  aTestVerdictSummary,
  anIssueType,
  aUserRef,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { ReleaseContentsView } from './ReleaseContentsView'

/** Plan 041, S2 — the view's branches. The journeys are `CutJourneys.test.tsx`'s. */

const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })
const GONE = aUserRef({ id: 'u9', displayName: 'Gil' })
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

const cut = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({
    status: 'CUT',
    audiences: [SHOPPERS],
    areas: [CHECKOUT],
    releaseAreas: [aReleaseArea({ areaId: CHECKOUT.id, owner: NORA })],
    issues: [issue(1), issue(2)],
    ...overrides,
  })

const split = () =>
  cut({
    releaseAreas: [
      aReleaseArea({ areaId: CHECKOUT.id, part: 1, owner: NORA, name: 'Cards' }),
      aReleaseArea({ areaId: CHECKOUT.id, part: 2 }),
    ],
    issues: [issue(1), issue(2, { part: 2 })],
  })

let contents: ReleaseContents

function serve(served: ReleaseContents = cut(), keys: PermissionKey[] = MEMBER_KEYS) {
  contents = served
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    if (path === '/releases/rel1/contents') return contents
    if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
    if (/^\/projects\/p1\/members$/.test(path)) return [MILO, NORA]
    if (/^\/releases\/rel1\/issues\/ACME-\d+\/verdicts$/.test(path)) return []
    if (/^\/releases\/rel1\/issues\/ACME-\d+\/cases$/.test(path)) return aReleaseIssueCases()
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  return vi.spyOn(api, 'put')
}

function Address() {
  return <output data-testid="Address">{useLocation().search}</output>
}

function open(search = '') {
  render(
    <TestProviders
      client={createTestQueryClient()}
      route={`/projects/p1/releases/rel1${search}`}
      userId={MILO.id}
    >
      <Address />
      <ReleaseContentsView projectId="p1" releaseId="rel1" />
    </TestProviders>,
  )
  return userEvent.setup()
}

const rows = () => screen.queryAllByTestId('ReleaseContents.IssueRow')
const loaded = () => screen.findAllByTestId('ReleaseContents.IssueRow')
const owners = () => screen.getAllByTestId('ReleaseContents.OwnerSelect')
const partNames = () => screen.getAllByTestId('ReleaseContents.PartNameInput')
const refused = (status: number, detail: string) => new ApiError(status, detail)

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('what a row shows', () => {
  it('shows the assignee, the suggested and proposed-area marks, and tasks behind a button', async () => {
    serve(
      cut({
        issues: [
          issue(1, {
            assignee: NORA,
            suggested: ['SUMMARY'],
            proposedArea: 'Refunds',
            tasks: [{ key: 'ACME-9', title: 'Wire it up', type: anIssueType({ level: 'TASK' }) }],
          }),
          issue(2),
        ],
      }),
    )
    const user = open()

    const [first, second] = await loaded()

    expect(first).toHaveTextContent('Assignee: Nora')
    expect(first).toHaveTextContent('Suggested')
    expect(first).toHaveTextContent('Proposed area: Refunds')
    expect(second).toHaveTextContent('Assignee: Unassigned')
    expect(first).not.toHaveTextContent('Wire it up')
    await user.click(within(first).getByRole('button', { name: '1 task' }))
    expect(first).toHaveTextContent('Wire it up')
    await user.click(within(first).getByRole('button', { name: '1 task' }))
    expect(first).not.toHaveTextContent('Wire it up')
  })

  it('collapses an audience and opens it again', async () => {
    serve()
    const user = open()
    await loaded()
    const toggle = screen.getByRole('button', { name: /Shoppers · 2/ })

    await user.click(toggle)

    expect(toggle).toHaveAttribute('aria-expanded', 'false')
    expect(rows()).toHaveLength(0)
    await user.click(toggle)
    expect(rows()).toHaveLength(2)
  })
})

describe('the states of the region', () => {
  it('keeps the filters on screen when the read fails', async () => {
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(refused(500, 'boom'))
    open()

    expect(await screen.findByTestId('ReleaseContents.Content.Error')).toBeInTheDocument()
    expect(screen.getByTestId('ReleaseContents.SearchInput')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.Total')).not.toBeInTheDocument()
  })

  it('says so when the release holds no issue', async () => {
    serve(cut({ issues: [], releaseAreas: [] }))
    open()

    expect(await screen.findByTestId('ReleaseContents.Empty')).toHaveTextContent('No issue is in this release.')
  })

  it('counts what the filters let through, and clears them all', async () => {
    serve()
    const user = open('?q=story+2&audience=u-sho')

    await waitFor(() => expect(screen.getByTestId('ReleaseContents.Total')).toHaveTextContent('1 of 2 issues'))
    await user.type(screen.getByTestId('ReleaseContents.SearchInput'), 'x')
    await user.click(screen.getByTestId('ReleaseContents.Clear'))

    expect(screen.getByTestId('Address')).toBeEmptyDOMElement()
    expect(screen.getByTestId('ReleaseContents.Total')).toHaveTextContent('2 issues')
  })

  it('takes a filter out of the address when it is set back to all', async () => {
    serve()
    const user = open('?area=a-chk')
    await loaded()

    await user.selectOptions(screen.getByTestId('ReleaseContents.AreaFilter'), 'All areas')

    expect(screen.getByTestId('Address')).toBeEmptyDOMElement()
  })

  it('names the No audience and No area choices only when something has none', async () => {
    serve(cut({ issues: [issue(1, { areaId: null, audienceId: null })] }))
    open()
    await loaded()

    expect(screen.getByRole('option', { name: 'No audience' })).toBeInTheDocument()
    expect(screen.getByRole('option', { name: 'No area' })).toBeInTheDocument()
  })

  it('shows an owner the address names but the page does not know as someone else', async () => {
    serve()
    open('?owner=u-who')

    expect(await screen.findByText('No issue matches')).toBeInTheDocument()
    expect(screen.getByTestId('ReleaseContents.OwnerFilter')).toHaveDisplayValue('Someone else')
  })
})

describe('a closed release', () => {
  it('names the owner and the part, with no control to change either', async () => {
    serve({ ...split(), status: 'CLOSED' })
    open()
    await loaded()

    const [first, second] = screen.getAllByTestId('ReleaseContents.AreaGroup')

    expect(first).toHaveTextContent('Cards')
    expect(first).toHaveTextContent('Owner: Nora')
    expect(second).toHaveTextContent('Owner: Nobody')
    expect(screen.queryByTestId('ReleaseContents.OwnerSelect')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.PartNameInput')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.MoveToPartMenu')).not.toBeInTheDocument()
  })
})

describe('owners and part names', () => {
  it('offers an owner on a cut release that has no release areas', async () => {
    const put = serve(cut({ releaseAreas: [] }))
    put.mockResolvedValue(aReleaseArea({ areaId: CHECKOUT.id, owner: MILO }) as never)
    const user = open()
    await loaded()
    await waitFor(() => expect(owners()[0]).toBeEnabled())
    expect(owners()).toHaveLength(1)
    expect(screen.queryByTestId('ReleaseContents.PartNameInput')).not.toBeInTheDocument()

    await user.selectOptions(owners()[0], 'Me')

    expect(put).toHaveBeenCalledWith(
      '/releases/rel1/areas',
      { areaId: CHECKOUT.id, part: 1, ownerId: MILO.id, name: null },
      expect.anything(),
    )
  })

  it('clears an owner, keeping somebody who left the project named until then', async () => {
    const put = serve(cut({ releaseAreas: [aReleaseArea({ areaId: CHECKOUT.id, owner: GONE })] }))
    put.mockResolvedValue(aReleaseArea({ areaId: CHECKOUT.id }) as never)
    const user = open()
    await loaded()
    await waitFor(() => expect(owners()[0]).toBeEnabled())
    expect(owners()[0]).toHaveDisplayValue('Gil')

    await user.selectOptions(owners()[0], 'Nobody')

    expect(put).toHaveBeenCalledWith(
      '/releases/rel1/areas',
      { areaId: CHECKOUT.id, part: 1, ownerId: null, name: null },
      expect.anything(),
    )
  })

  it('saves a part name on leaving the field, with the part’s owner', async () => {
    const put = serve(split())
    put.mockResolvedValue(aReleaseArea({ areaId: CHECKOUT.id }) as never)
    const user = open()
    await loaded()
    await waitFor(() => expect(partNames()[0]).toBeEnabled())

    await user.clear(partNames()[0])
    await user.type(partNames()[0], '  Card flows  ')
    await user.tab()

    expect(put).toHaveBeenCalledWith(
      '/releases/rel1/areas',
      { areaId: CHECKOUT.id, part: 1, ownerId: NORA.id, name: 'Card flows' },
      expect.anything(),
    )
  })

  it('sends nothing for a name left as it was or given up with Escape', async () => {
    const put = serve(split())
    const user = open()
    await loaded()
    await waitFor(() => expect(partNames()[0]).toBeEnabled())

    await user.type(partNames()[0], ' {Enter}')
    await user.type(partNames()[0], 'x{Escape}')
    await user.tab()

    expect(partNames()[0]).toHaveValue('Cards')
    expect(put).not.toHaveBeenCalled()
  })

  it('keeps a refused name typed, under the server’s sentence', async () => {
    drivingAFailedWrite()
    const put = serve(split())
    put.mockRejectedValue(refused(422, 'This release is closed.'))
    const user = open()
    await loaded()
    await waitFor(() => expect(partNames()[1]).toBeEnabled())

    await user.type(partNames()[1], 'Refunds{Enter}')

    expect(await screen.findByRole('alert')).toHaveTextContent('This release is closed.')
    expect(partNames()[1]).toHaveValue('Refunds')
  })

  it('disables every control without `project:contribute`, rather than hiding it', async () => {
    serve(split(), ['project:read'])
    open()
    await loaded()

    await waitFor(() => expect(owners()[0]).toBeDisabled())
    expect(partNames()[0]).toBeDisabled()
    expect(screen.getAllByTestId('ReleaseContents.MoveToPartMenu')[0]).toBeDisabled()
  })
})

describe('moving between parts', () => {
  const menuOf = (key: string) => screen.getByRole('button', { name: `Move to part: ${key}` })

  it('offers the area’s other parts and a new one, and keeps the focus on the moved row', async () => {
    const put = serve(split())
    put.mockImplementation((async () => {
      contents = { ...contents, issues: [issue(1, { part: 2 }), issue(2, { part: 2 })] }
      return contents
    }) as never)
    const user = open()
    await loaded()
    await waitFor(() => expect(menuOf('ACME-1')).toBeEnabled())

    await user.click(menuOf('ACME-1'))
    expect((await screen.findAllByRole('menuitem')).map((item) => item.textContent)).toEqual([
      'Part 2',
      'New part',
    ])
    await user.click(screen.getByRole('menuitem', { name: 'Part 2' }))

    await waitFor(() => expect(menuOf('ACME-1')).toHaveFocus())
    expect(put).toHaveBeenCalledWith('/releases/rel1/issues/ACME-1/part', { part: 2 }, expect.anything())
  })

  it('makes a new part one above the highest', async () => {
    const put = serve(split())
    put.mockResolvedValue(split() as never)
    const user = open()
    await loaded()
    await waitFor(() => expect(menuOf('ACME-1')).toBeEnabled())

    await user.click(menuOf('ACME-1'))
    await user.click(await screen.findByRole('menuitem', { name: 'New part' }))

    expect(put).toHaveBeenCalledWith('/releases/rel1/issues/ACME-1/part', { part: 3 }, expect.anything())
  })

  it('shows a refused move where it was asked for', async () => {
    drivingAFailedWrite()
    const put = serve()
    put.mockRejectedValue(refused(403, 'You no longer have access to this project.'))
    const user = open()
    await loaded()
    await waitFor(() => expect(menuOf('ACME-1')).toBeEnabled())

    await user.click(menuOf('ACME-1'))
    await user.click(await screen.findByRole('menuitem', { name: 'New part' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('You no longer have access to this project.')
    expect(rows()).toHaveLength(2)
  })
})

describe('needs on a row (plan 042, AC13)', () => {
  it('shows each need with where it stands, and marks only the behind one', async () => {
    serve(
      cut({
        issues: [
          issue(1, {
            needs: [
              aNeedLink({ key: 'API-7', version: '2.5.0', behind: true }),
              aNeedLink({ key: 'API-8', stage: 'CUT', version: '2.4.0' }),
            ],
          }),
        ],
      }),
    )
    open()
    await loaded()

    const [behind, onTime] = screen.getAllByTestId('ReleaseContents.NeedMark')

    expect(behind).toHaveTextContent('Needs API-7In Backend 2.5.0behind')
    expect(onTime).toHaveTextContent('Needs API-8In testing in Backend 2.4.0')
    expect(onTime).not.toHaveTextContent('behind')
  })

  it('shows a task’s needs on its line once the tasks are open', async () => {
    const task = { key: 'ACME-9', title: 'Wire it up', type: anIssueType({ level: 'TASK' }) }
    serve(cut({ issues: [issue(1, { tasks: [{ ...task, needs: [aNeedLink({ key: 'API-9' })] }] })] }))
    const user = open()
    await loaded()
    expect(screen.queryByTestId('ReleaseContents.NeedMark')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: '1 task' }))

    expect(screen.getByTestId('ReleaseContents.NeedMark')).toHaveTextContent('Needs API-9')
  })
})

describe('testing a cut release', () => {
  const failed = () =>
    issue(1, {
      testState: 'FAILED',
      verdict: aTestVerdictSummary({ id: 'ck1', result: 'FAIL', recordedBy: NORA }),
    })
  const chip = () => screen.getAllByTestId('ReleaseContents.ResultChip')[0]

  it('shows the new result while saving, and takes it back when the server refuses', async () => {
    drivingAFailedWrite()
    const put = serve()
    let refuse: (error: unknown) => void = () => {}
    put.mockImplementation((() => new Promise((_resolve, reject) => (refuse = reject))) as never)
    const user = open()
    await loaded()
    await user.click(screen.getByRole('button', { name: 'Record verdict: ACME-1' }))
    await user.click(screen.getByRole('radio', { name: 'Passed' }))
    await user.click(screen.getByRole('radio', { name: 'API only' }))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(chip()).toHaveTextContent('Passed'))
    expect(rows()[0]).toHaveTextContent('Saving…')
    refuse(refused(422, 'The release is closed.'))
    expect(await screen.findByText('The release is closed.')).toBeInTheDocument()
    expect(chip()).toHaveTextContent('To test')
  })

  it('keeps the focus on the list when a saved verdict filters its row away', async () => {
    const put = serve()
    put.mockImplementation((async () => {
      contents = cut({ issues: [issue(1, { testState: 'PASSED' }), issue(2)] })
      return contents.issues[0]
    }) as never)
    const user = open('?result=TO_TEST')
    await loaded()
    await user.click(screen.getByRole('button', { name: 'Record verdict: ACME-1' }))
    await user.click(screen.getByRole('radio', { name: 'Passed' }))
    await user.click(screen.getByRole('radio', { name: 'API only' }))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.getByTestId('ReleaseContents')).toHaveFocus())
    expect(rows()).toHaveLength(1)
  })

  it('marks an issue must-test at once, and unmarks it when the server refuses', async () => {
    drivingAFailedWrite()
    serve()
    let refuse: (error: unknown) => void = () => {}
    vi.spyOn(api, 'patch').mockImplementation(
      (() => new Promise((_resolve, reject) => (refuse = reject))) as never,
    )
    const user = open()
    await loaded()
    const toggle = () => screen.getByRole('checkbox', { name: 'Must test: ACME-1' })

    await user.click(toggle())

    await waitFor(() => expect(toggle()).toBeChecked())
    refuse(refused(403, 'No.'))
    await waitFor(() => expect(toggle()).not.toBeChecked())
  })

  it('filters to a person from By person, and back on a second press', async () => {
    serve()
    const user = open()
    await loaded()
    const nora = () =>
      within(screen.getByTestId('ReleaseContents.ByPerson')).getByRole('button', { name: 'Nora' })

    await user.click(nora())

    expect(nora()).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByTestId('Address')).toHaveTextContent(`owner=${NORA.id}`)
    await user.click(nora())
    expect(screen.getByTestId('Address')).not.toHaveTextContent('owner=')
  })

  it('ignores a state or result the address makes up', async () => {
    serve()
    open('?state=DONE&result=toString&mustTest=yes')

    expect(await loaded()).toHaveLength(2)
  })

  it.each([
    ['on a closed release', 'CLOSED', issue(1, { mustTest: true }), 'Must test'],
    [
      'through a task on a cut one',
      'CUT',
      issue(1, {
        tasks: [{ key: 'ACME-9', title: 'Wire', type: anIssueType(), mustTest: true }],
      }),
      'Must test: a task',
    ],
  ] as const)('marks a must-test issue %s', async (_when, status, row, mark) => {
    serve(cut({ status, issues: [{ ...row, testState: 'PASSED' }] }))
    open()
    await loaded()

    expect(rows()[0]).toHaveTextContent(mark)
  })

  it('names what blocks the close, and copies nothing when no key qualifies', async () => {
    serve(cut({ issues: [{ ...failed(), mustTest: true }] }))
    const user = open()
    await loaded()
    await user.click(screen.getByRole('button', { name: 'Copy failed' }))

    await user.click(screen.getByRole('button', { name: 'Copy passed' }))

    expect(screen.getByTestId('ReleaseContents.Blocking')).toHaveTextContent('ACME-1')
    expect(await navigator.clipboard.readText()).toBe('ACME-1')
  })

  it.each([
    [null, 'Smoke test: not recorded'],
    [aSmokeTest({ result: 'FAIL', recordedBy: MILO }), 'Smoke test: Failed by Milo'],
  ])('shows the smoke test once in production: %#', async (smokeTest, said) => {
    serve(cut({ productionAt: '2026-12-22T09:00:00Z', smokeTest }))
    open()
    await loaded()

    expect(screen.getByTestId('ReleaseContents.SmokeTest')).toHaveTextContent(said)
  })

  it('offers no testing on a closed release, whose results stay', async () => {
    serve(cut({ status: 'CLOSED', issues: [failed()] }))
    open()
    await loaded()

    expect(chip()).toHaveTextContent('Failed')
    expect(screen.queryByTestId('ReleaseContents.RecordButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.MustTestToggle')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.StartTestingButton')).not.toBeInTheDocument()
  })

  it('shows no testing at all on a release closed by import', async () => {
    serve(cut({ status: 'CLOSED' }))
    open()
    await loaded()

    expect(screen.queryByTestId('ReleaseContents.Counts')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.ResultChip')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.ResultFilter')).not.toBeInTheDocument()
  })

  it('says a needed issue failed testing', async () => {
    serve(cut({ issues: [issue(1, { needs: [aNeedLink({ failed: true })] })] }))
    open()

    expect(await screen.findByTestId('ReleaseContents.NeedMark')).toHaveTextContent('failed testing')
  })
})

describe('writing sheets from the page (044, S1)', () => {
  const job = anAiJob({
    kind: 'pack.write',
    subjectId: 'rel1',
    subjectKey: `${CHECKOUT.id}:1`,
    waitingReason: 'NEEDS_A_PERSON',
  })

  /** AI on; `jobs` answers the release's writing jobs, the rest is what `serve` answers. */
  function serveWithAi(jobs: () => unknown) {
    serve()
    const read = vi.mocked(api.get).getMockImplementation()!
    vi.mocked(api.get).mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus()
      if (path.startsWith('/projects/p1/ai-jobs?')) return jobs()
      return read(path)
    }) as never)
  }

  afterEach(() => {
    forgetModelKey(MILO.id)
    vi.unstubAllGlobals()
  })

  it('says the writing state is unknown when the job list fails, and reads it again', async () => {
    drivingAFailedRead()
    let down = true
    serveWithAi(() => {
      if (down) throw new ApiError(503, 'The list is down.')
      return anAiJobPage({ items: [job], total: 1 })
    })
    const user = open()

    const unknown = await screen.findByTestId('ReleaseContents.WritingUnknown')
    down = false
    await user.click(within(unknown).getByRole('button', { name: 'Try again' }))

    expect(await screen.findByTestId('ReleaseContents.WriteAllButton')).toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.WritingUnknown')).not.toBeInTheDocument()
  })

  it('keeps the focus on the page once nothing waits any more', async () => {
    saveModelKey(MILO.id, { key: 'sk-ant-test', provider: 'anthropic', model: 'm', remembered: false })
    let jobs = [job]
    serveWithAi(() => anAiJobPage({ items: jobs, total: jobs.length }))
    vi.spyOn(api, 'post').mockResolvedValue(aPackWriteResult({ parts: [] }) as never)
    vi.stubGlobal('fetch', async () => {
      jobs = [{ ...job, state: 'RUNNING', waitingReason: null }]
      return new Response(null, { status: 202 })
    })
    const user = open()

    await user.click(await screen.findByTestId('ReleaseContents.WriteAllButton'))

    await waitFor(() =>
      expect(screen.queryByTestId('ReleaseContents.WriteAllButton')).not.toBeInTheDocument(),
    )
    expect(screen.getByTestId('ReleaseContents')).toHaveFocus()
  })

  it('says why a run was refused and links to the key', async () => {
    saveModelKey(MILO.id, { key: 'sk-ant-test', provider: 'anthropic', model: 'm', remembered: false })
    serveWithAi(() => anAiJobPage({ items: [job], total: 1 }))
    vi.spyOn(api, 'post').mockResolvedValue(aPackWriteResult({ parts: [] }) as never)
    vi.stubGlobal(
      'fetch',
      async () =>
        new Response(JSON.stringify({ code: 'byo_key_rejected' }), {
          status: 422,
          headers: { 'content-type': 'application/json' },
        }),
    )
    const user = open()

    await user.click(await screen.findByTestId('ReleaseContents.WriteAllButton'))

    const failed = await screen.findByTestId('ReleaseContents.WriteFailed')
    expect(failed).toHaveTextContent('Your key was refused')
    expect(within(failed).getByRole('link', { name: 'Check your key' })).toHaveAttribute(
      'href',
      '/account/ai',
    )
  })
})

describe('linked cases on the page (047, S3)', () => {
  const counted = (n: number, counts: Parameters<typeof aCaseCounts>[0], overrides = {}) =>
    issue(n, { cases: aCaseCounts(counts), ...overrides })
  const chip = () => screen.getByTestId('ReleaseContents.CasesChip')
  const suggestButtons = () => screen.queryAllByTestId('ReleaseContents.SuggestCasesButton')
  const runButtons = () => screen.queryAllByTestId('ReleaseContents.RunCasesButton')

  it.each([
    ['one case, passed', { linked: 1, passed: 1 }, '1 case · 1 passed'],
    ['a failure among them', { linked: 3, passed: 2, failed: 1 }, '3 cases · 2 passed, 1 failed'],
    ['none run', { linked: 2, notRun: 2 }, '2 cases · 2 not run'],
    [
      'the other outcomes',
      { linked: 3, passed: 1, blockedOrSkipped: 1, stale: 1 },
      '3 cases · 1 passed, 1 blocked or skipped, 1 before the last change',
    ],
    ['only something to review', { toReview: 2 }, '2 to review'],
    ['cases and something to review', { linked: 1, passed: 1, toReview: 1 }, '1 case · 1 passed · 1 to review'],
  ])('counts %s in the row’s chip', async (_, counts, words) => {
    serve(cut({ issues: [counted(1, counts)] }))
    open()
    await loaded()

    expect(chip()).toHaveTextContent(words)
    expect(chip()).toHaveAccessibleName(`${words}: test cases of ACME-1`)
  })

  it('shows no chip for an issue with nothing linked or waiting', async () => {
    serve()
    open()
    await loaded()

    expect(screen.queryByTestId('ReleaseContents.CasesChip')).not.toBeInTheDocument()
  })

  it('opens the cases from the chip on a closed release, with no verdict to record and no actions', async () => {
    serve(cut({ status: 'CLOSED', issues: [counted(1, { linked: 1, passed: 1, caseIds: ['c1'] })] }))
    const user = open()
    await loaded()
    expect(runButtons()).toHaveLength(0)
    expect(suggestButtons()).toHaveLength(0)

    await user.click(chip())

    expect(await screen.findByTestId('Verdict.NoCases')).toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.SaveButton')).not.toBeInTheDocument()
    expect(screen.queryByTestId('Verdict.History')).not.toBeInTheDocument()
  })

  it('asks for the whole part whatever the filters show, and marks the rows it asks for', async () => {
    serve(cut())
    const served = vi.mocked(api.get).getMockImplementation()!
    vi.mocked(api.get).mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus()
      if (path.startsWith('/projects/p1/ai-jobs?')) return anAiJobPage({ items: [], total: 0 })
      return served(path)
    }) as never)
    const post = vi
      .spyOn(api, 'post')
      .mockImplementation((async () => aCaseSuggestionRequest()) as never)
    const user = open('?q=story+1')
    await loaded()

    await waitFor(() => expect(suggestButtons()).toHaveLength(1))
    await user.click(suggestButtons()[0])

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    expect(post.mock.calls.map(([path]) => path)).toEqual([
      '/issues/ACME-1/case-suggestions/request',
      '/issues/ACME-2/case-suggestions/request',
    ])
    expect(await screen.findByTestId('Story.LinkedCases.KeyPrompt')).toBeInTheDocument()
  })

  it('offers each part its own Run, over its issues’ cases', async () => {
    serve({
      ...split(),
      issues: [
        counted(1, { linked: 1, notRun: 1, caseIds: ['c1'] }),
        counted(2, { linked: 1, notRun: 1, caseIds: ['c2'] }, { part: 2 }),
      ],
    })
    const post = vi.spyOn(api, 'post').mockResolvedValue(aRun({ id: 'r9' }) as never)
    const user = open()
    await loaded()
    const second = screen.getByRole('button', { name: 'Run cases for Checkout, part 2, Shoppers' })

    await waitFor(() => expect(second).toBeEnabled())
    await user.click(second)

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post).toHaveBeenCalledWith(
      '/projects/p1/runs',
      expect.objectContaining({ name: '2.4 · Checkout, part 2', caseIds: ['c2'] }),
      expect.anything(),
    )
  })

  it('offers no Suggest with AI off', async () => {
    serve()
    open()
    await loaded()

    expect(suggestButtons()).toHaveLength(0)
  })
})

describe('runbook runs on the page (plan 045)', () => {
  const failed = aRunMark({ result: 'FAIL', waiting: 'FAILED' })
  /* Checkout is Nora's and Search is Milo's, who is signed in. */
  const SEARCH = { id: 'a-src', name: 'Search' }
  const ran = () =>
    cut({
      areas: [CHECKOUT, SEARCH],
      releaseAreas: [
        aReleaseArea({ areaId: CHECKOUT.id, owner: NORA, runCount: 2, running: true }),
        aReleaseArea({ areaId: SEARCH.id, owner: MILO, runCount: 1 }),
      ],
      issues: [
        issue(1, { run: failed }),
        issue(2),
        issue(3, { areaId: SEARCH.id, run: failed }),
        issue(4, { areaId: SEARCH.id, run: aRunMark() }),
      ],
      waitingCount: 2,
    })

  const keys = () => rows().map((row) => /ACME-\d+/.exec(row.textContent ?? '')?.[0])
  const count = () => screen.queryByTestId('ReleaseContents.WaitingCount')
  const result = () => screen.getByTestId('ReleaseContents.ResultFilter')

  it('counts what waits, shows it on a press and everything on the next', async () => {
    serve(ran())
    const user = open()
    await loaded()
    expect(count()).toHaveTextContent('2 waiting for your check')
    expect(count()).toHaveAttribute('aria-pressed', 'false')

    await user.click(count()!)
    expect(keys()).toEqual(['ACME-1', 'ACME-3'])
    expect(count()).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByTestId('Address')).toHaveTextContent('result=waiting')

    await user.click(count()!)
    expect(keys()).toHaveLength(4)
    expect(screen.getByTestId('Address')).not.toHaveTextContent('result')
  })

  it('draws no count and no mark when nothing waits', async () => {
    serve()
    open()
    await loaded()

    expect(count()).not.toBeInTheDocument()
    expect(screen.queryByTestId('ReleaseContents.RunChip')).not.toBeInTheDocument()
  })

  it.each([
    ['Waiting', ['ACME-1', 'ACME-3']],
    ['Waiting for my check', ['ACME-3']],
  ])('filters by “%s”', async (option, expected) => {
    serve(ran())
    const user = open()
    await loaded()

    await user.selectOptions(result(), option)

    expect(keys()).toEqual(expected)
  })

  it('says each area’s runs, and which one is running', async () => {
    serve(ran())
    open()
    await loaded()

    const [checkout, search] = screen.getAllByTestId('ReleaseContents.AreaGroup')

    expect(checkout).toHaveTextContent('Runs (2)')
    expect(checkout).toHaveTextContent('Run 2 running')
    expect(search).toHaveTextContent('Runs (1)')
    expect(search).not.toHaveTextContent('running')
  })

  it('links each area’s runbook, and its runs to the part’s sheet', async () => {
    serve(ran())
    open()
    await loaded()

    const [checkout] = screen.getAllByTestId('ReleaseContents.AreaGroup')

    expect(within(checkout).getByTestId('ReleaseContents.RunbookLink')).toHaveAttribute(
      'href',
      `/projects/p1/runbooks/${CHECKOUT.id}`,
    )
    expect(within(checkout).getByTestId('ReleaseContents.RunsLink')).toHaveAttribute(
      'href',
      `/projects/p1/releases/rel1/pack?area=${CHECKOUT.id}&part=1`,
    )
  })

  it('names a run’s verdict as the assistant’s', async () => {
    const verdict = aTestVerdictSummary({ recordedBy: NORA, runId: 'rr1', runNumber: 2, byRun: true })
    serve(cut({ issues: [issue(1, { testState: 'PASSED', verdict })] }))
    open()

    const [row] = await loaded()

    expect(row).toHaveTextContent('by Nora’s assistant, run 2')
  })
})
