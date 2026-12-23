/**
 * Plan 048 FE1: the Refinement panel's states and decisions (component tests; J2 and J3 are Q5's).
 * TP-095–098 are the screen halves no journey proves.
 */
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { keys } from '../../api/queries/keys'
import type { AiJob, Issue, PermissionKey, Refinement, RefinementItem } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import {
  aProjectWorkflow,
  aRefinement,
  aRefinementAcceptResult,
  aRefinementItem,
  aRefinementNeed,
  aRefinementRound,
  aStack,
  aStackRef,
  aUserRef,
  anAiJob,
  anAiJobPage,
  anAssistStatus,
  anIssue,
  anIssueType,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedRead, drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { forgetModelKey, saveModelKey } from '../assistant/keyStore'
import { RefinementPanel } from './RefinementPanel'

const EPIC = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC' })
const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })
const TASK_STORY = anIssueType({ id: 'ty-task', name: 'Task', level: 'STORY' })
const SUBTASK = anIssueType({ id: 'ty-sub', name: 'Sub-task', level: 'TASK' })
const BUG_SUB = anIssueType({ id: 'ty-bug', name: 'Bug sub-task', level: 'TASK' })

const BACKEND = aStackRef({ id: 'st-be', name: 'Backend' })
const STACKS = [
  aStack({ id: BACKEND.id, name: BACKEND.name }),
  aStack({ id: 'st-fe', name: 'Frontend', position: 1 }),
]

const CRITERION = aRefinementItem({ id: 'ri-c', title: 'A file over 10 MB is refused' })
const ENDPOINT = aRefinementItem({
  id: 'ri-a',
  kind: 'ISSUE',
  title: 'Add the import endpoint',
  type: SUBTASK,
  stack: BACKEND,
})
const SCREEN = aRefinementItem({
  id: 'ri-b',
  kind: 'ISSUE',
  title: 'Build the upload screen',
  description: 'A drop zone.',
  type: SUBTASK,
  stack: BACKEND,
  criteria: ['A wrong file is named'],
  needs: [
    aRefinementNeed({ itemId: ENDPOINT.id, title: ENDPOINT.title }),
    aRefinementNeed({ itemId: null, issueKey: 'PRJ-9', title: 'Store invoices' }),
  ],
})

const waitingFor = (items: RefinementItem[], overrides: Partial<Refinement> = {}) =>
  aRefinement({
    latest: aRefinementRound({ createdBy: aUserRef({ displayName: 'Nora' }) }),
    waiting: items,
    ...overrides,
  })

const job = (overrides: Partial<AiJob> = {}) =>
  anAiJob({ id: 'aj1', kind: 'story.refine', subjectKey: 'PRJ-1', waitingReason: 'NEEDS_A_PERSON', ...overrides })

interface World {
  refinement: Refinement
  jobs: AiJob[]
  keys?: PermissionKey[]
  jobsFail?: boolean
  refinementFails?: boolean
}

let world: World

function serve(overrides: Partial<World> = {}) {
  world = { refinement: aRefinement(), jobs: [], ...overrides }
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus()
    if (path.startsWith('/me/permissions')) return heldPermissions(world.keys ?? MEMBER_KEYS)
    if (path === '/issues/PRJ-1/refinement') {
      if (world.refinementFails) throw new Error('down')
      return world.refinement
    }
    if (path.startsWith('/projects/p1/ai-jobs?')) {
      if (world.jobsFail) throw new Error('down')
      return anAiJobPage({ items: world.jobs, total: world.jobs.length })
    }
    if (path === '/projects/p1/workflow') {
      return aProjectWorkflow({ types: [EPIC, STORY, TASK_STORY, SUBTASK, BUG_SUB] })
    }
    if (path === '/projects/p1/stacks') return STACKS
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

const answering = () => vi.spyOn(api, 'post').mockResolvedValue(aRefinementAcceptResult() as never)

function open(issue: Partial<Issue> = {}) {
  const client = createTestQueryClient()
  render(
    <TestProviders client={client} route="/issues/PRJ-1" userId="u1">
      <TooltipProvider>
        <RefinementPanel issue={anIssue({ type: STORY, ...issue })} />
      </TooltipProvider>
    </TestProviders>,
  )
  return { client, user: userEvent.setup() }
}

const rows = () => screen.queryAllByTestId('Refinement.ItemRow')
const rowsArrive = (count: number) => waitFor(() => expect(rows()).toHaveLength(count))
const row = (title: string) => {
  const found = rows().find(
    (each) => each.textContent?.includes(title) || within(each).queryByDisplayValue(title),
  )
  if (!found) throw new Error(`no row for ${title}`)
  return within(found)
}

async function press(user: ReturnType<typeof userEvent.setup>, control: () => HTMLElement) {
  await waitFor(() => expect(control()).toBeEnabled())
  await user.click(control())
}

beforeEach(() => {
  vi.restoreAllMocks()
  forgetModelKey('u1')
})

afterEach(() => {
  vi.unstubAllGlobals()
  forgetModelKey('u1')
})

describe('what the panel says', () => {
  it('TP-095 AC4: lists the round’s questions with who filed it', async () => {
    serve({
      refinement: waitingFor([CRITERION], {
        latest: aRefinementRound({
          round: 3,
          summary: 'Two open points',
          questions: ['Who may import?', 'Is a duplicate refused?'],
          createdBy: aUserRef({ displayName: 'Nora' }),
        }),
      }),
    })
    open()

    const questions = await screen.findByTestId('Refinement.Questions')
    expect(within(questions).getAllByRole('listitem').map((item) => item.textContent)).toEqual([
      'Who may import?',
      'Is a duplicate refused?',
    ])
    expect(screen.getByTestId('Refinement.Round')).toHaveTextContent('Round 3 · filed by Nora')
    expect(screen.getByTestId('Refinement')).toHaveTextContent('Two open points')
  })

  it.each([
    [{ createdBy: aUserRef({ displayName: 'Nora' }), byAssistant: true }, 'filed by Nora’s assistant'],
    [{ createdBy: null, byAssistant: true }, 'filed by an assistant'],
    [{ createdBy: null, byAssistant: false }, 'filed by somebody'],
  ])('names the filer of %o', async (latest, words) => {
    serve({ refinement: waitingFor([CRITERION], { latest: aRefinementRound(latest) }) })
    open()

    expect(await screen.findByTestId('Refinement.Round')).toHaveTextContent(words)
  })

  it('says nothing was proposed yet, with no count line', async () => {
    serve()
    open()

    expect(await screen.findByTestId('Refinement.Never')).toBeInTheDocument()
    expect(screen.queryByTestId('Refinement.Decided')).not.toBeInTheDocument()
  })

  it('says everything was decided and keeps the count', async () => {
    serve({ refinement: waitingFor([], { acceptedCount: 4, rejectedCount: 1 }) })
    open()

    expect(await screen.findByTestId('Refinement.AllDecided')).toBeInTheDocument()
    expect(screen.getByTestId('Refinement.Decided')).toHaveTextContent('4 accepted, 1 rejected so far')
    expect(screen.queryByTestId('Refinement.AcceptAllButton')).not.toBeInTheDocument()
  })

  it('splits an epic’s proposed issues into stories and tasks', async () => {
    const story = aRefinementItem({ id: 'ri-s', kind: 'ISSUE', title: 'Import by email', type: STORY })
    serve({ refinement: waitingFor([story, { ...ENDPOINT, type: TASK_STORY }]) })
    open({ type: EPIC })

    await rowsArrive(2)
    expect(screen.getByTestId('Refinement.Stories')).toHaveTextContent('Import by email')
    expect(screen.getByTestId('Refinement.Tasks')).toHaveTextContent('Add the import endpoint')
  })

  it('scopes a failed read to the list and keeps Ask', async () => {
    drivingAFailedRead()
    serve({ refinementFails: true })
    open()

    expect(await screen.findByTestId('Refinement.Content.Error')).toBeInTheDocument()
    expect(screen.getByTestId('Refinement.AskButton')).toBeInTheDocument()
  })
})

describe('where nothing can be accepted any more (TP-097 AC16)', () => {
  it.each(['DONE', 'RELEASE_FROZEN', 'NOT_REFINABLE'] as const)(
    'draws no panel on %s when nothing waits',
    async (blockedBy) => {
      serve({ refinement: waitingFor([], { refinable: false, blockedBy }) })
      open()

      await waitFor(() => expect(screen.queryByTestId('Refinement')).not.toBeInTheDocument())
    },
  )

  it.each([
    ['DONE', 'This issue is done'],
    ['RELEASE_FROZEN', 'Its release is cut'],
  ] as const)('offers Reject alone on %s', async (blockedBy, words) => {
    serve({ refinement: waitingFor([CRITERION, ENDPOINT], { refinable: false, blockedBy }) })
    open()

    await rowsArrive(2)
    expect(screen.getByTestId('Refinement.Blocked')).toHaveTextContent(words)
    expect(screen.getAllByTestId('Refinement.RejectButton')).toHaveLength(2)
    for (const gone of ['AskButton', 'AcceptButton', 'EditButton', 'AcceptAllButton', 'SelectCheckbox']) {
      expect(screen.queryByTestId(`Refinement.${gone}`)).not.toBeInTheDocument()
    }
  })
})

describe('editing before accepting', () => {
  it('TP-096 AC12: a removed need is sent removed', async () => {
    serve({ refinement: waitingFor([ENDPOINT, SCREEN]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(2)

    await press(user, () => row(SCREEN.title).getByTestId('Refinement.EditButton'))
    await user.click(screen.getByRole('button', { name: `Remove the need for ${ENDPOINT.title}` }))
    await press(user, () => row(SCREEN.title).getByTestId('Refinement.AcceptButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({
      items: [{ itemId: SCREEN.id, needs: [{ issueKey: 'PRJ-9' }] }],
    })
  })

  it('keeps the other need by its item when the existing issue is removed', async () => {
    serve({ refinement: waitingFor([SCREEN]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => row(SCREEN.title).getByTestId('Refinement.EditButton'))
    await user.click(screen.getByRole('button', { name: 'Remove the need for Store invoices' }))
    await press(user, () => screen.getByTestId('Refinement.AcceptAllButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({
      items: [{ itemId: SCREEN.id, needs: [{ itemId: ENDPOINT.id }] }],
    })
  })

  it('sends the edited type, description and criteria, and a cleared stack as null', async () => {
    serve({ refinement: waitingFor([SCREEN]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => row(SCREEN.title).getByTestId('Refinement.EditButton'))
    await waitFor(() => expect(screen.getByTestId('Refinement.TypeSelect')).toBeInTheDocument())
    await user.selectOptions(screen.getByTestId('Refinement.TypeSelect'), BUG_SUB.name)
    await user.selectOptions(screen.getByTestId('Refinement.StackSelect'), '')
    await user.clear(screen.getByTestId('Refinement.DescriptionInput'))
    await user.type(screen.getByTestId('Refinement.DescriptionInput'), 'A file picker.')
    await user.clear(screen.getByTestId('Refinement.CriteriaInput'))
    await user.type(screen.getByTestId('Refinement.CriteriaInput'), 'One file{Enter}{Enter}  Ten files ')
    await press(user, () => screen.getByTestId('Refinement.AcceptAllButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({
      items: [
        {
          itemId: SCREEN.id,
          typeId: BUG_SUB.id,
          stackId: null,
          description: 'A file picker.',
          criteria: ['One file', 'Ten files'],
        },
      ],
    })
  })

  it('edits a criterion’s text alone', async () => {
    serve({ refinement: waitingFor([CRITERION]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.EditButton'))
    await user.type(screen.getByRole('textbox', { name: 'Criterion' }), ', with its size')
    await press(user, () => screen.getByTestId('Refinement.AcceptButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({
      items: [{ itemId: CRITERION.id, title: 'A file over 10 MB is refused, with its size' }],
    })
    expect(screen.queryByTestId('Refinement.DescriptionInput')).not.toBeInTheDocument()
  })

  it('discards the edits and accepts what was proposed', async () => {
    serve({ refinement: waitingFor([CRITERION]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.EditButton'))
    await user.type(screen.getByRole('textbox', { name: 'Criterion' }), ' always')
    await user.click(screen.getByRole('button', { name: `Discard the edits to ${CRITERION.title}` }))
    await press(user, () => screen.getByTestId('Refinement.AcceptButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({ items: [{ itemId: CRITERION.id }] })
  })

  it('offers no stack on an epic’s story, which carries none', async () => {
    const story = aRefinementItem({ id: 'ri-s', kind: 'ISSUE', title: 'Import by email', type: STORY })
    serve({ refinement: waitingFor([story]) })
    const { user } = open({ type: EPIC })
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.EditButton'))

    await waitFor(() => expect(screen.getByTestId('Refinement.TypeSelect')).toBeInTheDocument())
    expect(screen.queryByTestId('Refinement.StackSelect')).not.toBeInTheDocument()
  })

  it('keeps an archived proposed stack selectable as what it is', async () => {
    serve({ refinement: waitingFor([{ ...ENDPOINT, stack: aStackRef({ id: 'st-old', name: 'Legacy' }) }]) })
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.EditButton'))

    expect(screen.getByTestId('Refinement.StackSelect')).toHaveDisplayValue('Legacy')
  })
})

describe('deciding', () => {
  it('accepts exactly the ticked items, and unticking takes one out', async () => {
    serve({ refinement: waitingFor([CRITERION, ENDPOINT]) })
    const post = answering()
    const { user } = open()
    await rowsArrive(2)
    expect(screen.getByTestId('Refinement.AcceptSelectedButton')).toBeDisabled()

    await press(user, () => row(CRITERION.title).getByRole('checkbox'))
    await press(user, () => row(ENDPOINT.title).getByRole('checkbox'))
    await press(user, () => row(CRITERION.title).getByRole('checkbox'))
    await press(user, () => screen.getByTestId('Refinement.AcceptSelectedButton'))

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post.mock.calls[0]?.[1]).toEqual({ items: [{ itemId: ENDPOINT.id }] })
  })

  it('TP-098 R2: a 409 reloads the new round and says why', async () => {
    drivingAFailedWrite()
    serve({ refinement: waitingFor([CRITERION]) })
    vi.spyOn(api, 'post').mockImplementation((async () => {
      world.refinement = waitingFor([ENDPOINT], { latest: aRefinementRound({ round: 2 }) })
      throw new ApiError(409, 'A newer round replaced these items.')
    }) as never)
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.AcceptAllButton'))

    await waitFor(() => expect(screen.getByTestId('Refinement.Tasks')).toHaveTextContent(ENDPOINT.title))
    expect(screen.getByTestId('Refinement.Round')).toHaveTextContent('Round 2')
    expect(screen.getByTestId('Refinement.Refused')).toHaveTextContent('A newer round replaced these items.')
    expect(screen.queryByText(CRITERION.title)).not.toBeInTheDocument()
  })

  it('TP-098: a refetch does not overwrite what is being typed', async () => {
    serve({ refinement: waitingFor([CRITERION]) })
    const { client, user } = open()
    await rowsArrive(1)
    await press(user, () => screen.getByTestId('Refinement.EditButton'))
    const editor = screen.getByRole('textbox', { name: 'Criterion' })
    await user.clear(editor)
    await user.type(editor, 'A file over 5 MB')

    world.refinement = waitingFor([{ ...CRITERION, title: 'A file over 20 MB is refused' }, ENDPOINT])
    await client.invalidateQueries({ queryKey: keys.refinement('PRJ-1') })
    await rowsArrive(2)

    expect(screen.getByRole('textbox', { name: 'Criterion' })).toHaveValue('A file over 5 MB')
  })

  it('shows a refused field in its row, and clears it when the item is rejected', async () => {
    drivingAFailedWrite()
    serve({ refinement: waitingFor([CRITERION, ENDPOINT]) })
    const post = vi.spyOn(api, 'post').mockResolvedValue(waitingFor([CRITERION]) as never)
    post.mockRejectedValueOnce(
      new ApiError(400, 'Refused.', { 'items[1].stackId': ['That stack is archived.'], items: ['Nothing was created.'] }),
    )
    const { user } = open()
    await rowsArrive(2)

    await press(user, () => screen.getByTestId('Refinement.AcceptAllButton'))

    await waitFor(() => expect(row(ENDPOINT.title).getByRole('alert')).toHaveTextContent('That stack is archived.'))
    expect(screen.getByTestId('Refinement.Refused')).toHaveTextContent('Nothing was created.')
    await press(user, () => row(ENDPOINT.title).getByTestId('Refinement.RejectButton'))
    await rowsArrive(1)
    expect(screen.queryByTestId('Refinement.Refused')).not.toBeInTheDocument()
    expect(post.mock.calls[1]?.[1]).toEqual({ itemIds: [ENDPOINT.id] })
  })

  it.each([
    [new ApiError(422, 'This issue is done.'), 'This issue is done.'],
    [new ApiError(400, 'Refused.', { itemIds: ['Choose at least one.'] }), 'Choose at least one.'],
    [new ApiError(500, 'boom'), 'The server ran into a problem'],
  ])('says why a rejection was refused: %s', async (error, words) => {
    drivingAFailedWrite()
    serve({ refinement: waitingFor([CRITERION]) })
    vi.spyOn(api, 'post').mockRejectedValue(error)
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.RejectButton'))

    const refused = await screen.findByTestId('Refinement.Refused')
    expect(refused.textContent).toMatch(new RegExp(words, 'i'))
  })

  it('marks a refused rejection on its own row', async () => {
    drivingAFailedWrite()
    serve({ refinement: waitingFor([CRITERION]) })
    vi.spyOn(api, 'post').mockRejectedValue(new ApiError(400, 'Refused.', { 'itemIds[0]': ['Not an item of this issue.'] }))
    const { user } = open()
    await rowsArrive(1)

    await press(user, () => screen.getByTestId('Refinement.RejectButton'))

    await waitFor(() => expect(row(CRITERION.title).getByRole('alert')).toHaveTextContent('Not an item'))
    expect(screen.queryByTestId('Refinement.Refused')).not.toBeInTheDocument()
  })

  it('disables every decision for a caller without issue:write', async () => {
    serve({ refinement: waitingFor([CRITERION]), keys: ['project:read'] })
    open()
    await rowsArrive(1)

    for (const control of ['AcceptButton', 'EditButton', 'RejectButton', 'AcceptAllButton', 'AskButton']) {
      expect(screen.getByTestId(`Refinement.${control}`)).toBeDisabled()
    }
  })
})

describe('the job', () => {
  it('sends the trimmed note and empties it', async () => {
    serve()
    const post = vi.spyOn(api, 'post').mockResolvedValue({ jobId: 'aj1' } as never)
    const { user } = open()
    await screen.findByTestId('Refinement.Never')
    await waitFor(() => expect(screen.getByTestId('Refinement.NoteInput')).toBeEnabled())

    await user.type(screen.getByTestId('Refinement.NoteInput'), '  smaller tasks  ')
    await press(user, () => screen.getByTestId('Refinement.AskButton'))

    await waitFor(() => expect(screen.getByTestId('Refinement.NoteInput')).toHaveValue(''))
    expect(post.mock.calls[0]?.[1]).toEqual({ note: 'smaller tasks' })
  })

  it.each(['QUEUED', 'RUNNING'] as const)('says a %s job is being written and takes no second ask', async (state) => {
    serve({ jobs: [job({ state, waitingReason: null })] })
    open()

    expect(await screen.findByTestId('Refinement.Writing')).toHaveTextContent('being written')
    expect(screen.getByTestId('Refinement.AskButton')).toBeDisabled()
  })

  it('ignores another issue’s job', async () => {
    serve({ jobs: [job({ state: 'RUNNING', waitingReason: null, subjectKey: 'PRJ-7' })] })
    open()
    await screen.findByTestId('Refinement.Never')

    expect(screen.queryByTestId('Refinement.Writing')).not.toBeInTheDocument()
  })

  it('offers to run a waiting job when a key is held, without a note the job would drop', async () => {
    saveModelKey('u1', { key: 'sk-ant-test', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })
    serve({ jobs: [job()] })
    open()

    expect(await screen.findByTestId('Refinement.Waiting')).toHaveTextContent('It needs a person to run it.')
    expect(await screen.findByRole('button', { name: 'Run on my key' })).toBeInTheDocument()
    expect(screen.queryByTestId('Refinement.NoteInput')).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /key/i })).not.toBeInTheDocument()
  })

  it.each([
    ['BUDGET_SPENT', 'This month’s budget is spent.'],
    [null, 'Waiting.'],
  ] as const)('words the waiting reason %s', async (waitingReason, words) => {
    serve({ jobs: [job({ waitingReason })] })
    open()

    expect(await screen.findByTestId('Refinement.Waiting')).toHaveTextContent(words)
    expect(screen.getByRole('link', { name: /key/i })).toHaveAttribute('href', '/account/ai')
  })

  it.each([
    [{ summary: 'The model stopped early' }, 'The last run failed. The model stopped early'],
    [{ errorCode: 'run-limit' }, 'The last run failed. run-limit'],
    [{}, 'The last run failed.'],
  ])('says a failed run failed: %o', async (end, words) => {
    serve({ jobs: [job({ state: 'FAILED', waitingReason: null, ...end })] })
    open()

    expect(await screen.findByTestId('Refinement.JobFailed')).toHaveTextContent(words)
  })

  it.each([
    ['The story already covers it.', 'The story already covers it.'],
    [null, 'The last run found nothing to add.'],
  ])('shows a run that filed nothing, with summary %s', async (summary, words) => {
    serve({ jobs: [job({ state: 'DONE', waitingReason: null, summary })] })
    open()

    expect(await screen.findByTestId('Refinement.NothingToAdd')).toHaveTextContent(words)
  })

  it('does not say a run that filed a round added nothing', async () => {
    serve({
      refinement: waitingFor([], {
        latest: aRefinementRound({ createdAt: '2026-12-23T10:00:00Z' }),
        acceptedCount: 1,
      }),
      jobs: [job({ state: 'DONE', waitingReason: null, createdAt: '2026-12-23T09:00:00Z' })],
    })
    open()
    await screen.findByTestId('Refinement.AllDecided')

    expect(screen.queryByTestId('Refinement.NothingToAdd')).not.toBeInTheDocument()
  })

  it('says the job list could not be read and reads it again', async () => {
    drivingAFailedRead()
    serve({ jobsFail: true })
    const { user } = open()
    await screen.findByTestId('Refinement.JobsUnknown')

    world.jobsFail = false
    await user.click(screen.getByTestId('Refinement.JobsRetryButton'))

    await waitFor(() => expect(screen.queryByTestId('Refinement.JobsUnknown')).not.toBeInTheDocument())
  })

  it('says why the gateway would not run it, with the way to the key', async () => {
    saveModelKey('u1', { key: 'sk-ant-test', provider: 'anthropic', model: 'claude-sonnet-5-5', remembered: false })
    serve()
    vi.spyOn(api, 'post').mockResolvedValue({ jobId: 'aj1' } as never)
    vi.stubGlobal('fetch', async () =>
      new Response(JSON.stringify({ code: 'byo_key_rejected' }), { status: 400, headers: { 'content-type': 'application/json' } }),
    )
    const { user } = open()
    await screen.findByTestId('Refinement.Never')

    await press(user, () => screen.getByTestId('Refinement.AskButton'))

    expect(await screen.findByTestId('Refinement.RunFailed')).toHaveTextContent('Your key was refused')
    expect(screen.getByRole('link', { name: 'Check your key' })).toHaveAttribute('href', '/account/ai')
  })
})
