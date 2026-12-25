/**
 * Plan 041, task Q3: the web journeys J1–J3 and the screens' halves of AC1, AC9 and AC10
 * (`docs/specs/2026-12-20-cut-a-release-design.md` `## Experience`; test plan TP-001–003, TP-018–020).
 * The release is `docs/test-cases/041-cut-a-release.md`'s R-SHOP, and the figures are its W-1 and W-2.
 * One title differs from it: SHP-5's does not repeat its key, so a key search is told from a title one.
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * - a release page's Cut is a button or link named "Cut" or "Cut release";
 * - the three filters and the area's owner control are native selects, on the page itself (not in a
 *   popover), with options named Mine, Nobody, Me, and by person, audience and area;
 * - each audience is a region named by the audience, holding its area groups;
 * - an issue row holds its story's tasks behind a disclosure button that says "task";
 * - a part name is saved by pressing Enter, and "Move to part" opens a menu of parts;
 * - the total reads "n issues".
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  CutInput,
  CutPreview,
  PermissionKey,
  Release,
  ReleaseAreaInput,
  ReleaseContents,
  ReleaseIssue,
  ReleasePartInput,
  UserRef,
} from '../../api/types'
import { ColorSchemeProvider } from '../../app/colorScheme'
import { AppRouter } from '../../app/router'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import { NotificationsProvider } from '../../notifications/NotificationsProvider'
import {
  aBoardConfig,
  aBoardIssueCard,
  aBoardLane,
  aBoardSummary,
  aCutPreview,
  aCutResult,
  anAssistStatus,
  anIssueType,
  aProject,
  aProjectWorkflow,
  aRelease,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aReleaseProof,
  aReleaseReadiness,
  aReleaseSummary,
  aStack,
  aStackRef,
  aStatusRef,
  aUserRef,
  boardContents,
  projectSettings,
  aToday,
} from '../../test/fixtures'
import { MANAGER_KEYS, MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'

vi.setConfig({ testTimeout: 60_000 })

const RELEASES_ROUTE = '/projects/p1/releases'
const RELEASE_ROUTE = `${RELEASES_ROUTE}/rel1`
const CUT_ROUTE = `${RELEASE_ROUTE}/cut`
const BOARD_ROUTE = '/projects/p1/board'
const CUT_AT = '2026-12-22T09:00:00Z'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })
const MARA = aUserRef({ id: 'u3', displayName: 'Mara', email: 'mara@acme.test' })
const PEOPLE = [MARA, MILO, NORA]

const CHECKOUT = { id: 'a-chk', name: 'Checkout' }
const PAYMENTS = { id: 'a-pay', name: 'Payments' }
const SHOPPERS = { id: 'u-sho', name: 'Shoppers' }
const STAFF = { id: 'u-sta', name: 'Staff' }

const TASK = anIssueType({ id: 'ty-task', name: 'Sub-task', level: 'TASK' })

const issue = (n: number, overrides: Parameters<typeof aReleaseIssue>[0] = {}) =>
  aReleaseIssue({ key: `SHP-${n}`, title: `Card SHP-${n}`, ...overrides })

const SHP1 = issue(1, {
  areaId: CHECKOUT.id,
  audienceId: SHOPPERS.id,
  summary: 'Pay with a saved card',
  tasks: [
    { key: 'SHP-2', title: 'Card SHP-2', type: TASK },
    { key: 'SHP-3', title: 'Card SHP-3', type: TASK },
  ],
})
const SHP4 = issue(4, { areaId: CHECKOUT.id, audienceId: SHOPPERS.id })
const SHP5 = issue(5, { areaId: PAYMENTS.id, audienceId: SHOPPERS.id, title: 'Card without its number' })
const SHP6 = issue(6, { areaId: PAYMENTS.id, audienceId: STAFF.id, summary: 'Refunds show the card used' })
const SHP7 = issue(7, { areaId: CHECKOUT.id })
const SHP8 = issue(8, { audienceId: SHOPPERS.id })
const SHP9 = issue(9)
const SHP12 = issue(12, { areaId: CHECKOUT.id, audienceId: SHOPPERS.id })

/** In the contract's order: audience, area, part, number, with none last. */
const CUT_ISSUES = [SHP1, SHP4, SHP5, SHP8, SHP6, SHP7, SHP9]
const ALL_KEYS = CUT_ISSUES.map((entry) => entry.key)
const NORAS_KEYS = ['SHP-1', 'SHP-4', 'SHP-7']

/** Checkout is Nora's, Payments is Milo's, No area is nobody's. */
const cutContents = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({
    version: '2.4.0',
    status: 'CUT',
    cutAt: CUT_AT,
    cutBy: MARA,
    audiences: [SHOPPERS, STAFF],
    areas: [CHECKOUT, PAYMENTS],
    releaseAreas: [
      aReleaseArea({ areaId: CHECKOUT.id, owner: NORA }),
      aReleaseArea({ areaId: PAYMENTS.id, owner: MILO }),
      aReleaseArea(),
    ],
    issues: CUT_ISSUES,
    ...overrides,
  })

const preview = (issues: ReleaseIssue[]) =>
  aCutPreview({
    contents: aReleaseContents({
      version: '2.4.0',
      audiences: [SHOPPERS, STAFF],
      areas: [CHECKOUT, PAYMENTS],
      issues,
    }),
    nextVersion: '2.5.0',
    targetingCount: 2,
  })

const openRelease = () => aRelease({ version: '2.4.0' })

const cutRelease = () => aRelease({ version: '2.4.0', status: 'CUT', cutAt: CUT_AT, cutBy: MARA })

interface World {
  keys: PermissionKey[]
  release: Release
  contents: ReleaseContents
  preview: CutPreview
}

let world: World

const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 1, role: 'DONE' })
const READY = aStatusRef({ id: 's-ready', name: 'Ready' })

const BOARD = aBoardConfig({
  columns: [
    { id: 'col-ready', name: 'Ready', position: 0, wipLimit: null, statuses: [READY], defaultStatusId: READY.id },
    { id: 'col-done', name: 'In release', position: 1, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
  ],
})

const card = (key: string, title: string) =>
  aBoardIssueCard({
    key,
    title,
    columnId: 'col-done',
    status: DONE,
    allowedTransitions: [READY],
    stack: aStackRef(),
    releaseState: 'IN',
    releaseVersion: '2.4.0',
  })

const BOARD_CARDS = boardContents({
  openReleases: [{ stackId: 'st1', stackName: 'Backend', releaseId: 'rel1', version: '2.4.0' }],
  lanes: [aBoardLane({ cards: [card(SHP1.key, SHP1.title), card(SHP4.key, SHP4.title)] })],
})

function read(path: string): unknown {
  const bare = path.replace(/\?.*$/, '')
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(world.keys, {}, path.includes('projectId=') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/issues') return []
  if (bare === '/boards/b1') return BOARD
  if (bare === '/boards/b1/cards') return BOARD_CARDS
  if (bare === '/releases/rel1') return world.release
  if (bare === '/releases/rel1/readiness') {
    return aReleaseReadiness({ releaseId: 'rel1', status: world.release.status })
  }
  if (bare === '/releases/rel1/contents') return world.contents
  if (bare === '/releases/rel1/proof') return aReleaseProof()
  if (bare === '/releases/rel1/cut-preview') return world.preview

  switch (/^\/projects\/p1\/(.+)$/.exec(bare)?.[1]) {
    case 'workflow':
      return aProjectWorkflow({ statuses: [READY, DONE] })
    case 'settings':
      return projectSettings({ projectId: 'p1' })
    case 'stacks':
      return [aStack({ openRelease: { id: 'rel1', version: '2.4.0', targetDate: null, status: 'OPEN' } })]
    case 'members':
      return PEOPLE
    case 'boards':
      return [aBoardSummary()]
    case 'releases':
      return [
        aReleaseSummary({ version: '2.4.0', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
        aReleaseSummary({ id: 'rel2', version: '2.5.0' }),
      ]
    case 'classification':
    case 'labels':
      return []
  }
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    keys: MEMBER_KEYS,
    release: cutRelease(),
    contents: cutContents(),
    preview: preview(CUT_ISSUES),
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  const post = vi.spyOn(api, 'post').mockImplementation(refuse as never)
  const put = vi.spyOn(api, 'put').mockImplementation(refuse as never)
  return { post, put }
}

let address = ''

function AddressProbe() {
  const { pathname, search } = useLocation()
  useEffect(() => {
    address = `${pathname}${search}`
  }, [pathname, search])
  return null
}

const pathname = () => address.split('?')[0]

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(route: string, person: UserRef = NORA) {
  const view = render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={person.id}>
                <AddressProbe />
                <AppRouter />
              </TestProviders>
            </TooltipProvider>
          </SessionRecoveryContext.Provider>
        </NotificationsProvider>
      </AnnouncerProvider>
    </ColorSchemeProvider>,
  )
  return { ...view, user: userEvent.setup() }
}

type User = ReturnType<typeof userEvent.setup>

const boardCut = () =>
  within(screen.getByTestId('ProjectBoard.Group.st1')).getByTestId('ProjectBoard.CutButton')

const cutControls = () =>
  ['button', 'link'].flatMap((role) => screen.queryAllByRole(role, { name: /^cut( release)?$/i }))

/** The Hold back control whose nearest surrounding text names this one issue and no other. */
function holdBackOf(key: string): HTMLElement {
  const found = screen.getAllByTestId('CutRelease.HoldBackCheckbox').find((control) => {
    let row: HTMLElement | null = control
    while (row && !/SHP-\d/.test(row.textContent ?? '')) row = row.parentElement
    return [...new Set(row?.textContent?.match(/SHP-\d+/g))].join() === key
  })
  if (!found) throw new Error(`no Hold back control for ${key}`)
  return found
}

/** A row's own key is the first one in it: a story's tasks come after. */
const keyOf = (row: HTMLElement) => row.textContent?.match(/SHP-\d+/)?.[0]

const shown = (keys: string[]) =>
  waitFor(() => expect(screen.queryAllByTestId('ReleaseContents.IssueRow').map(keyOf)).toEqual(keys))

function rowOf(key: string): HTMLElement {
  const found = screen.getAllByTestId('ReleaseContents.IssueRow').find((row) => keyOf(row) === key)
  if (!found) throw new Error(`no row for ${key}`)
  return found
}

function groupHolding(key: string): HTMLElement {
  const holds = new RegExp(`${key}(?!\\d)`)
  const found = screen
    .getAllByTestId('ReleaseContents.AreaGroup')
    .find((group) => holds.test(group.textContent ?? ''))
  if (!found) throw new Error(`no area group holds ${key}`)
  return found
}

const audience = (name: string) => screen.getByRole('region', { name: new RegExp(`^${name}`) })

const areaNamesIn = (region: HTMLElement) =>
  within(region)
    .getAllByTestId('ReleaseContents.AreaGroup')
    .map((group) => group.textContent?.match(/Checkout|Payments|No area/)?.[0])

/** What a group says about itself: its text without its issues and without "part n of m". */
const headingOf = (group: HTMLElement) =>
  within(group)
    .queryAllByTestId('ReleaseContents.IssueRow')
    .reduce((text, row) => text.replace(row.textContent ?? '', ''), group.textContent ?? '')
    .replace(/part \d+ of \d+/i, '')

const groupOf = (name: string, area: string) =>
  within(audience(name))
    .getAllByTestId('ReleaseContents.AreaGroup')
    .find((group) => group.textContent?.includes(area))

/** The number on its own, not as part of a key, a version or a longer number. */
const count = (n: number) => new RegExp(`(?<![-\\d.])${n}(?![\\d.])`)

async function choose(user: User, select: HTMLElement, option: RegExp) {
  await user.selectOptions(select, within(select).getByRole('option', { name: option }))
}

beforeEach(() => {
  vi.restoreAllMocks()
  address = ''
})

describe('Cut a release journeys (plan 041)', () => {
  it('J1 TP-001 AC1 AC2 AC3 AC6: a Manager cuts from the board, holds one back and survives release-changed', async () => {
    drivingAFailedWrite()
    const { post } = serve({ keys: MANAGER_KEYS, release: openRelease() })
    post.mockImplementation((async (path: string, body: CutInput) => {
      if (path !== '/releases/rel1/cut') throw new Error(`unmocked write: ${path}`)
      const issues = world.preview.contents.issues.filter((entry) => !body.holdBack.includes(entry.key))
      world.release = cutRelease()
      world.contents = cutContents({ issues })
      return aCutResult({ contents: world.contents, next: aRelease({ id: 'rel2', version: '3.0.0' }) })
    }) as never)
    post.mockImplementationOnce((async () => {
      world.preview = preview([SHP1, SHP4, SHP12, SHP5, SHP8, SHP6, SHP7, SHP9])
      throw new ApiError(
        409,
        'The issues in this release changed while you were looking.',
        null,
        null,
        null,
        null,
        null,
        null,
        null,
        'release-changed',
      )
    }) as never)
    const { user } = open(BOARD_ROUTE, MARA)

    await waitFor(() => expect(boardCut()).toBeEnabled())
    await user.click(boardCut())

    const nextVersion = await screen.findByTestId('CutRelease.NextVersionInput')
    expect(pathname()).toBe(CUT_ROUTE)
    expect(nextVersion).toHaveValue('2.5.0')
    expect(screen.getByTestId('CutRelease.TargetDateInput')).toHaveValue('')
    const list = screen.getByTestId('CutRelease.IssueList')
    expect(list).toHaveTextContent('Shoppers')
    expect(list).toHaveTextContent('Staff')
    expect(list).toHaveTextContent('Checkout')
    expect(list).toHaveTextContent('Payments')
    expect(list).toHaveTextContent(SHP4.title)
    expect(list).toHaveTextContent(SHP6.title)
    expect(document.body).toHaveTextContent(/(?<!\d)7 go to testing/i)
    expect(document.body).toHaveTextContent(/(?<!\d)0 held back/i)
    expect(document.body).toHaveTextContent(/(?<!\d)2 move to the next release/i)

    await user.click(holdBackOf(SHP4.key))
    expect(document.body).toHaveTextContent(/(?<!\d)6 go to testing/i)
    expect(document.body).toHaveTextContent(/(?<!\d)1 held back/i)
    expect(document.body).toHaveTextContent(/(?<!\d)2 move to the next release/i)
    await user.clear(nextVersion)
    await user.type(nextVersion, '3.0.0')
    await user.click(screen.getByTestId('CutRelease.ConfirmButton'))

    await waitFor(() =>
      expect(screen.getByTestId('CutRelease.IssueList')).toHaveTextContent(SHP12.title),
    )
    expect(pathname()).toBe(CUT_ROUTE)
    expect(document.body).toHaveTextContent(/changed/i)
    expect(holdBackOf(SHP4.key)).toBeChecked()
    expect(holdBackOf(SHP12.key)).not.toBeChecked()
    expect(document.body).toHaveTextContent(/(?<!\d)7 go to testing/i)

    await user.click(screen.getByTestId('CutRelease.ConfirmButton'))

    await waitFor(() => expect(pathname()).toBe(RELEASE_ROUTE))
    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('Cut'))
    const bodies = post.mock.calls.map(([, body]) => body as CutInput)
    expect(bodies).toHaveLength(2)
    expect(bodies[0]).toEqual({
      seenKeys: expect.any(Array),
      holdBack: [SHP4.key],
      nextVersion: '3.0.0',
      nextTargetDate: null,
    })
    expect([...bodies[0].seenKeys].sort()).toEqual(['SHP-1', 'SHP-4', 'SHP-5', 'SHP-6', 'SHP-7', 'SHP-8', 'SHP-9'])
    expect([...bodies[1].seenKeys].sort()).toEqual(
      ['SHP-1', 'SHP-12', 'SHP-4', 'SHP-5', 'SHP-6', 'SHP-7', 'SHP-8', 'SHP-9'],
    )
    expect(bodies[1].holdBack).toEqual([SHP4.key])
  })

  it('Member sees no Cut button (TP-018, AC1): the board and the release page offer Cut to a Manager only', async () => {
    serve({ keys: MANAGER_KEYS, release: openRelease() })

    const managersBoard = open(BOARD_ROUTE, MARA)
    await waitFor(() => expect(boardCut()).toBeEnabled())
    managersBoard.unmount()
    const managersPage = open(RELEASE_ROUTE, MARA)
    await waitFor(() => expect(cutControls().length).toBeGreaterThan(0))
    managersPage.unmount()

    world.keys = MEMBER_KEYS

    const membersBoard = open(BOARD_ROUTE, MILO)
    const move = `ProjectBoard.Lane.none.Cell.In release.Card.${SHP1.key}.Move`
    await waitFor(() => expect(screen.getByTestId(move)).toBeEnabled())
    expect(screen.queryByTestId('ProjectBoard.CutButton')).not.toBeInTheDocument()
    expect(cutControls()).toHaveLength(0)
    membersBoard.unmount()

    open(RELEASE_ROUTE, MILO)
    await waitFor(() => expect(screen.getByTestId('Release.Edit')).toBeEnabled())
    expect(cutControls()).toHaveLength(0)
  })

  it('AC9 TP-019: the cut release’s page groups by audience and area, with summaries and tasks', async () => {
    serve()
    const { user } = open(RELEASE_ROUTE)

    await shown(ALL_KEYS)

    const shoppers = audience('Shoppers')
    const staff = audience('Staff')
    const nobodys = audience('No audience')
    expect(screen.getAllByRole('region', { name: /^(Shoppers|Staff|No audience)/ })).toEqual([
      shoppers,
      staff,
      nobodys,
    ])
    expect(areaNamesIn(shoppers)).toEqual(['Checkout', 'Payments', 'No area'])
    expect(areaNamesIn(staff)).toEqual(['Payments'])
    expect(areaNamesIn(nobodys)).toEqual(['Checkout', 'No area'])
    expect(rowOf(SHP1.key)).toHaveTextContent('Pay with a saved card')
    expect(rowOf(SHP6.key)).toHaveTextContent('Refunds show the card used')
    expect(rowOf(SHP4.key)).toHaveTextContent(SHP4.title)
    expect(document.body).toHaveTextContent(/cut by Mara/i)

    const tasks = within(rowOf(SHP1.key)).getByRole('button', { name: /task/i })
    expect(tasks).toHaveAttribute('aria-expanded', 'false')
    await user.click(tasks)

    await waitFor(() => expect(rowOf(SHP1.key)).toHaveTextContent('Card SHP-2'))
    expect(rowOf(SHP1.key)).toHaveTextContent('Card SHP-3')
  })

  it('AC10 TP-020: counts, filters and search, all kept in the address', async () => {
    serve()
    const filtering = open(RELEASE_ROUTE)
    await shown(ALL_KEYS)
    expect(document.body).toHaveTextContent(/(?<!\d)7 issues/i)
    expect(audience('Shoppers')).toHaveTextContent(count(4))
    expect(audience('Staff')).toHaveTextContent(count(1))
    expect(audience('No audience')).toHaveTextContent(count(2))
    expect(headingOf(groupOf('Shoppers', 'Checkout')!)).toMatch(count(2))
    expect(headingOf(groupOf('Shoppers', 'Payments')!)).toMatch(count(1))
    expect(headingOf(groupOf('No audience', 'Checkout')!)).toMatch(count(1))

    await choose(filtering.user, screen.getByTestId('ReleaseContents.AudienceFilter'), /^Shoppers/)
    await shown(['SHP-1', 'SHP-4', 'SHP-5', 'SHP-8'])
    await choose(filtering.user, screen.getByTestId('ReleaseContents.AreaFilter'), /^Checkout/)
    await shown(['SHP-1', 'SHP-4'])
    const byAudienceAndArea = address
    await choose(filtering.user, screen.getByTestId('ReleaseContents.OwnerFilter'), /^Milo/)
    expect(await screen.findByText(/No issue matches/)).toBeInTheDocument()
    await filtering.user.click(screen.getAllByRole('button', { name: /^clear/i })[0])
    await shown(ALL_KEYS)
    filtering.unmount()

    const reopened = open(byAudienceAndArea)
    await shown(['SHP-1', 'SHP-4'])
    expect(screen.getByTestId('ReleaseContents.AudienceFilter')).toHaveDisplayValue(/^Shoppers/)
    expect(screen.getByTestId('ReleaseContents.AreaFilter')).toHaveDisplayValue(/^Checkout/)
    reopened.unmount()

    const byArea = open(RELEASE_ROUTE)
    await shown(ALL_KEYS)
    await choose(byArea.user, screen.getByTestId('ReleaseContents.AreaFilter'), /^Payments/)
    await shown(['SHP-5', 'SHP-6'])
    byArea.unmount()

    const byOwner = open(RELEASE_ROUTE)
    await shown(ALL_KEYS)
    await choose(byOwner.user, screen.getByTestId('ReleaseContents.OwnerFilter'), /^Milo/)
    await shown(['SHP-5', 'SHP-6'])
    await choose(byOwner.user, screen.getByTestId('ReleaseContents.OwnerFilter'), /^Nobody/)
    await shown(['SHP-8', 'SHP-9'])
    byOwner.unmount()

    const searching = open(RELEASE_ROUTE)
    await shown(ALL_KEYS)
    const search = screen.getByTestId('ReleaseContents.SearchInput')
    const searchFor = async (text: string) => {
      await searching.user.clear(search)
      await searching.user.type(search, text)
    }
    await searchFor('saved card')
    await shown(['SHP-1'])
    await searchFor('card')
    await shown(ALL_KEYS)
    await searchFor('SHP-5')
    await shown(['SHP-5'])
    await searchFor('without its number')
    await shown(['SHP-5'])
    await searchFor('show the card')
    await shown(['SHP-6'])
    await waitFor(() => expect(address).toMatch(/show(\+|%20)the(\+|%20)card/))
    const bySearch = address
    searching.unmount()

    open(bySearch)
    await shown(['SHP-6'])
    expect(screen.getByTestId('ReleaseContents.SearchInput')).toHaveValue('show the card')
  })

  it('J2 TP-002 AC10: from the release, a tester picks Mine and sees only their own areas', async () => {
    serve()
    const list = open(RELEASES_ROUTE, NORA)

    await list.user.click(await screen.findByRole('link', { name: '2.4.0' }))
    await shown(ALL_KEYS)
    await choose(list.user, screen.getByTestId('ReleaseContents.OwnerFilter'), /^Mine/)

    await shown(NORAS_KEYS)
    expect(document.body).toHaveTextContent(/(?<!\d)3( of 7)? issues/i)
    expect(pathname()).toBe(RELEASE_ROUTE)
    const mine = address
    list.unmount()

    open(mine, NORA)
    await shown(NORAS_KEYS)
    expect(screen.getByTestId('ReleaseContents.OwnerFilter')).toHaveDisplayValue(/^Mine/)
  })

  it('J3 TP-003 AC11 AC13: a Member takes an area, moves an issue, names a part and is refused', async () => {
    drivingAFailedWrite()
    const { put } = serve({
      contents: cutContents({
        releaseAreas: [
          aReleaseArea({ areaId: CHECKOUT.id, owner: NORA }),
          aReleaseArea({ areaId: PAYMENTS.id }),
          aReleaseArea(),
        ],
      }),
    })
    put.mockImplementation((async (path: string, body: unknown) => {
      if (path === '/releases/rel1/areas') {
        const input = body as ReleaseAreaInput
        const owner = PEOPLE.find((person) => person.id === input.ownerId) ?? null
        const saved = aReleaseArea({ areaId: input.areaId, part: input.part, name: input.name, owner })
        world.contents = {
          ...world.contents,
          releaseAreas: world.contents.releaseAreas.map((area) =>
            area.areaId === saved.areaId && area.part === saved.part ? saved : area,
          ),
        }
        return saved
      }
      const moved = /^\/releases\/rel1\/issues\/(SHP-\d+)\/part$/.exec(path)?.[1]
      if (!moved) throw new Error(`unmocked write: ${path}`)
      const { part } = body as ReleasePartInput
      world.contents = {
        ...world.contents,
        releaseAreas: [...world.contents.releaseAreas, aReleaseArea({ areaId: CHECKOUT.id, part })],
        issues: world.contents.issues.map((entry) => (entry.key === moved ? { ...entry, part } : entry)),
      }
      return world.contents
    }) as never)
    const { user } = open(RELEASE_ROUTE, MILO)
    await shown(ALL_KEYS)
    const ownerOf = (key: string) =>
      within(groupHolding(key)).getByTestId('ReleaseContents.OwnerSelect')
    const writes = () => put.mock.calls.map(([path, body]) => [path, body])

    await choose(user, ownerOf(SHP5.key), /^Me\b/)

    await waitFor(() => expect(ownerOf(SHP5.key)).toHaveDisplayValue(/^(Me\b|Milo)/))
    expect(ownerOf(SHP6.key)).toHaveDisplayValue(/^(Me\b|Milo)/)
    expect(writes()).toEqual([
      ['/releases/rel1/areas', { areaId: PAYMENTS.id, part: 1, ownerId: MILO.id, name: null }],
    ])

    await user.click(within(rowOf(SHP7.key)).getByTestId('ReleaseContents.MoveToPartMenu'))
    await user.click(await screen.findByRole('menuitem', { name: /new part|part 2\b/i }))

    await waitFor(() => expect(groupHolding(SHP7.key)).toHaveTextContent(/part 2 of 2/i))
    expect(groupHolding(SHP1.key)).toHaveTextContent(/part 1 of 2/i)
    expect(writes()).toContainEqual(['/releases/rel1/issues/SHP-7/part', { part: 2 }])

    const partName = () =>
      within(groupHolding(SHP1.key)).getByTestId('ReleaseContents.PartNameInput')
    await user.type(partName(), 'Card flows{Enter}')

    await waitFor(() =>
      expect(writes()).toContainEqual([
        '/releases/rel1/areas',
        { areaId: CHECKOUT.id, part: 1, ownerId: NORA.id, name: 'Card flows' },
      ]),
    )
    expect(partName()).toHaveValue('Card flows')

    put.mockImplementationOnce((async () => {
      throw new ApiError(403, 'You no longer have access to this project.')
    }) as never)
    await choose(user, ownerOf(SHP1.key), /^Me\b/)

    await waitFor(() => expect(document.body).toHaveTextContent('You no longer have access'))
    await waitFor(() => expect(ownerOf(SHP1.key)).toHaveDisplayValue(/Nora/))
  })
})
