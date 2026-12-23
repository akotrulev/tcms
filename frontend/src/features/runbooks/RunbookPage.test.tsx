import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { ApiError, api } from '../../api/client'
import type {
  Runbook,
  RunbookNotesInput,
  RunbookRevision,
  RunbookTest,
  RunbookTestInput,
} from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import {
  aCarriedCheck,
  aRunbook,
  aRunbookNotes,
  aRunbookRevision,
  aRunbookTest,
  aStack,
} from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { RunbookPage } from './RunbookPage'

/** Plan 045, S5 — the runbook page's branches. The journey is `RunbookJourneys.test.tsx`'s. */

interface World {
  book: Runbook
  revisions: RunbookRevision[]
}

let world: World

const bookOf = (change: Partial<Runbook> = {}) =>
  aRunbook({ areaId: 'a-pay', areaName: 'Payments', ...change })

function read(path: string): unknown {
  if (path === '/projects/p1/runbook?areaId=a-pay' || path === '/projects/p1/runbook') return world.book
  if (path.startsWith('/projects/p1/runbook/revisions')) return world.revisions
  if (path === '/projects/p1/stacks?includeArchived=true') return [aStack()]
  throw new Error(`unmocked read: ${path}`)
}

function serve(change: Partial<World> = {}) {
  world = { book: bookOf(), revisions: [], ...change }
  const refuse = async (path: string) => {
    throw new Error(`unmocked write: ${path}`)
  }
  return {
    get: vi.spyOn(api, 'get').mockImplementation((async (path: string) => read(path)) as never),
    put: vi.spyOn(api, 'put').mockImplementation(refuse as never),
    post: vi.spyOn(api, 'post').mockImplementation(refuse as never),
  }
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function open(area = 'a-pay', query = '') {
  const user = userEvent.setup()
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders
            client={createTestQueryClient()}
            route={`/projects/p1/runbooks/${area}${query}`}
            userId="u1"
          >
            <Routes>
              <Route path="/projects/:projectId/runbooks/:areaId" element={<RunbookPage />} />
            </Routes>
          </TestProviders>
        </TooltipProvider>
      </SessionRecoveryContext.Provider>
    </AnnouncerProvider>,
  )
  return user
}

const button = (name: string) => screen.getByRole('button', { name })
const findButton = (name: string) => screen.findByRole('button', { name })

const changed = () =>
  new ApiError(409, 'Saved since.', null, null, null, null, null, null, null, 'runbook-changed')

/** The server's answer to a save of a test: the test as sent. */
const savedTest = (id: string, input: RunbookTestInput): RunbookTest =>
  aRunbookTest({
    id,
    revisionId: 'rv9',
    title: input.title,
    body: input.body,
    carries: (input.carries ?? []).map((held) => ({
      issueKey: held.issueKey,
      checkId: held.checkId ?? null,
      checkText: held.checkText ?? null,
    })),
    caseKeys: input.caseKeys ?? [],
    stackId: input.stackId ?? null,
    everyRun: input.everyRun ?? false,
    retired: input.retired ?? false,
  })

beforeEach(() => vi.restoreAllMocks())

describe('an empty runbook', () => {
  it('says how to begin, and reads “No area” without an area id', async () => {
    const { get } = serve({ book: aRunbook() })
    open('none')

    expect(await screen.findByTestId('Runbook.Empty')).toHaveTextContent('add a test')
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Runbook: No area')
    expect(screen.getByText('No test yet.')).toBeInTheDocument()
    expect(get.mock.calls.map(([path]) => path)).toContain('/projects/p1/runbook')
  })

  it('writes the first notes without `replaces`', async () => {
    const { put } = serve()
    put.mockImplementation((async (_path: string, input: RunbookNotesInput) => {
      const notes = aRunbookNotes({ body: input.body })
      world.book = bookOf({ notes })
      return notes
    }) as never)
    const user = open()
    await user.click(await findButton('Write notes'))

    await user.type(screen.getByRole('textbox', { name: 'Notes (Markdown)' }), 'Use staging.')
    await user.click(button('Save notes'))

    expect(await findButton('Edit notes')).toHaveFocus()
    expect(screen.getByTestId('Runbook.Notes')).toHaveTextContent('Use staging.')
    expect(put.mock.calls[0]).toEqual([
      '/projects/p1/runbook/notes?areaId=a-pay',
      { body: 'Use staging.' },
      expect.anything(),
    ])
  })
})

describe('the notes', () => {
  const written = () => bookOf({ notes: aRunbookNotes({ byAssistant: true }) })

  it('show what somebody else saved, keep what was typed, and replace theirs on the next save', async () => {
    drivingAFailedWrite()
    const { put } = serve({ book: written() })
    put.mockImplementationOnce((async () => {
      world.book = bookOf({ notes: aRunbookNotes({ revisionId: 'rv3', body: 'Their words.' }) })
      throw changed()
    }) as never)
    put.mockImplementation((async (_path: string, input: RunbookNotesInput) =>
      aRunbookNotes({ body: input.body })) as never)
    const user = open()
    await user.click(await findButton('Edit notes'))
    await user.type(screen.getByTestId('Runbook.NotesInput'), ' Mine.')

    await user.click(button('Save notes'))
    expect(await screen.findByTestId('Runbook.ChangedByOther')).toHaveTextContent('Their words.')
    expect(screen.getByTestId('Runbook.NotesInput')).toHaveValue('Sign in with the seeded account. Mine.')
    await user.click(button('Save notes'))

    await findButton('Edit notes')
    expect(put.mock.calls[1][1]).toEqual({
      body: 'Sign in with the seeded account. Mine.',
      replaces: 'rv3',
    })
  })

  it('keep what was typed when a save is refused, and Cancel drops it', async () => {
    drivingAFailedWrite()
    const { put } = serve({ book: written() })
    put.mockRejectedValue(new ApiError(422, 'Too long.'))
    const user = open()
    await user.click(await findButton('Edit notes'))
    await user.type(screen.getByTestId('Runbook.NotesInput'), ' Mine.')

    await user.click(button('Save notes'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Too long.')
    await user.click(screen.getByTestId('Runbook.CancelNotesButton'))

    expect(screen.getByTestId('Runbook.Notes')).not.toHaveTextContent('Mine.')
  })

  it('restore an earlier text over the current one', async () => {
    const { put } = serve({
      book: written(),
      revisions: [
        aRunbookRevision({ id: 'rv2', title: null, body: 'Current text.', carries: [] }),
        aRunbookRevision({ id: 'rv1', title: null, body: 'Older text.', carries: [], byAssistant: false }),
      ],
    })
    put.mockImplementation((async (_path: string, input: RunbookNotesInput) =>
      aRunbookNotes({ revisionId: 'rv4', body: input.body })) as never)
    const user = open()
    await user.click(await screen.findByTestId('Runbook.NotesHistory'))
    await screen.findByText('Older text.')
    expect(screen.getByText('Current')).toBeInTheDocument()

    await user.click(screen.getByTestId('Runbook.RestoreButton'))

    await waitFor(() => expect(put.mock.calls[0]?.[1]).toEqual({ body: 'Older text.', replaces: 'rv2' }))
  })
})

describe('the tests', () => {
  it('adds a test with what it carries, and opens it', async () => {
    const { post } = serve()
    post.mockImplementation((async (_path: string, input: RunbookTestInput) => {
      const added = savedTest('rt2', input)
      world.book = bookOf({ tests: [added] })
      return added
    }) as never)
    const user = open()
    await user.click(await screen.findByTestId('Runbook.AddTestButton'))
    expect(screen.getByRole('button', { name: 'Save the new test' })).toBeDisabled()

    await user.type(screen.getByRole('textbox', { name: 'Title' }), 'Refund')
    await user.type(screen.getByRole('textbox', { name: 'Issue key to carry' }), 'acme-7{Enter}')
    await user.type(screen.getByRole('textbox', { name: 'Issue key to carry' }), 'acme-8')
    await user.click(screen.getByTestId('Runbook.AddIssueButton'))
    await user.click(button('Stop carrying ACME-8: the issue as a whole'))
    await user.type(screen.getByTestId('Runbook.CaseKeysInput'), 'TC-1, TC-2')
    await screen.findByRole('option', { name: 'Backend' })
    await user.selectOptions(screen.getByRole('combobox', { name: 'Stack' }), 'st1')
    await user.click(screen.getByRole('checkbox', { name: 'Run at every cut' }))
    await user.click(button('Save the new test'))

    expect(await findButton('Edit T1')).toBeInTheDocument()
    expect(post.mock.calls[0][0]).toBe('/projects/p1/runbook/tests?areaId=a-pay')
    expect(post.mock.calls[0][1]).toEqual({
      title: 'Refund',
      body: '',
      carries: [{ issueKey: 'ACME-7', checkId: null, checkText: null }],
      caseKeys: ['TC-1', 'TC-2'],
      stackId: 'st1',
      everyRun: true,
      retired: false,
    })
    expect(screen.getByRole('link', { name: 'TC-2' })).toHaveAttribute('href', '/projects/p1/cases?q=TC-2')
  })

  it('says what each test is and last did', async () => {
    serve({
      book: bookOf({
        tests: [
          aRunbookTest({ everyRun: true, stackId: 'st1', changedSinceYourRun: true, lastResult: 'FAILED' }),
        ],
      }),
    })
    open()

    const list = await screen.findByTestId('Runbook.TestList')

    expect(list).toHaveTextContent('Every run')
    expect(list).toHaveTextContent('Changed since your run')
    expect(list).toHaveTextContent('Last result: Failed')
    expect(await within(list).findByText('Backend')).toBeInTheDocument()
  })

  it('opens the test the address names, and closes it on a press of its title', async () => {
    serve({ book: bookOf({ tests: [aRunbookTest({ carries: [] })] }) })
    const user = open('a-pay', '?test=rt1')
    expect(await screen.findByText('Carries no issue.')).toBeInTheDocument()

    await user.click(screen.getByTestId('Runbook.TestButton'))

    expect(screen.queryByText('Carries no issue.')).not.toBeInTheDocument()
  })

  it('retires a test, hides it, and restores it from the retired ones', async () => {
    const { put } = serve({ book: bookOf({ tests: [aRunbookTest()] }) })
    put.mockImplementation((async (_path: string, input: RunbookTestInput) => {
      const next = savedTest('rt1', input)
      world.book = bookOf({ tests: [next] })
      return next
    }) as never)
    const user = open('a-pay', '?test=rt1')

    await user.click(await findButton('Retire T1'))
    expect(await screen.findByText('Every test is retired.')).toBeInTheDocument()
    await user.click(screen.getByRole('checkbox', { name: 'Show retired (1)' }))
    await user.click(screen.getByTestId('Runbook.TestButton'))
    await user.click(button('Restore T1'))

    expect(await findButton('Retire T1')).toBeInTheDocument()
    expect(put.mock.calls[0][1]).toMatchObject({ retired: true, replaces: 'rv1' })
    expect(put.mock.calls[1][1]).toMatchObject({ retired: false, replaces: 'rv9' })
  })

  it('says why a test could not be retired', async () => {
    drivingAFailedWrite()
    const { put } = serve({ book: bookOf({ tests: [aRunbookTest()] }) })
    put.mockRejectedValue(changed())
    const user = open('a-pay', '?test=rt1')

    await user.click(await findButton('Retire T1'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Saved since.')
  })

  it('keeps a test’s editor open with the refusal, and says so when theirs is gone', async () => {
    drivingAFailedWrite()
    const { put } = serve({ book: bookOf({ tests: [aRunbookTest()] }) })
    put.mockImplementation((async () => {
      world.book = bookOf()
      throw changed()
    }) as never)
    const user = open('a-pay', '?test=rt1')
    await user.click(await findButton('Edit T1'))

    await user.click(button('Save T1'))

    await waitFor(() => expect(screen.queryByTestId('Runbook.TestList')).not.toBeInTheDocument())
    expect(put).toHaveBeenCalledTimes(1)
  })

  it('keeps a stack the list does not hold, and Cancel closes the editor', async () => {
    serve({ book: bookOf({ tests: [aRunbookTest({ stackId: 'st-gone' })] }) })
    const user = open('a-pay', '?test=rt1')
    await user.click(await findButton('Edit T1'))
    expect(screen.getByRole('combobox', { name: 'Stack' })).toHaveValue('st-gone')

    await user.click(screen.getByTestId('Runbook.CancelButton'))

    expect(button('Edit T1')).toHaveFocus()
  })

  it('restores an earlier text with what it carried, keeping the rest of the test', async () => {
    const test = aRunbookTest({ caseKeys: ['TC-9'], everyRun: true })
    const { put } = serve({
      book: bookOf({ tests: [test] }),
      revisions: [
        aRunbookRevision({
          id: 'rv0',
          title: 'Older title',
          body: 'Older body.',
          carries: [aCarriedCheck({ issueKey: 'ACME-9' })],
        }),
      ],
    })
    put.mockImplementation((async (_path: string, input: RunbookTestInput) =>
      savedTest('rt1', input)) as never)
    const user = open('a-pay', '?test=rt1')
    await user.click(await screen.findByTestId('Runbook.History'))
    expect(await screen.findByText(/assistant$/)).toBeInTheDocument()

    await user.click(screen.getByTestId('Runbook.RestoreButton'))

    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(put.mock.calls[0][1]).toMatchObject({
      title: 'Older title',
      body: 'Older body.',
      carries: [expect.objectContaining({ issueKey: 'ACME-9' })],
      caseKeys: ['TC-9'],
      everyRun: true,
      replaces: 'rv1',
    })
  })

  it('says why an earlier text could not be restored', async () => {
    drivingAFailedWrite()
    const { put } = serve({
      book: bookOf({ tests: [aRunbookTest()] }),
      revisions: [aRunbookRevision({ id: 'rv0' })],
    })
    put.mockRejectedValue(changed())
    const user = open('a-pay', '?test=rt1')
    await user.click(await screen.findByTestId('Runbook.History'))

    await user.click(await screen.findByTestId('Runbook.RestoreButton'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Saved since.')
  })

  it('says a history with nothing in it is empty', async () => {
    serve({ book: bookOf({ tests: [aRunbookTest()] }) })
    const user = open('a-pay', '?test=rt1')

    await user.click(await screen.findByTestId('Runbook.History'))

    expect(await screen.findByText('No earlier text')).toBeInTheDocument()
  })
})
