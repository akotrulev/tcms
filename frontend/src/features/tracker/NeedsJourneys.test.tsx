/**
 * Plan 042, task Q3: the web journeys J1–J3 and the screens' halves of AC1, AC3, AC5 and AC7–AC13
 * (`docs/specs/2026-12-20-issues-that-ship-together-design.md` `## Experience`; test plan
 * `docs/test-plans/042-issues-that-ship-together.md`, TP-001–008). The test titled J2 is the spec's J3
 * and the one titled J3 its J2, as the plan numbers them.
 *
 * Written before the screens exist: the app's own router at its own routes, controls found by the
 * spec's test ids, the API played by `api` doubles that `contractDoubles` checks against the contract.
 * Read-only to FE1 and FE2, which repair wiring only (a label, a role or a control they chose
 * differently from the spec). Where the spec names no control, these tests assume:
 * - the need search offers each issue as an option, button or menu item named by its key, and one
 *   activation adds it; Remove acts at once;
 * - a release page's `ReleaseContents.NeedMark` is the "Needs …" line itself, behind or not, and a
 *   story's tasks are behind a disclosure button that says "task";
 * - the cut page draws one `CutRelease.ReleaseSection` per release once there are two, each with its own
 *   version and date fields, and **Add to release** posts the include with no other write;
 * - a section's Hold back keeps its name, "Hold back <key>", and **Cut without them** is a checkbox.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  BoardIssueCard,
  CutInput,
  CutPreview,
  IssueNeed,
  IssueStatusRef,
  MergeWaitingReason,
  NeedLink,
  NeedPair,
  NeedStage,
  PermissionKey,
  Release,
  ReleaseContents,
  ReleaseIssue,
  StackRef,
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
  aCardNeed,
  aCutPreview,
  aCutResult,
  anAssistStatus,
  anIssue,
  anIssueNeed,
  anIssueSummary,
  anIssueType,
  aNeedLink,
  aProject,
  aProjectWorkflow,
  aRelease,
  aReleaseContents,
  aReleaseProof,
  aReleaseIssue,
  aReleaseReadiness,
  aReleaseSummary,
  aStack,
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

const CUT_AT = '2026-12-22T09:00:00Z'

const MILO = aUserRef({ id: 'u2', displayName: 'Milo', email: 'milo@acme.test' })
const MARA = aUserRef({ id: 'u3', displayName: 'Mara', email: 'mara@acme.test' })

const FRONTEND = { id: 'st-web', name: 'Frontend' }
const BACKEND = { id: 'st-api', name: 'Backend' }
const MOBILE = { id: 'st-app', name: 'Mobile' }

const RELEASES = {
  rel1: { stack: FRONTEND, version: '3.1.0', next: '3.2.0' },
  rel2: { stack: BACKEND, version: '2.5.0', next: '2.6.0' },
  rel3: { stack: MOBILE, version: '1.2.0', next: '1.3.0' },
} as const

type ReleaseId = keyof typeof RELEASES

const READY = aStatusRef({ id: 's-ready', name: 'Ready' })
const DONE = aStatusRef({ id: 's-done', name: 'Done', kind: 'DONE', position: 1, role: 'DONE' })

const TASK = anIssueType({ id: 'ty-task', name: 'Sub-task', level: 'TASK' })

/** An issue as the other end of a need shows it: where its work stands, written out. */
interface End {
  key: string
  title: string
  stack: StackRef
  status: IssueStatusRef
  stage: NeedStage
  releaseId: string | null
  version: string | null
  mergeWaiting: MergeWaitingReason | null
}

const loose = (key: string, title: string, stack: StackRef, overrides: Partial<End> = {}): End => ({
  key,
  title,
  stack,
  status: READY,
  stage: 'NOT_IN_RELEASE',
  releaseId: null,
  version: null,
  mergeWaiting: null,
  ...overrides,
})

const inOpen = (key: string, title: string, releaseId: ReleaseId): End =>
  loose(key, title, RELEASES[releaseId].stack, {
    stage: 'OPEN',
    releaseId,
    version: RELEASES[releaseId].version,
  })

const WEB12 = inOpen('WEB-12', 'Refund screen', 'rel1')
const WEB13 = inOpen('WEB-13', 'Receipt screen', 'rel1')
const WEB14 = inOpen('WEB-14', 'Voucher field', 'rel1')
const WEB15 = inOpen('WEB-15', 'Empty basket copy', 'rel1')
const WEB16 = inOpen('WEB-16', 'Receipt layout', 'rel1')
const API7 = inOpen('API-7', 'Refund endpoint', 'rel2')
const API9 = loose('API-9', 'Receipt numbers', BACKEND)
const API10 = inOpen('API-10', 'Voucher lookup', 'rel2')
const API11 = inOpen('API-11', 'Rate limit', 'rel2')
const APP3 = inOpen('APP-3', 'Refund push notice', 'rel3')

const linkTo = (end: End, behind = false): NeedLink => aNeedLink({ ...end, behind })

const need = (needing: End, needed: End, behind = false): IssueNeed =>
  anIssueNeed({ issue: linkTo(needing, behind), needs: linkTo(needed, behind) })

const listed = (end: End, overrides: Parameters<typeof aReleaseIssue>[0] = {}) =>
  aReleaseIssue({ key: end.key, title: end.title, ...overrides })

const previewOf = (releaseId: ReleaseId, issues: ReleaseIssue[], needs: IssueNeed[]) =>
  aCutPreview({
    contents: aReleaseContents({
      releaseId,
      stackId: RELEASES[releaseId].stack.id,
      stackName: RELEASES[releaseId].stack.name,
      version: RELEASES[releaseId].version,
      issues,
    }),
    nextVersion: RELEASES[releaseId].next,
    needs,
  })

const releaseOf = (releaseId: ReleaseId, overrides: Partial<Release> = {}) =>
  aRelease({
    id: releaseId,
    stackId: RELEASES[releaseId].stack.id,
    stackName: RELEASES[releaseId].stack.name,
    version: RELEASES[releaseId].version,
    ...overrides,
  })

const cutContents = (issues: ReleaseIssue[]) =>
  aReleaseContents({
    releaseId: 'rel1',
    stackId: FRONTEND.id,
    stackName: FRONTEND.name,
    version: RELEASES.rel1.version,
    status: 'CUT',
    cutAt: CUT_AT,
    cutBy: MARA,
    issues,
  })

interface World {
  keys: PermissionKey[]
  release: Release
  contents: ReleaseContents
  previews: Partial<Record<ReleaseId, CutPreview>>
  cards: BoardIssueCard[]
  issues: End[]
  links: [needing: string, needed: string][]
  behind: Set<string>
}

let world: World

const BOARD = aBoardConfig({
  columns: [
    { id: 'col-ready', name: 'Ready', position: 0, wipLimit: null, statuses: [READY], defaultStatusId: READY.id },
    { id: 'col-done', name: 'In release', position: 1, wipLimit: null, statuses: [DONE], defaultStatusId: DONE.id },
  ],
})

function endOf(key: string): End {
  const found = world.issues.find((end) => end.key === key)
  if (!found) throw new Error(`no issue ${key} in this test`)
  return found
}

const needLinkBetween = (other: string, needing: string, needed: string) =>
  linkTo(endOf(other), world.behind.has(`${needing}>${needed}`))

function issueRead(key: string) {
  const end = endOf(key)
  return anIssue({
    key,
    title: end.title,
    type: TASK,
    status: end.status,
    stackId: end.stack.id,
    stack: end.stack,
    needs: world.links
      .filter(([needing]) => needing === key)
      .map(([needing, needed]) => needLinkBetween(needed, needing, needed)),
    neededBy: world.links
      .filter(([, needed]) => needed === key)
      .map(([needing, needed]) => needLinkBetween(needing, needing, needed)),
  })
}

const candidates = () =>
  world.issues.map((end) =>
    anIssueSummary({ key: end.key, title: end.title, type: TASK, status: end.status, stack: end.stack }),
  )

function read(path: string): unknown {
  const bare = path.replace(/\?.*$/, '')
  if (bare === '/home/today') return aToday()
  if (bare === '/assist') return anAssistStatus({ enabled: false, models: [] })
  if (bare === '/me/permissions') {
    return heldPermissions(world.keys, {}, path.includes('projectId=') ? 'p1' : null)
  }
  if (bare === '/projects') return [aProject({ id: 'p1' })]
  if (bare === '/projects/p1') return aProject({ id: 'p1' })
  if (bare === '/issues') return /(parentKey|epicKey)=/.test(path) ? [] : candidates()
  if (/^\/issues\/[^/]+\/(comments|doc-links|test-cases)$/.test(bare)) return []
  const issueKey = /^\/issues\/([^/]+)$/.exec(bare)?.[1]
  if (issueKey) return issueRead(issueKey)
  if (bare === '/boards/b1') return BOARD
  if (bare === '/boards/b1/cards') return boardContents({ lanes: [aBoardLane({ cards: world.cards })] })
  if (bare === '/releases/rel1') return world.release
  if (bare === '/releases/rel2') return releaseOf('rel2')
  if (bare === '/releases/rel1/readiness') {
    return aReleaseReadiness({ releaseId: 'rel1', status: world.release.status })
  }
  if (bare === '/releases/rel1/contents') return world.contents
  const proven = /^\/releases\/(rel\d)\/proof$/.exec(bare)?.[1]
  if (proven) return aReleaseProof({ releaseId: proven })
  const previewed = /^\/releases\/(rel\d)\/cut-preview$/.exec(bare)?.[1] as ReleaseId | undefined
  if (previewed && world.previews[previewed]) return world.previews[previewed]

  switch (/^\/projects\/p1\/(.+)$/.exec(bare)?.[1]) {
    case 'workflow':
      return aProjectWorkflow({ statuses: [READY, DONE] })
    case 'settings':
      return projectSettings({ projectId: 'p1' })
    case 'stacks':
      return Object.entries(RELEASES).map(([id, { stack, version }], position) =>
        aStack({ ...stack, position, openRelease: { id, version, targetDate: null, status: 'OPEN' } }),
      )
    case 'members':
      return [MARA, MILO]
    case 'boards':
      return [aBoardSummary()]
    case 'releases':
      return Object.entries(RELEASES).map(([id, { stack, version }]) =>
        aReleaseSummary({ id, stackId: stack.id, stackName: stack.name, version }),
      )
    case 'classification':
    case 'labels':
      return []
  }
  throw new Error(`unmocked read: ${path}`)
}

function serve(overrides: Partial<World> = {}) {
  world = {
    keys: MEMBER_KEYS,
    release: releaseOf('rel1'),
    contents: cutContents([]),
    previews: {},
    cards: [],
    issues: [],
    links: [],
    behind: new Set(),
    ...overrides,
  }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never)
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    patch: vi.spyOn(api, 'patch').mockImplementation(refuse as never),
    del: vi.spyOn(api, 'del').mockImplementation(refuse as never),
  }
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(route: string, person: UserRef = MILO) {
  const view = render(
    <ColorSchemeProvider>
      <AnnouncerProvider>
        <NotificationsProvider>
          <SessionRecoveryContext.Provider value={sessionRecovery}>
            <TooltipProvider>
              <TestProviders client={createTestQueryClient()} route={route} userId={person.id}>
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

const textOf = (testId: string) => screen.queryByTestId(testId)?.textContent ?? ''

async function ready(testId: string): Promise<HTMLElement> {
  const control = await screen.findByTestId(testId)
  await waitFor(() => expect(control).toBeEnabled())
  return control
}

/** The control whose nearest surrounding text holding any of these keys holds this one and no other. */
function controlFor(controls: HTMLElement[], key: string, keys: RegExp): HTMLElement {
  const found = controls.find((control) => {
    let row: HTMLElement | null = control
    while (row && !row.textContent?.match(keys)) row = row.parentElement
    return [...new Set(row?.textContent?.match(keys))].join() === key
  })
  if (!found) throw new Error(`no control for ${key}`)
  return found
}

async function addNeed(user: User, button: string, key: string) {
  await user.click(await ready(button))
  await user.type(await screen.findByTestId('Needs.IssueSearchInput'), key)
  const name = new RegExp(`${key}(?!\\d)`)
  const offered = await waitFor(() => {
    const matches = ['option', 'button', 'menuitem'].flatMap((role) =>
      screen.queryAllByRole(role, { name }),
    )
    expect(matches).toHaveLength(1)
    return matches[0]
  })
  await user.click(offered)
}

const removeNeed = (user: User, list: string, key: string) =>
  user.click(
    controlFor(
      within(screen.getByTestId(list)).getAllByTestId('Needs.RemoveButton'),
      key,
      /(API|WEB)-\d+/g,
    ),
  )

/** What a board mark says, to a reader or in its tooltip. */
const spoken = (mark: HTMLElement) =>
  [mark.textContent, mark.getAttribute('aria-label'), mark.getAttribute('title')].join(' ')

const card = (key: string, overrides: Partial<BoardIssueCard> = {}) =>
  aBoardIssueCard({
    key,
    title: `Card ${key}`,
    columnId: 'col-ready',
    status: READY,
    ...overrides,
  })

const rowOf = (key: string): HTMLElement => {
  const found = screen
    .getAllByTestId('ReleaseContents.IssueRow')
    .find((row) => row.textContent?.match(/(API|WEB)-\d+/)?.[0] === key)
  if (!found) throw new Error(`no row for ${key}`)
  return found
}

const holdBack = (key: string) => screen.getByRole('checkbox', { name: `Hold back ${key}` })

const findHoldBack = (key: string) => screen.findByRole('checkbox', { name: `Hold back ${key}` })

function sectionHolding(key: string): HTMLElement {
  const found = screen
    .getAllByTestId('CutRelease.ReleaseSection')
    .find((section) => within(section).queryByRole('checkbox', { name: `Hold back ${key}` }))
  if (!found) throw new Error(`no release section holds ${key}`)
  return found
}

const offerIn = (testId: string, name: RegExp) =>
  within(screen.getByTestId(testId)).getByRole('button', { name })

const confirmButton = () => screen.getByTestId('CutRelease.ConfirmButton')

const byKey = (pairs: NeedPair[] = []) => [...pairs].sort((a, b) => a.key.localeCompare(b.key))

const sorted = (keys: string[] = []) => [...keys].sort()

const cutAnswer = (also: ReleaseId[] = []) =>
  aCutResult({
    contents: cutContents([]),
    next: releaseOf('rel1', { id: 'rel4', version: RELEASES.rel1.next }),
    also: also.map((id) => ({
      contents: aReleaseContents({ releaseId: id, status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      next: releaseOf(id, { id: 'rel5', version: RELEASES[id].next }),
    })),
  })

/** WEB-12 (Frontend) needs API-7 (Backend), each in its stack's open release. */
const bothSides = () => ({
  keys: MANAGER_KEYS,
  previews: {
    rel1: previewOf('rel1', [listed(WEB12), listed(WEB15)], [need(WEB12, API7)]),
    rel2: previewOf('rel2', [listed(API7), listed(API11)], [need(WEB12, API7)]),
  },
})

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('Issues that ship together (plan 042)', () => {
  it('J1 TP-001 AC1 AC3: a Member adds and removes a need from either issue and both pages show it', async () => {
    drivingAFailedWrite()
    const { put, del } = serve({
      issues: [
        loose('WEB-12', 'Refund screen', FRONTEND),
        loose('WEB-13', 'Receipt screen', FRONTEND, { stage: 'CUT', releaseId: 'rel9', version: '3.0.0' }),
        API7,
        API9,
      ],
      behind: new Set(['WEB-13>API-7']),
    })
    put.mockImplementation((async (path: string) => {
      const [, needing, needed] = /^\/issues\/([^/]+)\/needs\/([^/]+)$/.exec(path) ?? []
      if (needed === API9.key) {
        throw new ApiError(422, 'API-9 has no stack.', null, null, null, null, null, null, null, 'need-without-stack')
      }
      world.links.push([needing, needed])
      return issueRead(needing)
    }) as never)
    del.mockImplementation((async (path: string) => {
      const [, needing, needed] = /^\/issues\/([^/]+)\/needs\/([^/]+)$/.exec(path) ?? []
      world.links = world.links.filter(([from, to]) => from !== needing || to !== needed)
      return issueRead(needing)
    }) as never)
    const needing = open('/issues/WEB-12')

    await addNeed(needing.user, 'Needs.AddNeedButton', 'API-7')

    await waitFor(() => expect(textOf('Needs.NeedsList')).toContain('API-7'))
    const needs = screen.getByTestId('Needs.NeedsList')
    expect(needs).toHaveTextContent('Refund endpoint')
    expect(needs).toHaveTextContent('Backend')
    expect(needs).toHaveTextContent('Ready')
    expect(needs).toHaveTextContent('In Backend 2.5.0')
    expect(needs).not.toHaveTextContent(/behind/i)

    await addNeed(needing.user, 'Needs.AddNeedButton', 'API-9')

    await waitFor(() => expect(document.body).toHaveTextContent('API-9 has no stack.'))
    expect(screen.getByTestId('Needs.IssueSearchInput')).toBeInTheDocument()
    needing.unmount()

    const needed = open('/issues/API-7')
    await waitFor(() => expect(textOf('Needs.NeededByList')).toContain('WEB-12'))
    const neededBy = () => screen.getByTestId('Needs.NeededByList')
    expect(neededBy()).toHaveTextContent('Refund screen')
    expect(neededBy()).toHaveTextContent('Frontend')
    expect(neededBy()).toHaveTextContent('Ready')
    expect(neededBy()).toHaveTextContent('Not in a release')

    await addNeed(needed.user, 'Needs.AddNeededByButton', 'WEB-13')

    await waitFor(() => expect(textOf('Needs.NeededByList')).toContain('WEB-13'))
    expect(neededBy()).toHaveTextContent('In testing in Frontend 3.0.0')
    expect(neededBy()).toHaveTextContent(/behind/i)

    await removeNeed(needed.user, 'Needs.NeededByList', 'WEB-13')

    await waitFor(() => expect(textOf('Needs.NeededByList')).not.toContain('WEB-13'))
    expect(neededBy()).toHaveTextContent('WEB-12')
    needed.unmount()

    const again = open('/issues/WEB-12')
    await waitFor(() => expect(textOf('Needs.NeedsList')).toContain('API-7'))

    await removeNeed(again.user, 'Needs.NeedsList', 'API-7')

    await waitFor(() => expect(textOf('Needs.NeedsList')).not.toContain('API-7'))
    again.unmount()

    open('/issues/API-7')
    await ready('Needs.AddNeededByButton')
    expect(textOf('Needs.NeededByList')).not.toContain('WEB-12')
    expect(put.mock.calls.map(([path]) => path)).toEqual([
      '/issues/WEB-12/needs/API-7',
      '/issues/WEB-12/needs/API-9',
      '/issues/WEB-13/needs/API-7',
    ])
    expect(del.mock.calls.map(([path]) => path)).toEqual([
      '/issues/WEB-13/needs/API-7',
      '/issues/WEB-12/needs/API-7',
    ])
  })

  it('AC5 TP-004: the board card names what it needs and what needs it, and marks a behind need in words', async () => {
    serve({
      cards: [
        card('WEB-12', { needs: [aCardNeed({ key: 'API-7', behind: true })] }),
        card('WEB-13', { needs: [aCardNeed({ key: 'API-8' })] }),
        card('WEB-14', {
          needs: [aCardNeed({ key: 'API-8' }), aCardNeed({ key: 'API-9', behind: true })],
        }),
        card('WEB-15'),
        card('API-7', { neededBy: [aCardNeed({ key: 'WEB-12', behind: true })] }),
        card('API-8', { neededBy: [aCardNeed({ key: 'WEB-13' }), aCardNeed({ key: 'WEB-14' })] }),
      ],
    })
    open('/projects/p1/board')

    const one = await screen.findByTestId('ProjectBoard.Card.WEB-12.Needs')
    expect(one).toHaveTextContent('Needs API-7')
    expect(one).toHaveTextContent(/behind/i)

    const onTime = screen.getByTestId('ProjectBoard.Card.WEB-13.Needs')
    expect(onTime).toHaveTextContent('Needs API-8')
    expect(onTime).not.toHaveTextContent(/behind/i)

    const two = screen.getByTestId('ProjectBoard.Card.WEB-14.Needs')
    expect(two).toHaveTextContent('Needs 2')
    expect(two).toHaveTextContent(/behind/i)
    expect(spoken(two)).toContain('API-8')
    expect(spoken(two)).toContain('API-9')

    expect(screen.getByTestId('ProjectBoard.Card.API-7.NeededBy')).toHaveTextContent('Needed by WEB-12')
    const neededByTwo = screen.getByTestId('ProjectBoard.Card.API-8.NeededBy')
    expect(neededByTwo).toHaveTextContent('Needed by 2')
    expect(spoken(neededByTwo)).toContain('WEB-13')
    expect(spoken(neededByTwo)).toContain('WEB-14')

    expect(screen.getByText('Card WEB-15')).toBeInTheDocument()
    expect(screen.queryByTestId('ProjectBoard.Card.WEB-15.Needs')).not.toBeInTheDocument()
    expect(screen.queryByTestId('ProjectBoard.Card.WEB-15.NeededBy')).not.toBeInTheDocument()
  })

  it('AC13 TP-008: a cut release’s rows show needs, a story’s tasks’ included, and the mark goes when the other release catches up', async () => {
    const shipped = loose('API-8', 'Payment ledger', BACKEND, {
      stage: 'CLOSED',
      releaseId: 'rel8',
      version: '2.3.0',
    })
    const rows = (refunds: NeedLink) => [
      listed(WEB12, { needs: [refunds] }),
      listed(WEB13, {
        tasks: [{ key: WEB16.key, title: WEB16.title, type: TASK, needs: [linkTo(API9, true)] }],
      }),
      listed(WEB14, { needs: [linkTo(shipped)] }),
      listed(WEB15),
    ]
    serve({
      release: releaseOf('rel1', { status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      contents: cutContents(rows(linkTo(API7, true))),
    })
    const before = open('/projects/p1/releases/rel1')

    await waitFor(() => expect(rowOf('WEB-12')).toHaveTextContent('Needs API-7'))
    expect(within(rowOf('WEB-12')).getByTestId('ReleaseContents.NeedMark')).toHaveTextContent('API-7')
    expect(rowOf('WEB-12')).toHaveTextContent('In Backend 2.5.0')
    expect(rowOf('WEB-12')).toHaveTextContent(/behind/i)
    expect(rowOf('WEB-14')).toHaveTextContent('Needs API-8')
    expect(rowOf('WEB-14')).toHaveTextContent('Released in Backend 2.3.0')
    expect(rowOf('WEB-14')).not.toHaveTextContent(/behind/i)
    expect(within(rowOf('WEB-15')).queryByTestId('ReleaseContents.NeedMark')).not.toBeInTheDocument()

    await before.user.click(within(rowOf('WEB-13')).getByRole('button', { name: /task/i }))

    await waitFor(() => expect(rowOf('WEB-13')).toHaveTextContent('Needs API-9'))
    expect(rowOf('WEB-13')).toHaveTextContent('Not in a release')
    expect(rowOf('WEB-13')).toHaveTextContent(/behind/i)
    before.unmount()

    world.contents = cutContents(rows(linkTo({ ...API7, stage: 'CUT' })))
    open('/projects/p1/releases/rel1')

    await waitFor(() => expect(rowOf('WEB-12')).toHaveTextContent('In testing in Backend 2.5.0'))
    expect(rowOf('WEB-12')).toHaveTextContent('Needs API-7')
    expect(rowOf('WEB-12')).not.toHaveTextContent(/behind/i)
  })

  it('J2 TP-002 AC7 AC8: the cut page lists unmet needs and the needed side’s notes, and confirm needs Cut without them', async () => {
    drivingAFailedWrite()
    const issues = [
      listed(WEB12),
      listed(WEB13, { tasks: [{ key: WEB16.key, title: WEB16.title, type: TASK }] }),
      listed(WEB14),
      listed(WEB15),
    ]
    const asLoaded = [need(WEB12, API7), need(WEB16, API9, true), need(APP3, WEB12)]
    const { post } = serve({
      keys: MANAGER_KEYS,
      previews: { rel1: previewOf('rel1', issues, asLoaded) },
    })
    post.mockImplementation((async () => {
      world.release = releaseOf('rel1', { status: 'CUT', cutAt: CUT_AT, cutBy: MARA })
      world.contents = cutContents(issues.filter((entry) => entry.key !== WEB15.key))
      return cutAnswer()
    }) as never)
    post.mockImplementationOnce((async () => {
      world.previews.rel1 = previewOf('rel1', issues, [...asLoaded, need(WEB14, API10)])
      throw new ApiError(409, 'WEB-14 needs API-10.', null, null, null, null, null, null, null, 'release-needs-unmet')
    }) as never)
    const { user } = open('/projects/p1/releases/rel1/cut', MARA)

    const unmet = await screen.findByTestId('CutRelease.NeedsList')
    expect(unmet).toHaveTextContent('WEB-12')
    expect(unmet).toHaveTextContent('API-7')
    expect(unmet).toHaveTextContent('in Backend 2.5.0, not in this cut')
    expect(unmet).toHaveTextContent('WEB-16')
    expect(unmet).toHaveTextContent('API-9')
    expect(unmet).toHaveTextContent('not merged yet')
    expect(unmet).not.toHaveTextContent('APP-3')
    const notes = screen.getByTestId('CutRelease.NeedNotesList')
    expect(notes).toHaveTextContent('APP-3 needs WEB-12 and is in Mobile 1.2.0')
    expect(offerIn('CutRelease.NeedNotesList', /cut mobile 1\.2\.0 too/i)).toBeEnabled()
    expect(confirmButton()).toBeDisabled()

    await user.click(holdBack(WEB15.key))
    expect(confirmButton()).toBeDisabled()
    await user.click(screen.getByTestId('CutRelease.WithoutNeedsCheckbox'))
    await user.click(confirmButton())

    await waitFor(() => expect(textOf('CutRelease.NeedsList')).toContain('API-10'))
    expect(holdBack(WEB15.key)).toBeChecked()
    expect(screen.getByTestId('CutRelease.WithoutNeedsCheckbox')).not.toBeChecked()
    expect(confirmButton()).toBeDisabled()

    await user.click(screen.getByTestId('CutRelease.WithoutNeedsCheckbox'))
    await waitFor(() => expect(confirmButton()).toBeEnabled())
    await user.click(confirmButton())

    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('Cut'))
    const bodies = post.mock.calls.map(([, body]) => body as CutInput)
    expect(bodies).toHaveLength(2)
    expect(byKey(bodies[0].acknowledgedNeeds)).toEqual([
      { key: 'WEB-12', needsKey: 'API-7' },
      { key: 'WEB-16', needsKey: 'API-9' },
    ])
    expect(byKey(bodies[1].acknowledgedNeeds)).toEqual([
      { key: 'WEB-12', needsKey: 'API-7' },
      { key: 'WEB-14', needsKey: 'API-10' },
      { key: 'WEB-16', needsKey: 'API-9' },
    ])
    expect(bodies[1].holdBack).toEqual([WEB15.key])
    expect(bodies[1].also ?? []).toEqual([])
  })

  it('J3 TP-003 AC9: Cut … too adds a release and one confirmation cuts both', async () => {
    const { post } = serve(bothSides())
    post.mockImplementation((async () => {
      world.release = releaseOf('rel1', { status: 'CUT', cutAt: CUT_AT, cutBy: MARA })
      world.contents = cutContents([listed(WEB12), listed(WEB15)])
      return cutAnswer(['rel2'])
    }) as never)
    const { user } = open('/projects/p1/releases/rel1/cut', MARA)
    await screen.findByTestId('CutRelease.NeedsList')
    expect(confirmButton()).toHaveTextContent(/^Cut release$/)

    await user.click(offerIn('CutRelease.NeedsList', /cut backend 2\.5\.0 too/i))
    await findHoldBack(API7.key)
    const added = sectionHolding(API7.key)
    expect(within(added).getByTestId('CutRelease.NextVersionInput')).toHaveValue('2.6.0')
    expect(within(sectionHolding(WEB12.key)).getByTestId('CutRelease.NextVersionInput')).toHaveValue('3.2.0')
    expect(
      within(sectionHolding(WEB12.key)).queryByTestId('CutRelease.RemoveReleaseButton'),
    ).not.toBeInTheDocument()

    await user.click(within(added).getByTestId('CutRelease.RemoveReleaseButton'))

    await waitFor(() =>
      expect(screen.queryByRole('checkbox', { name: 'Hold back API-7' })).not.toBeInTheDocument(),
    )
    await waitFor(() => expect(textOf('CutRelease.NeedsList')).toContain('API-7'))

    await user.click(offerIn('CutRelease.NeedsList', /cut backend 2\.5\.0 too/i))
    await findHoldBack(API7.key)
    const version = within(sectionHolding(API7.key)).getByTestId('CutRelease.NextVersionInput')
    await user.clear(version)
    await user.type(version, '3.0.0')
    await user.type(
      within(sectionHolding(API7.key)).getByTestId('CutRelease.TargetDateInput'),
      '2027-01-15',
    )
    await user.click(holdBack(API11.key))

    await waitFor(() => expect(confirmButton()).toBeEnabled())
    expect(confirmButton()).toHaveTextContent('Cut releases')
    await user.click(confirmButton())

    await waitFor(() => expect(screen.getByTestId('Release.State')).toHaveTextContent('Cut'))
    expect(post.mock.calls).toHaveLength(1)
    const [path, sent] = post.mock.calls[0]
    const body = sent as CutInput
    expect(path).toBe('/releases/rel1/cut')
    expect(sorted(body.seenKeys)).toEqual(['WEB-12', 'WEB-15'])
    expect(body.holdBack).toEqual([])
    expect(body.nextVersion).toBeNull()
    expect(body.acknowledgedNeeds ?? []).toEqual([])
    expect(body.also).toHaveLength(1)
    expect(body.also?.[0]).toEqual({
      releaseId: 'rel2',
      seenKeys: expect.any(Array),
      holdBack: ['API-11'],
      nextVersion: '3.0.0',
      nextTargetDate: '2027-01-15',
    })
    expect(sorted(body.also?.[0].seenKeys)).toEqual(['API-11', 'API-7'])
  })

  it('AC10 TP-005: adding the release clears warnings, holding back a needed issue brings one back', async () => {
    serve(bothSides())
    const { user } = open('/projects/p1/releases/rel1/cut', MARA)
    await screen.findByTestId('CutRelease.NeedsList')
    expect(textOf('CutRelease.NeedsList')).toContain('API-7')

    await user.click(offerIn('CutRelease.NeedsList', /cut backend 2\.5\.0 too/i))
    await findHoldBack(API7.key)

    await waitFor(() => expect(textOf('CutRelease.NeedsList')).not.toContain('API-7'))
    expect(screen.queryByTestId('CutRelease.WithoutNeedsCheckbox')).not.toBeInTheDocument()
    await waitFor(() => expect(confirmButton()).toBeEnabled())

    await user.click(holdBack(API7.key))

    await waitFor(() => expect(textOf('CutRelease.NeedsList')).toContain('API-7'))
    expect(screen.getByTestId('CutRelease.NeedsList')).toHaveTextContent('held back')
    expect(screen.getByTestId('CutRelease.WithoutNeedsCheckbox')).not.toBeChecked()
    expect(confirmButton()).toBeDisabled()

    await user.click(holdBack(API7.key))

    await waitFor(() => expect(textOf('CutRelease.NeedsList')).not.toContain('API-7'))
    expect(confirmButton()).toBeEnabled()
  })

  it('AC11 TP-006: the needing issue’s note offers to cut that too, with nothing to acknowledge', async () => {
    serve(bothSides())
    const { user } = open('/projects/p1/releases/rel2/cut', MARA)

    const notes = await screen.findByTestId('CutRelease.NeedNotesList')
    expect(notes).toHaveTextContent('WEB-12 needs API-7 and is in Frontend 3.1.0')
    expect(textOf('CutRelease.NeedsList')).not.toContain('WEB-12')
    expect(screen.queryByTestId('CutRelease.WithoutNeedsCheckbox')).not.toBeInTheDocument()
    expect(confirmButton()).toBeEnabled()

    await user.click(offerIn('CutRelease.NeedNotesList', /cut frontend 3\.1\.0 too/i))
    await findHoldBack(WEB12.key)

    await waitFor(() => expect(textOf('CutRelease.NeedNotesList')).not.toContain('WEB-12'))
    expect(screen.queryByTestId('CutRelease.WithoutNeedsCheckbox')).not.toBeInTheDocument()
    await waitFor(() => expect(confirmButton()).toBeEnabled())
    expect(confirmButton()).toHaveTextContent('Cut releases')
  })

  it('AC12 TP-007: Add to release brings in a done or waiting issue', async () => {
    const finished = loose('API-7', API7.title, BACKEND, { status: DONE })
    const waiting = loose('API-9', API9.title, BACKEND, { mergeWaiting: 'NEEDS_SECOND_PERSON' })
    const frontend = (refunds: End, receipts: End) =>
      previewOf('rel1', [listed(WEB12), listed(WEB13)], [need(WEB12, refunds), need(WEB13, receipts)])
    const { post } = serve({
      keys: MANAGER_KEYS,
      previews: {
        rel1: frontend(finished, waiting),
        rel2: previewOf('rel2', [listed(API7)], [need(WEB12, API7)]),
      },
    })
    const included = new Map<string, End>()
    post.mockImplementation((async (path: string) => {
      const key = /^\/issues\/([^/]+)\/release\/include$/.exec(path)?.[1]
      if (!key) throw new Error(`unmocked write: ${path}`)
      included.set(key, inOpen(key, key === finished.key ? finished.title : waiting.title, 'rel2'))
      world.previews.rel1 = frontend(
        included.get(finished.key) ?? finished,
        included.get(waiting.key) ?? waiting,
      )
      return anIssue({ key, type: TASK, stackId: BACKEND.id, stack: BACKEND })
    }) as never)
    const { user } = open('/projects/p1/releases/rel1/cut', MARA)
    const unmet = () => screen.getByTestId('CutRelease.NeedsList')
    const addButton = (key: string) =>
      controlFor(
        within(unmet()).getAllByRole('button', { name: /add\b.*to release/i }),
        key,
        /API-\d+/g,
      )
    await screen.findByTestId('CutRelease.NeedsList')
    expect(unmet()).toHaveTextContent('done, not in a release')
    expect(within(unmet()).queryByRole('button', { name: /too$/i })).not.toBeInTheDocument()

    await user.click(addButton('API-7'))

    await waitFor(() => expect(unmet()).toHaveTextContent('in Backend 2.5.0, not in this cut'))
    expect(offerIn('CutRelease.NeedsList', /cut backend 2\.5\.0 too/i)).toBeEnabled()

    await user.click(addButton('API-9'))

    await waitFor(() => expect(unmet()).not.toHaveTextContent('done, not in a release'))
    expect(within(unmet()).queryByRole('button', { name: /add\b.*to release/i })).not.toBeInTheDocument()
    expect(post.mock.calls.map(([path]) => path)).toEqual([
      '/issues/API-7/release/include',
      '/issues/API-9/release/include',
    ])
  })
})
