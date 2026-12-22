import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as client from '../../api/client'
import { api } from '../../api/client'
import { useIssue } from '../../api/queries'
import { holdUploads, pasteFiles } from '../../test/files'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions } from '../../test/permissions'
import { TestProviders } from '../../test/TestProviders'
import {
  aProject,
  aProjectWorkflow,
  anAttachment,
  anIssue,
  anIssueType,
  aStack,
  aStatusRef,
} from '../../test/fixtures'
import { IssueDescriptionPanel } from './IssueDescriptionPanel'
import { IssueNewPage } from './IssueNewPage'

/**
 * `issue-new.html`, and the three claims a static render cannot make.
 *
 * 1. **Quick add is ONE FIELD** (story H3, D29). A solo project should not need an epic and a
 *    story before "a thing to do", so pressing Add with a title and nothing else has to produce
 *    an issue — and the request must carry exactly a type and a title.
 * 2. **A sub-task with no parent is refused HERE, naming the field.** The server refuses it too,
 *    with a 400 naming the level; the form must not let somebody type a title, press Create and
 *    be told no.
 * 3. **Target release, Labels and the AI-eligible toggle are ABSENT** (D-f), and so are the "Where
 *    this lands" release and backlog cards.
 */

const STORY = anIssueType({ id: 'ty-story', name: 'Story', level: 'STORY' })
const SUBTASK = anIssueType({ id: 'ty-sub', name: 'Sub-task', level: 'TASK' })
const EPIC = anIssueType({
  id: 'ty-epic',
  name: 'Epic',
  level: 'EPIC',
  countsTowardCompletion: false,
})

const NEW_STATUS = aStatusRef({ id: 'st-new', name: 'New', kind: 'NOT_STARTED', position: 0 })
const WORKING_STATUS = aStatusRef({ id: 'st-work', name: 'Working', kind: 'IN_PROGRESS', position: 1 })
const DONE_STATUS = aStatusRef({ id: 'st-done', name: 'Done', kind: 'DONE', position: 2 })

function Address() {
  const location = useLocation()
  return <span data-testid="Address">{location.pathname}</span>
}

function renderPage(route = '/projects/p1/work/new') {
  return render(
    <TestProviders client={createTestQueryClient()} route={route}>
      <Routes>
        <Route
          path="/projects/:projectId/work/new"
          element={
            <>
              <IssueNewPage />
              <Address />
            </>
          }
        />
        <Route path="/issues/:key" element={<Address />} />
      </Routes>
    </TestProviders>,
  )
}

function mockReads() {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(['project:read', 'issue:write'])
    // Anchored, so `/projects/p1/workflow` is not caught by the project arm's prefix.
    if (/^\/projects\/[^/]+\/workflow$/.test(path)) {
      return aProjectWorkflow({ types: [STORY, SUBTASK, EPIC], statuses: [NEW_STATUS, WORKING_STATUS, DONE_STATUS] })
    }
    if (/^\/projects\/[^/]+\/members$/.test(path)) return []
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: 'p1', name: 'Acme Storefront' })
    if (path.startsWith('/issues')) return []
    if (/^\/projects\/[^/]+\/stacks(\?.*)?$/.test(path)) return [aStack()]
    if (/^\/projects\/[^/]+\/classification$/.test(path)) return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('Quick add is one field (story H3)', () => {
  it('creates from a title alone, sending only the type and the title', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-140' }) as never)

    renderPage()
    await userEvent.type(await screen.findByTestId('IssueNew.Quick.Title'), 'Renew the cert')
    await userEvent.click(screen.getByTestId('IssueNew.Quick.Add'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/issues',
        // No parent, no epic, no assignee, no estimate. The whole of D29: a quick add that
        // quietly attached the issue to something would be a decision nobody made.
        //
        // `agentEligible: false` is the one field that is sent without being asked for, and it is
        // the server's own default spelled out: `openapi-typescript` types a defaulted property as
        // required, and nothing on this form offers the flag — an issue is marked AI-eligible from
        // the task page, once somebody has decided it is small enough to hand over.
        { typeId: 'ty-story', title: 'Renew the cert', projectId: 'p1', agentEligible: false },
        expect.anything(),
      ),
    )
  })

  it('says what pressing Add will produce, in the project’s own words', async () => {
    // The type is a ROW, not an enum — a caption naming a hardcoded "Task" would be wrong on any
    // project that renamed it, and the create would fail on one that removed it.
    mockReads()
    renderPage()

    expect(await screen.findByTestId('IssueNew.Quick.Type')).toHaveTextContent('Story')
    expect(screen.getByTestId('IssueNew.Quick')).toHaveTextContent(
      'Creates a Story at the story level with no parent',
    )
  })

  it('lands on the new issue rather than back where it started', async () => {
    mockReads()
    vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-140' }) as never)

    renderPage()
    await userEvent.type(await screen.findByTestId('IssueNew.Quick.Title'), 'Renew the cert')
    await userEvent.click(screen.getByTestId('IssueNew.Quick.Add'))

    // The key is allocated server-side and is never a field on the request, so the create's own
    // answer is the only place the caller learns where to go.
    await waitFor(() => expect(screen.getByTestId('Address')).toHaveTextContent('/issues/ACME-140'))
  })
})

describe('A column’s + opens the form with its status (037, J4, TP-004, TP-031)', () => {
  it('says where the issue starts and sends the status with a quick add', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-141' }) as never)

    renderPage('/projects/p1/work/new?statusId=st-new')
    expect(await screen.findByTestId('IssueNew.StartStatus')).toHaveTextContent('Starts in New')
    await userEvent.type(screen.getByTestId('IssueNew.Quick.Title'), 'Rough: export')
    await userEvent.click(screen.getByTestId('IssueNew.Quick.Add'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/issues',
        { typeId: 'ty-story', title: 'Rough: export', projectId: 'p1', agentEligible: false, statusId: 'st-new' },
        expect.anything(),
      ),
    )
  })

  it('sends the status with the full form as well', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-142' }) as never)

    renderPage('/projects/p1/work/new?statusId=st-work')
    await userEvent.type(await screen.findByTestId('IssueNew.Title'), 'Spike the export')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0][1]).toMatchObject({ title: 'Spike the export', statusId: 'st-work' })
  })

  it.each([
    ['a done status, which no issue is created in', 'st-done'],
    ['an id that is not one of the project’s', 'st-elsewhere'],
  ])('ignores %s', async (_name, statusId) => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-143' }) as never)

    renderPage(`/projects/p1/work/new?statusId=${statusId}`)
    await screen.findByTestId('IssueNew.Quick.Title')
    expect(screen.queryByTestId('IssueNew.StartStatus')).toBeNull()
    await userEvent.type(screen.getByTestId('IssueNew.Quick.Title'), 'Anything')
    await userEvent.click(screen.getByTestId('IssueNew.Quick.Add'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0][1]).not.toHaveProperty('statusId')
  })

  it('sends no status when the form is opened without one', async () => {
    mockReads()
    renderPage()

    await screen.findByTestId('IssueNew.Quick.Title')
    expect(screen.queryByTestId('IssueNew.StartStatus')).toBeNull()
  })
})

describe('The depth rule, from the client end', () => {
  it('refuses a sub-task with no parent and names the field', async () => {
    /*
      The server refuses it too (a 400 naming the level), and the form must not let a person type
      a title, press Create and be told no — the parent picker appears the moment a TASK-level
      type is chosen.
    */
    mockReads()
    const post = vi.spyOn(api, 'post')

    renderPage()
    await userEvent.click(await screen.findByTestId('IssueNew.Type.ty-sub'))
    await userEvent.type(screen.getByTestId('IssueNew.Title'), 'Validate the postcode')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    expect(await screen.findByText(/A sub-task belongs to a story/)).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('offers no parent field at all on an epic, which has no level above it', async () => {
    // Refused by the server for the mirror reason. A disabled "not applicable" control would be a
    // control explaining a rule instead of the rule simply not applying.
    mockReads()
    renderPage()

    await userEvent.click(await screen.findByTestId('IssueNew.Type.ty-epic'))
    expect(screen.queryByTestId('IssueNew.Parent')).toBeNull()
    expect(screen.queryByTestId('IssueNew.Epic')).toBeNull()
  })

  it('offers an OPTIONAL epic on a story, because requiring one forces a junk epic per stray bug', () => {
    mockReads()
    renderPage()

    return waitFor(() => expect(screen.getByTestId('IssueNew.Epic')).toBeInTheDocument())
  })
})

describe('What is absent rather than empty (D-f)', () => {
  it('renders no labels and no AI-eligible toggle', async () => {
    /*
      Those belong to M2 and M5. ~~No target release~~ → **superseded by plan 036**: the Release
      field is back, as the stack's open release (the next describe block).
    */
    mockReads()
    renderPage()

    await screen.findByTestId('IssueNew.Full')
    expect(screen.queryByLabelText(/labels/i)).toBeNull()
    expect(screen.queryByRole('switch', { name: /ai-eligible/i })).toBeNull()
  })

  it('keeps the epic card in "Where this lands" and drops the release and backlog cards', async () => {
    // The epic card is M1's own behaviour — completion recalculating on create — and is the thing
    // a person choosing an epic is actually deciding about.
    mockReads()
    renderPage()

    const lands = await screen.findByTestId('IssueNew.Lands')
    expect(lands).toHaveTextContent('completion')
    expect(lands).not.toHaveTextContent('readiness')
    expect(lands).not.toHaveTextContent('Backlog')
  })
})

/** Where Create lands: the new issue's description as its page shows it. */
function Created() {
  const issue = useIssue('PRJ-1')
  return issue.data ? (
    <IssueDescriptionPanel issue={issue.data} testId="Story.Description" empty="No description yet." />
  ) : null
}

describe('J2: a new issue with a screenshot (035 AC2, AC3)', () => {
  it('holds Create while the paste uploads, sends the reference, and shows the picture', async () => {
    const user = userEvent.setup()
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:shown')
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
    vi.spyOn(client, 'fetchArtifact').mockResolvedValue({ blob: new Blob(['x']), filename: null })
    const created = anIssue({
      description: 'Seen here:\n![overlap.png](attachment:at1)',
      attachments: [anAttachment({ id: 'at1', filename: 'overlap.png' })],
    })
    mockReads()
    const reads = vi.mocked(api.get).getMockImplementation()!
    vi.mocked(api.get).mockImplementation((async (path: string) =>
      path === '/issues/PRJ-1' ? created : reads(path)) as never)
    const post = vi.spyOn(api, 'post').mockResolvedValue(created as never)
    const held = holdUploads()

    render(
      <TestProviders client={createTestQueryClient()} route="/projects/p1/work/new">
        <Routes>
          <Route path="/projects/:projectId/work/new" element={<IssueNewPage />} />
          <Route path="/issues/:key" element={<Created />} />
        </Routes>
      </TestProviders>,
    )

    await user.type(await screen.findByTestId('IssueNew.Title'), 'Total overlaps footer')
    const description = screen.getByRole('textbox', { name: 'Description' })
    expect(description).toHaveAttribute('data-testid', 'IssueNew.Description.Editor')
    await user.type(description, 'Seen here:')
    await pasteFiles(description, [new File(['x'], 'overlap.png', { type: 'image/png' })])

    expect(screen.getByTestId('IssueNew.Create')).toBeDisabled()
    await act(async () => held[0].stored(anAttachment({ id: 'at1', filename: 'overlap.png', url: '' })))
    await waitFor(() => expect(screen.getByTestId('IssueNew.Create')).toBeEnabled())
    await user.click(screen.getByTestId('IssueNew.Create'))

    expect(held[0].path).toBe('/projects/p1/uploads')
    expect(post).toHaveBeenCalledWith(
      '/issues',
      expect.objectContaining({ description: 'Seen here:\n![overlap.png](attachment:at1)' }),
      expect.anything(),
    )
    expect(await screen.findByRole('img', { name: 'overlap.png' })).toBeInTheDocument()
  })
})

describe('The stack and release fields (plan 036)', () => {
  it('sends the chosen stack and a TARGET intent for the stack’s open release', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-141' }) as never)

    renderPage()
    await userEvent.type(await screen.findByTestId('IssueNew.Title'), 'Add the retry')
    await screen.findByRole('option', { name: 'Backend' })
    await userEvent.selectOptions(screen.getByTestId('IssueNew.Stack'), 'st1')
    await userEvent.selectOptions(screen.getByTestId('IssueNew.Release'), 'TARGET')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        '/issues',
        expect.objectContaining({ stackId: 'st1', release: 'TARGET', title: 'Add the retry' }),
        expect.anything(),
      ),
    )
  })

  it('names the open release in the Release choice once a stack is picked', async () => {
    mockReads()
    renderPage()

    await screen.findByRole('option', { name: 'Backend' })
    await userEvent.selectOptions(screen.getByTestId('IssueNew.Stack'), 'st1')

    expect(screen.getByRole('option', { name: 'Targeting Backend 2.4' })).toBeInTheDocument()
  })

  it('holds the Release choice until a stack is chosen, saying why', async () => {
    mockReads()
    renderPage()

    const release = await screen.findByTestId('IssueNew.Release')
    expect(release).toBeDisabled()
    expect(release).toHaveAttribute('title', 'Choose a stack first.')
  })

  it('sends neither stack nor release when none was picked', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-142' }) as never)

    renderPage()
    await userEvent.type(await screen.findByTestId('IssueNew.Title'), 'No stack')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0][1]).not.toHaveProperty('stackId')
    expect(post.mock.calls[0][1]).not.toHaveProperty('release')
  })

  it('offers no stack or release on an epic, by its level', async () => {
    mockReads()
    renderPage()

    await userEvent.click(await screen.findByTestId('IssueNew.Type.ty-epic'))

    expect(screen.queryByTestId('IssueNew.Stack')).toBeNull()
    expect(screen.queryByTestId('IssueNew.Release')).toBeNull()
  })

  it('drops a picked stack from the request when the type is switched to an epic', async () => {
    mockReads()
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-143' }) as never)

    renderPage()
    await screen.findByRole('option', { name: 'Backend' })
    await userEvent.selectOptions(screen.getByTestId('IssueNew.Stack'), 'st1')
    await userEvent.click(screen.getByTestId('IssueNew.Type.ty-epic'))
    await userEvent.type(screen.getByTestId('IssueNew.Title'), 'An epic')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0][1]).not.toHaveProperty('stackId')
  })
})

describe('Area and audience on the full form (plan 040)', () => {
  it('sends the two chosen values', async () => {
    mockReads()
    const reads = vi.mocked(api.get).getMockImplementation()!
    const list = (key: string, id: string) => ({
      id: key,
      key,
      name: key,
      cardinality: 'SINGLE',
      hierarchical: false,
      locked: false,
      appliesTo: 'BOTH',
      values: [{ id, parentId: null, name: id, path: id, color: null }],
    })
    vi.mocked(api.get).mockImplementation((async (path: string) =>
      /\/classification$/.test(path) ? [list('area', 'a-pay'), list('audience', 'u-int')] : reads(path)) as never)
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'ACME-150' }) as never)

    renderPage()
    await userEvent.type(await screen.findByTestId('IssueNew.Title'), 'Export is slow')
    await screen.findByRole('option', { name: 'a-pay' })
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Area' }), 'a-pay')
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Audience' }), 'u-int')
    await userEvent.click(screen.getByTestId('IssueNew.Create'))

    await waitFor(() => expect(post).toHaveBeenCalled())
    expect(post.mock.calls[0]?.[1]).toMatchObject({ areaId: 'a-pay', audienceId: 'u-int' })
  })
})
