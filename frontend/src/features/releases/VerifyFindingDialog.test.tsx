import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  ClassificationDimension,
  Finding,
  FindingLog,
  Issue,
  IssueSearchHit,
  ReleaseContents,
  SimilarToFinding,
} from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import {
  aFinding,
  aFindingSummary,
  aReleaseContents,
  aReleaseIssue,
  aReleaseIssueCases,
  aRunbookRun,
  aSimilarIssue,
  aSimilarToFinding,
  aStack,
  aStackRef,
  aStatusRef,
  aTestVerdictSummary,
  aUserRef,
  anAssistStatus,
  anIssue,
  anIssueSearchHit,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { FindingPage } from './FindingPage'

/** Plan 046, S4 — **Verify and log** (TP-083), opened from the finding page. J1 and J2 are the journeys'. */

vi.mock('../../notifications/toast', () => ({ toast: vi.fn() }))

const BASE = '/releases/rel1/findings/fn1'
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })

const AREAS: ClassificationDimension = {
  id: 'd-area',
  key: 'area',
  name: 'Area',
  cardinality: 'MULTI',
  hierarchical: false,
  locked: false,
  appliesTo: 'BOTH',
  values: [{ id: 'a-pay', parentId: null, name: 'Payments', path: 'a-pay', color: null }],
}

interface World {
  finding: Finding
  contents: ReleaseContents
  similar: SimilarToFinding | 'fails'
  foundIn: Issue | 'fails'
  hits: IssueSearchHit[] | 'fails'
}

let world: World

const found = (overrides: Partial<Finding> = {}) =>
  aFinding({
    number: 1,
    title: 'Total is wrong',
    missing: [],
    foundInKey: 'DPT-1',
    severity: 'HIGH',
    areaId: 'a-pay',
    areaName: 'Payments',
    ...overrides,
  })

const contents = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({
    status: 'CUT',
    issues: [aReleaseIssue({ key: 'DPT-1', title: 'Refunds', testState: 'TO_TEST' })],
    ...overrides,
  })

const passedByMilo = (id: string) =>
  contents({
    issues: [
      aReleaseIssue({
        key: 'DPT-1',
        testState: 'PASSED',
        verdict: aTestVerdictSummary({ id, result: 'PASS', recordedBy: MILO }),
      }),
    ],
  })

const logged = (overrides: Partial<Finding> = {}) =>
  found({ status: 'LOGGED', outcome: 'NEW_BUG', issueKey: 'DPT-31', rowVersion: 2, ...overrides })

function read(path: string): unknown {
  const url = new URL(path, 'http://tcms.test')
  const answer = <Value,>(value: Value | 'fails') => {
    if (value === 'fails') throw new ApiError(500, 'Down')
    return value
  }
  if (url.pathname === '/me/permissions') return heldPermissions(MEMBER_KEYS, {}, 'p1')
  if (path === BASE) return world.finding
  if (path === `${BASE}/similar`) return answer(world.similar)
  if (path === '/releases/rel1/contents') return world.contents
  if (path === '/releases/rel1/runbook-runs/rr1') return aRunbookRun({ areaId: null })
  if (url.pathname === '/releases/rel1/runbook-runs') return []
  if (path === '/releases/rel1/issues/DPT-1/verdicts') return []
  if (path === '/releases/rel1/issues/DPT-1/cases') return aReleaseIssueCases()
  if (path === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (path === '/issues/DPT-1') return answer(world.foundIn)
  if (url.pathname === '/issues/search') return answer(world.hits)
  if (path === '/projects/p1/members') return [MILO]
  if (url.pathname === '/projects/p1/stacks') {
    return [aStack({ id: 'st1', name: 'Backend' }), aStack({ id: 'st2', name: 'Web' })]
  }
  if (path === '/projects/p1/classification') return [AREAS]
  throw new Error(`unmocked read: ${path}`)
}

function serve(change: Partial<World> = {}) {
  world = {
    finding: found(),
    contents: contents(),
    similar: aSimilarToFinding(),
    foundIn: anIssue({ key: 'DPT-1', stackId: 'st1', stack: aStackRef() }),
    hits: [],
    ...change,
  }
  const get = vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const post = vi.spyOn(api, 'post').mockImplementation((async (path: string) => {
    if (path !== `${BASE}/log`) throw new Error(`unmocked write: ${path}`)
    world.finding = logged()
    return world.finding
  }) as never)
  return { get, post }
}

/** The server refuses one log, leaving the finding and the release as somebody else made them. */
function refuseOnce(
  post: ReturnType<typeof serve>['post'],
  status: number,
  problemType: string,
  detail: string,
  change: Partial<World> = {},
) {
  drivingAFailedWrite()
  post.mockImplementationOnce((async () => {
    world = { ...world, ...change }
    throw new ApiError(status, detail, null, null, null, null, null, null, null, problemType)
  }) as never)
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

async function openDialog() {
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders
            client={createTestQueryClient()}
            route="/projects/p1/releases/rel1/findings/fn1"
            userId="u1"
          >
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
  const user = userEvent.setup()
  await user.click(await screen.findByTestId('Finding.VerifyButton'))
  await screen.findByRole('dialog')
  return user
}

type User = ReturnType<typeof userEvent.setup>

const dialog = () => within(screen.getByRole('dialog'))
const radio = (name: string | RegExp) => dialog().getByRole('radio', { name })
const select = (name: string) => dialog().getByRole('combobox', { name })
const confirmButton = () => screen.getByTestId('VerifyFinding.ConfirmButton')

async function confirm(user: User) {
  await waitFor(() => expect(confirmButton()).toBeEnabled())
  await user.click(confirmButton())
}

const sent = (post: ReturnType<typeof serve>['post'], call = 0) => post.mock.calls[call][1] as FindingLog

beforeEach(() => vi.restoreAllMocks())

describe('what a finding may become', () => {
  it('offers a new bug, chosen, and already known where the found-in issue is not a bug', async () => {
    serve()
    await openDialog()

    expect(radio('New bug')).toBeChecked()
    expect(radio('Already known')).not.toBeChecked()
    expect(dialog().queryByRole('radio', { name: /still fails/ })).not.toBeInTheDocument()
  })

  it('offers “still fails” without choosing it where the report does not say so', async () => {
    serve({ finding: found({ returnable: true, stillFails: false }) })
    await openDialog()

    expect(radio('DPT-1 still fails')).not.toBeChecked()
    expect(radio('New bug')).toBeChecked()
  })

  it('chooses “still fails” where the report says so, with neither surface', async () => {
    serve({ finding: found({ returnable: true, stillFails: true }) })
    await openDialog()

    expect(radio('DPT-1 still fails')).toBeChecked()
    expect(radio('Screen checked')).not.toBeChecked()
    expect(radio('API only')).not.toBeChecked()
    expect(confirmButton()).toBeDisabled()
    expect(dialog().getByText('Choose Screen checked or API only.')).toBeInTheDocument()
  })

  it('sends a failed verdict with the surface and nothing of the new bug', async () => {
    const { post } = serve({ finding: found({ returnable: true, stillFails: true }) })
    const user = await openDialog()

    await user.click(radio('API only'))
    expect(confirmButton()).toHaveTextContent('Record DPT-1 as failed')
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(sent(post)).toEqual({ rowVersion: 1, outcome: 'RETURNED', checked: 'API_ONLY' })
  })

  it('names the parts an incomplete report lacks and cannot confirm it', async () => {
    serve({ finding: found({ missing: ['ACCOUNT', 'STEPS'] }) })
    await openDialog()

    expect(screen.getByTestId('VerifyFinding.MissingList')).toHaveTextContent('Account, Steps')
    expect(confirmButton()).toBeDisabled()
  })
})

describe('a new bug', () => {
  it('starts with the found-in issue’s stack and the finding’s title, priority and area', async () => {
    serve()
    await openDialog()

    await waitFor(() => expect(select('Stack')).toHaveDisplayValue('Backend'))
    await waitFor(() => expect(select('Area')).toHaveDisplayValue('Payments'))
    expect(select('Priority')).toHaveDisplayValue('High')
    expect(dialog().getByRole('textbox', { name: 'Title' })).toHaveValue('Total is wrong')
  })

  it('starts with the fix side without reading the found-in issue', async () => {
    const { get } = serve({ finding: found({ stackId: 'st2' }) })
    await openDialog()

    await waitFor(() => expect(select('Stack')).toHaveDisplayValue('Web'))
    expect(get.mock.calls.map(([path]) => path)).not.toContain('/issues/DPT-1')
  })

  it('sends neither a stack nor an area when both are left unsaid', async () => {
    const { post } = serve()
    const user = await openDialog()
    await waitFor(() => expect(select('Stack')).toHaveDisplayValue('Backend'))

    await user.selectOptions(select('Stack'), 'Not sure')
    await user.selectOptions(select('Area'), 'No area')
    await user.selectOptions(select('Priority'), 'Low')
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(sent(post)).toEqual({
      rowVersion: 1,
      outcome: 'NEW_BUG',
      title: 'Total is wrong',
      priority: 'LOW',
    })
  })

  it('cannot be confirmed without a title', async () => {
    serve()
    const user = await openDialog()

    await user.clear(dialog().getByRole('textbox', { name: 'Title' }))

    expect(confirmButton()).toBeDisabled()
    expect(dialog().getByText('Give the bug a title.')).toBeInTheDocument()
  })

  it('says the found-in issue could not be read, and offers it again', async () => {
    drivingAFailedRead()
    serve({ foundIn: 'fails' })
    const user = await openDialog()
    const retry = await screen.findByTestId('VerifyFinding.RetryButton')
    expect(dialog().getByRole('alert')).toHaveTextContent('DPT-1 could not be read')

    world.foundIn = anIssue({ key: 'DPT-1', stackId: 'st1' })
    await user.click(retry)

    await waitFor(() => expect(select('Stack')).toHaveDisplayValue('Backend'))
  })
})

describe('already known', () => {
  const similar = () =>
    aSimilarToFinding({
      issues: [aSimilarIssue({ key: 'DPT-21', title: 'Transfers skip it', reason: 'REPORTER' })],
      findings: [aFindingSummary({ id: 'fn7', number: 7, title: 'Fee is wrong' })],
    })

  it('lists what looks like it, in a new tab, with nothing picked', async () => {
    serve({ similar: similar() })
    await openDialog()
    const list = screen.getByTestId('VerifyFinding.SimilarList')

    await waitFor(() => expect(list).toHaveTextContent('Named in the report'))
    const issue = within(list).getByRole('link', { name: /DPT-21 Transfers skip it.*new tab/ })
    expect(issue).toHaveAttribute('href', '/issues/DPT-21')
    expect(issue).toHaveAttribute('target', '_blank')
    expect(within(list).getByRole('link', { name: /#7 Fee is wrong/ })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings/fn7',
    )
    expect(within(list).queryByRole('radio')).not.toBeInTheDocument()
  })

  it('sends the similar issue that was picked', async () => {
    const { post } = serve({ similar: similar() })
    const user = await openDialog()

    await user.click(radio('Already known'))
    expect(confirmButton()).toBeDisabled()
    await user.click(await within(screen.getByTestId('VerifyFinding.IssuePicker')).findByRole('radio', { name: /DPT-21/ }))
    expect(confirmButton()).toHaveTextContent('Add to DPT-21')
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(sent(post)).toEqual({ rowVersion: 1, outcome: 'EXISTING', issueKey: 'DPT-21' })
  })

  it('searches this project’s open stories and bugs, and keeps the pick', async () => {
    serve({
      hits: [
        anIssueSearchHit({ key: 'DPT-4', title: 'Open story' }),
        anIssueSearchHit({ key: 'DPT-5', title: 'An epic', typeLevel: 'EPIC' }),
        anIssueSearchHit({ key: 'DPT-6', title: 'Done', status: aStatusRef({ kind: 'DONE' }) }),
        anIssueSearchHit({ key: 'ZZ-7', title: 'Elsewhere', projectId: 'p2' }),
      ],
    })
    const user = await openDialog()
    await user.click(radio('Already known'))
    const picker = within(screen.getByTestId('VerifyFinding.IssuePicker'))
    const search = picker.getByRole('searchbox', { name: 'Search issues' })

    await user.type(search, 'dpt{Enter}')
    await user.click(await picker.findByRole('radio', { name: 'DPT-4 Open story' }))
    expect(picker.getAllByRole('radio')).toHaveLength(1)
    await user.clear(search)

    expect(picker.getByRole('radio', { name: 'DPT-4 Open story' })).toBeChecked()
  })

  it('says when the search matches nothing', async () => {
    serve()
    const user = await openDialog()
    await user.click(radio('Already known'))

    await user.type(dialog().getByRole('searchbox', { name: 'Search issues' }), 'nothing')

    expect(await dialog().findByText('No open issue of this project matches.')).toBeInTheDocument()
  })

  it('says when the search fails', async () => {
    drivingAFailedRead()
    serve({ hits: 'fails' })
    const user = await openDialog()
    await user.click(radio('Already known'))

    await user.type(dialog().getByRole('searchbox', { name: 'Search issues' }), 'refund')

    expect(await screen.findByTestId('VerifyFinding.SearchRetry')).toBeInTheDocument()
  })

  it('shows a failed read of the similar list with a retry, and the choices stay', async () => {
    drivingAFailedRead()
    serve({ similar: 'fails' })
    await openDialog()

    expect(await screen.findByTestId('VerifyFinding.Similar.Error')).toBeInTheDocument()
    expect(radio('New bug')).toBeChecked()
  })
})

describe('after the log', () => {
  it('names the new bug and opens the verdict drawer on the found-in issue', async () => {
    serve()
    const user = await openDialog()
    await confirm(user)

    const verdict = await screen.findByTestId('VerifyFinding.VerdictButton')
    expect(dialog().getByRole('link', { name: 'DPT-31' })).toHaveAttribute('href', '/issues/DPT-31')
    expect(verdict).toHaveFocus()
    await user.click(verdict)

    const drawer = await screen.findByTestId('Verdict.Drawer')
    expect(drawer).toHaveTextContent('DPT-1')
    await user.click(screen.getByTestId('Verdict.CloseButton'))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('offers no verdict on a closed release', async () => {
    serve({ contents: contents({ status: 'CLOSED' }) })
    const user = await openDialog()
    await confirm(user)

    await user.click(await screen.findByTestId('VerifyFinding.DoneButton'))

    expect(screen.queryByTestId('VerifyFinding.VerdictButton')).not.toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })
})

describe('a refused log', () => {
  it('reloads the finding another person logged first, and says so', async () => {
    const { post } = serve()
    refuseOnce(post, 422, 'finding-not-open', 'The finding is already logged.', {
      finding: logged({ issueKey: 'DPT-40' }),
    })
    const user = await openDialog()
    await confirm(user)

    expect(await screen.findByTestId('VerifyFinding.NoLonger')).toHaveTextContent('logged as DPT-40')
    expect(dialog().getByRole('alert')).toHaveTextContent('The finding is already logged.')
    expect(screen.queryByTestId('VerifyFinding.ConfirmButton')).not.toBeInTheDocument()
  })

  it('shows the other change, keeps the typed title and sends the new row version', async () => {
    const { post } = serve()
    refuseOnce(post, 409, 'finding-changed', 'Somebody else changed this finding.', {
      finding: found({ actual: 'No approver.', rowVersion: 4 }),
    })
    const user = await openDialog()
    const title = () => dialog().getByRole('textbox', { name: 'Title' })
    await user.clear(title())
    await user.type(title(), 'Mine')
    await confirm(user)

    await waitFor(() =>
      expect(dialog().getByTestId('Finding.TheirChanges')).toHaveTextContent('No approver.'),
    )
    expect(title()).toHaveValue('Mine')
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    expect(sent(post, 1)).toEqual(expect.objectContaining({ rowVersion: 4, title: 'Mine' }))
  })

  it('shows the verdict recorded meanwhile and replaces that one', async () => {
    const { post } = serve({
      finding: found({ returnable: true, stillFails: true }),
      contents: passedByMilo('ck1'),
    })
    refuseOnce(post, 409, 'check-changed', 'Somebody else recorded a verdict.', {
      contents: passedByMilo('ck2'),
    })
    const user = await openDialog()
    await user.click(radio('Screen checked'))
    expect(screen.getByTestId('VerifyFinding.Replaces')).toHaveTextContent('Replaces Passed, recorded by Milo.')
    await confirm(user)

    await waitFor(() => expect(dialog().getByText('Somebody else recorded a verdict.')).toBeInTheDocument())
    await confirm(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(2))
    expect(sent(post, 0)).toEqual(expect.objectContaining({ replaces: 'ck1' }))
    expect(sent(post, 1)).toEqual(expect.objectContaining({ replaces: 'ck2' }))
  })

  it('stops offering “still fails” once the finding is no longer returnable', async () => {
    const { post } = serve({ finding: found({ returnable: true }) })
    refuseOnce(post, 422, 'not-returnable', 'The found-in issue is not a bug any more.', {
      finding: found({ returnable: false }),
    })
    const user = await openDialog()
    await user.click(radio('DPT-1 still fails'))
    await user.click(radio('Screen checked'))
    await confirm(user)

    await waitFor(() =>
      expect(dialog().queryByRole('radio', { name: 'DPT-1 still fails' })).not.toBeInTheDocument(),
    )
    expect(confirmButton()).toBeDisabled()
    expect(dialog().getByText('Choose what it becomes.')).toBeInTheDocument()
  })

  it('closes on Cancel and puts the focus back on Verify and log', async () => {
    serve()
    const user = await openDialog()

    await user.click(screen.getByTestId('VerifyFinding.CancelButton'))

    await waitFor(() => expect(screen.getByTestId('Finding.VerifyButton')).toHaveFocus())
  })
})
