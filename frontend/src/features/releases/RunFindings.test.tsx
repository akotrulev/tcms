import { render, screen, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AnnouncerProvider } from '../../a11y/AnnouncerProvider'
import { api } from '../../api/client'
import type { PermissionKey, ReleaseContents, RunbookRun } from '../../api/types'
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue'
import { TooltipProvider } from '../../components/ui'
import {
  aFindingMark,
  aReleaseContents,
  aRunbookRun,
  aRunResult,
  aSmokeTest,
} from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { ReleaseStepDialog } from './ReleaseStepDialog'
import type { ReleaseStep } from './releaseSteps'
import { RunPage } from './RunPage'

/** Plan 046, S5 (TP-084) — the run page's findings and the close dialog's count. */

let run: RunbookRun
let contents: ReleaseContents
let keys: PermissionKey[]

beforeEach(() => {
  vi.restoreAllMocks()
  run = aRunbookRun({
    status: 'FINISHED',
    areaId: null,
    results: [
      aRunResult({ testId: 'rt1', key: 'T1', title: 'Passes', outcome: 'PASSED' }),
      aRunResult({ testId: 'rt2', key: 'T2', title: 'Breaks', outcome: 'FAILED' }),
    ],
  })
  contents = aReleaseContents({ status: 'CUT', version: '2.4.0', productionAt: '2026-12-22T09:00:00Z', smokeTest: aSmokeTest() })
  keys = MEMBER_KEYS
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    if (path === '/releases/rel1/runbook-runs/rr1') return run
    if (path === '/releases/rel1/contents') return contents
    if (path === '/projects/p1/stacks') return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

const sessionRecovery = {
  reportUnauthorized: () => {},
  registerUnsavedWork: () => () => {},
  hasUnsavedWork: () => false,
  registerReauthHandler: () => () => {},
}

function openRun() {
  render(
    <AnnouncerProvider>
      <SessionRecoveryContext.Provider value={sessionRecovery}>
        <TooltipProvider>
          <TestProviders
            client={createTestQueryClient()}
            route="/projects/p1/releases/rel1/runs/rr1"
            userId="u1"
          >
            <Routes>
              <Route path="/projects/:projectId/releases/:releaseId/runs/:runId" element={<RunPage />} />
            </Routes>
          </TestProviders>
        </TooltipProvider>
      </SessionRecoveryContext.Provider>
    </AnnouncerProvider>,
  )
}

function openStep(step: ReleaseStep) {
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <ReleaseStepDialog projectId="p1" releaseId="rel1" step={step} onClose={() => {}} opener={null} />
    </TestProviders>,
  )
}

describe('the run page', () => {
  it('offers Write finding on the failed result alone, addressed to that test', async () => {
    openRun()

    const write = await screen.findByRole('link', { name: 'Write finding for T2' })
    expect(write).toHaveAttribute('href', '/projects/p1/releases/rel1/findings/new?runId=rr1&testId=rt2')
    expect(screen.getAllByTestId('Run.WriteFindingButton')).toHaveLength(1)
  })

  it('offers none once the release is closed', async () => {
    contents = aReleaseContents({ status: 'CLOSED' })
    openRun()

    await screen.findByTestId('Run.Results')
    expect(screen.queryByTestId('Run.WriteFindingButton')).not.toBeInTheDocument()
  })

  it('disables it for somebody who may not contribute', async () => {
    keys = ['project:read']
    openRun()

    expect(await screen.findByRole('button', { name: 'Write finding for T2' })).toBeDisabled()
  })

  it('lists the run’s findings with what became of them', async () => {
    run.findings = [
      aFindingMark({ id: 'fn1', number: 1, title: 'Total is wrong', status: 'LOGGED', issueKey: 'DPT-31' }),
    ]
    openRun()

    const list = await screen.findByTestId('Run.Findings')
    expect(list).toHaveTextContent('Logged as DPT-31')
    expect(within(list).getByRole('link', { name: '#1 Total is wrong' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings/fn1',
    )
  })

  it('says none was recorded', async () => {
    openRun()

    expect(await screen.findByText('None recorded.')).toBeInTheDocument()
  })
})

describe('the close dialog', () => {
  it('counts the findings still to verify, links to them and does not stop the close', async () => {
    contents = { ...contents, openFindingCount: 4 }
    openStep('close')

    const open = await screen.findByTestId('ReleaseStep.OpenFindings')
    expect(open).toHaveTextContent('4 findings still to verify')
    expect(within(open).getByRole('link', { name: 'Show findings' })).toHaveAttribute(
      'href',
      '/projects/p1/releases/rel1/findings',
    )
    expect(screen.getByTestId('ReleaseStep.ConfirmButton')).toBeEnabled()
  })

  it('says nothing where none is open', async () => {
    openStep('close')

    await screen.findByTestId('ReleaseStep.ConfirmButton')
    expect(screen.queryByTestId('ReleaseStep.OpenFindings')).not.toBeInTheDocument()
  })

  it('does not count them when marking in production', async () => {
    contents = { ...contents, productionAt: null, openFindingCount: 4 }
    openStep('production')

    await screen.findByTestId('ReleaseStep.ConfirmButton')
    expect(screen.queryByTestId('ReleaseStep.OpenFindings')).not.toBeInTheDocument()
  })
})
