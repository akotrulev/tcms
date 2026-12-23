/** Plan 047, S2: the case editor opened from a proposal (`…/cases/new?proposal=<id>`). */
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import type { AiProposal } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { aCase, aProject, anAiProposal } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { CaseEditorPage } from '../cases/CaseEditorPage'

const TEXT = ['Feature: Payments', '', '  Scenario: Refund a card', '    Given a declined payment', ''].join('\n')

const PROPOSAL: AiProposal = anAiProposal({
  id: 'ap1',
  title: 'Refund a card',
  issueKey: 'PAY-12',
  reason: 'No case covers a refund.',
  testCase: {
    title: 'Refund a card',
    stepFormat: 'GHERKIN',
    priority: 'HIGH',
    automationStatus: 'MANUAL',
    automationTags: ['smoke'],
    steps: [{ keyword: 'GIVEN', action: 'a declined payment' }],
  },
})

const BUYER = {
  id: 'k1',
  title: 'A signed-in buyer',
  type: 'PRE',
  body: [],
  usageCount: 1,
  suiteUsageCount: 0,
  lockVersion: 0,
}

function serve(proposal: AiProposal = PROPOSAL) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS)
    if (path === '/projects/p1/ai-proposals/ap1') return proposal
    if (path === '/projects/p1') return aProject({ id: 'p1' })
    if (/^\/projects\/p1\/conditions(\?|$)/.test(path)) return [BUYER]
    if (/^\/projects\/p1\/(suites|step-suggestions|tags|classification)(\?|$)/.test(path)) return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  vi.spyOn(api, 'postForText').mockResolvedValue(TEXT)
  return vi.spyOn(api, 'post')
}

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

const Address = () => <p data-testid="Address">{useLocation().pathname}</p>

function open() {
  render(
    <SessionRecoveryContext.Provider value={sessionRecovery}>
      <TestProviders
        client={createTestQueryClient()}
        userId="user-1"
        route="/projects/p1/cases/new?proposal=ap1"
      >
        <Address />
        <Routes>
          <Route path="/projects/:projectId/cases/new" element={<CaseEditorPage mode="create" />} />
          <Route path="*" element={null} />
        </Routes>
      </TestProviders>
    </SessionRecoveryContext.Provider>,
  )
  return userEvent.setup()
}

const scenario = () => screen.getByRole<HTMLTextAreaElement>('textbox', { name: 'The case as Gherkin' })

async function accept(user: ReturnType<typeof userEvent.setup>) {
  await waitFor(() => expect(scenario().value).toContain('a declined payment'))
  await waitFor(() => expect(screen.getByTestId('CaseEditor.AcceptProposal')).toBeEnabled())
  await user.click(screen.getByTestId('CaseEditor.AcceptProposal'))
}

describe('CaseEditorPage, from a proposal', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it('fills the editor from the proposal and names the issue', async () => {
    serve()
    open()

    expect(await screen.findByTestId('CaseEditor.FromProposal')).toHaveTextContent(
      'A case proposed for PAY-12: No case covers a refund.',
    )
    await waitFor(() => expect(scenario().value).toContain('a declined payment'))
    expect(screen.getByTestId('CaseEditor.AcceptProposal')).toHaveTextContent('Accept case')
    expect(screen.queryByTestId('CaseEditor.Starts')).not.toBeInTheDocument()
  })

  it('leaves a blank new case’s unsaved text neither offered nor overwritten', async () => {
    window.localStorage.setItem(
      'tcms-case-text:p1:new',
      JSON.stringify({ text: 'Given something else', updatedAt: '2026-12-22T09:00:00Z' }),
    )
    const stored = { ...window.localStorage }
    serve()
    open()

    await waitFor(() => expect(scenario().value).toContain('a declined payment'))

    expect(screen.queryByTestId('CaseEditor.DraftPrompt')).not.toBeInTheDocument()
    expect({ ...window.localStorage }).toEqual(stored)
  })

  it('accepts what is on screen, keeping what the editor has no control for, and links it', async () => {
    const post = serve()
    post.mockImplementation((async (path: string) =>
      path === '/issues/PAY-12/test-cases' ? [] : aCase({ id: 'c9', key: 'TC-9' })) as never)

    await accept(open())

    await waitFor(() => expect(screen.getByTestId('Address')).toHaveTextContent('/issues/PAY-12'))
    expect(post).toHaveBeenNthCalledWith(1, '/projects/p1/ai-proposals/ap1/accept', {
      testCase: expect.objectContaining({
        title: 'Refund a card',
        priority: 'HIGH',
        automationTags: ['smoke'],
      }),
    })
    expect(post).toHaveBeenNthCalledWith(
      2,
      '/issues/PAY-12/test-cases',
      { caseIds: ['c9'] },
      expect.anything(),
    )
  })

  it('goes to the case it made when the proposal is for no issue', async () => {
    const post = serve({ ...PROPOSAL, issueKey: null, reason: null })
    post.mockResolvedValue(aCase({ id: 'c9', key: 'TC-9' }) as never)

    await accept(open())

    await waitFor(() =>
      expect(screen.getByTestId('Address')).toHaveTextContent('/projects/p1/cases/c9'),
    )
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('stays and says why when the server refuses a field the editor does not draw', async () => {
    drivingAFailedWrite()
    const post = serve()
    post.mockRejectedValue(
      new ApiError(400, 'Some fields need attention', { issueKey: ['That issue was deleted.'] }),
    )

    await accept(open())

    expect(await screen.findByTestId('CaseEditor.Error')).toHaveTextContent(
      'issueKey: That issue was deleted.',
    )
    expect(screen.getByTestId('Address')).toHaveTextContent('/projects/p1/cases/new')
  })

  it('keeps a proposal’s precondition rather than creating it again when the text is edited', async () => {
    const post = serve({
      ...PROPOSAL,
      issueKey: null,
      testCase: { ...PROPOSAL.testCase!, preconditions: [{ conditionId: 'k1' }] },
    })
    post.mockResolvedValue(aCase({ id: 'c9', key: 'TC-9' }) as never)
    vi.spyOn(api, 'postText').mockResolvedValue({
      title: 'Refund a card',
      objective: null,
      tags: [],
      background: [{ title: 'A signed-in buyer', body: [] }],
      steps: [{ id: null, keyword: 'GIVEN', action: 'a declined payment' }],
    } as never)
    const user = open()
    await waitFor(() => expect(scenario().value).toContain('a declined payment'))

    await user.type(scenario(), ' again')
    await accept(user)

    await waitFor(() => expect(post).toHaveBeenCalledTimes(1))
    expect(post).toHaveBeenCalledWith('/projects/p1/ai-proposals/ap1/accept', {
      testCase: expect.objectContaining({ preconditions: [{ conditionId: 'k1' }] }),
    })
  })

  it.each([
    ['one already decided', { ...PROPOSAL, status: 'ACCEPTED' as const }, 'already been decided'],
    ['one that cannot be read', { ...PROPOSAL, testCase: null }, 'can no longer be read'],
  ])('opens no editor for %s, and links back', async (_, proposal, sentence) => {
    serve(proposal)
    open()

    expect(await screen.findByTestId('CaseEditor.ProposalClosed')).toHaveTextContent(sentence)
    expect(screen.getByRole('link', { name: 'Back to PAY-12' })).toHaveAttribute('href', '/issues/PAY-12')
    expect(screen.queryByTestId('CaseEditor.AcceptProposal')).not.toBeInTheDocument()
  })
})
