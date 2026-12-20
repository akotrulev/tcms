import { render, screen, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { IngestionJob, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions } from '../../test/permissions'
import { aProject } from '../../test/fixtures'
import { IngestionJobPage } from './IngestionJobPage'

/**
 * One posted report — the binder's screen.
 *
 * Three things here that nothing else can check:
 *
 *   1. **A capped list says it is capped.** The server serves 50 names beside a true
 *      `unmatchedCount`; a reader who binds all 50 and sees the count unchanged would otherwise
 *      conclude the binding did not work.
 *   2. **A report that opened no run says so, positively.** It is a designed outcome — a run of
 *      zero cases would report itself complete — and it is the shape of the FIRST report most
 *      teams post, so it must not read as an error or as a missing link.
 *   3. **Bind is disabled without `project:contribute`, not hidden.** It is the same key that writes a
 *      case's automation key, which Automation Service deliberately does not hold.
 */

const JOB: IngestionJob = {
  id: 'job-1',
  status: 'COMPLETED',
  format: 'JUNIT',
  runId: 'run-9',
  runKey: 'TR-9',
  matchedCount: 3,
  unmatchedCount: 2,
  unmatched: [
    {
      name: 'com.acme.GhostTest#one that failed',
      normalizedName: 'com.acme.ghosttest#one that failed',
      outcome: 'FAILED',
    },
    {
      name: 'com.acme.GhostTest#one that passed',
      normalizedName: 'com.acme.ghosttest#one that passed',
      outcome: 'PASSED',
    },
  ],
  reportUrl: '/api/v1/projects/p1/ingestions/job-1/report',
  createdAt: '2026-08-06T09:00:00Z',
}

function mockApi(permissions: PermissionKey[], job: IngestionJob = JOB) {
  return vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions)
    if (path.includes('/ingestions/')) return job
    if (path.startsWith('/projects/p1')) return aProject({ id: 'p1', key: 'OLB', name: 'Banking' })
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderPage() {
  return render(
    <TestProviders
      client={createTestQueryClient()}
      userId="user-1"
      route="/projects/p1/ingestions/job-1"
    >
      <Routes>
        <Route path="/projects/:projectId/ingestions/:jobId" element={<IngestionJobPage />} />
      </Routes>
    </TestProviders>,
  )
}

describe('IngestionJobPage', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('lists the unmatched tests with what the runner said about each', async () => {
    mockApi(['project:read', 'project:contribute'])
    renderPage()

    const rows = await screen.findAllByTestId('Ingestion.UnmatchedRow')
    expect(rows).toHaveLength(2)
    // The outcome is on the wire because it changes the urgency: an unmatched FAILURE is a red
    // test nobody is being told about, where an unmatched pass is unrecorded coverage.
    expect(within(rows[0]).getByText('Failed')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Passed')).toBeInTheDocument()
  })

  it('says the list was cut when the server served fewer names than it counted', async () => {
    mockApi(['project:read', 'project:contribute'], { ...JOB, unmatchedCount: 120 })
    renderPage()

    expect(await screen.findByTestId('Ingestion.Capped')).toHaveTextContent(/first 2 of 120/i)
  })

  it('does not claim the list was cut when it was not', async () => {
    mockApi(['project:read', 'project:contribute'])
    renderPage()

    await screen.findAllByTestId('Ingestion.UnmatchedRow')
    expect(screen.queryByTestId('Ingestion.Capped')).not.toBeInTheDocument()
  })

  it('explains a report that opened no run, rather than showing a missing link', async () => {
    mockApi(['project:read', 'project:contribute'], { ...JOB, runId: null, runKey: null })
    renderPage()

    expect(await screen.findByTestId('Ingestion.NoRun')).toHaveTextContent(/no run was opened/i)
    expect(screen.queryByTestId('Ingestion.RunLink')).not.toBeInTheDocument()
  })

  it('disables Bind without project:contribute, rather than hiding it', async () => {
    mockApi(['project:read'])
    renderPage()

    const rows = await screen.findAllByTestId('Ingestion.UnmatchedRow')
    expect(within(rows[0]).getByTestId('Ingestion.Bind')).toBeDisabled()
  })

  it('says every test found a case when there is nothing to bind', async () => {
    mockApi(['project:read', 'project:contribute'], { ...JOB, unmatchedCount: 0, unmatched: [] })
    renderPage()

    expect(await screen.findByText('Every test found a case')).toBeInTheDocument()
  })

  it('offers the posted report when the server sent a URL for it', async () => {
    mockApi(['project:read', 'project:contribute'])
    renderPage()

    expect(await screen.findByTestId('Ingestion.DownloadReport')).toBeInTheDocument()
  })

  it('offers it even when every test matched — that is when it is most wanted', async () => {
    // The control is in the header rather than in the panel for exactly this: the panel is a
    // DataRegion that renders nothing when `unmatched` is empty, and a report where everything
    // matched is when somebody most wants to check what was actually posted — a test that never
    // ran is absent from `unmatched` and absent from the run, and looks like one never written.
    mockApi(['project:read', 'project:contribute'], { ...JOB, unmatchedCount: 0, unmatched: [] })
    renderPage()

    expect(await screen.findByTestId('Ingestion.DownloadReport')).toBeInTheDocument()
  })

  it('renders no download for a job posted before uploads were kept', async () => {
    // `reportUrl` is null for every historical row and no migration can change that. The control
    // keys on the URL rather than on the status or the format, so there is nothing to render — a
    // button here would 404 on every job in an upgraded instance.
    mockApi(['project:read', 'project:contribute'], { ...JOB, reportUrl: null })
    renderPage()

    await screen.findAllByTestId('Ingestion.UnmatchedRow')
    expect(screen.queryByTestId('Ingestion.DownloadReport')).not.toBeInTheDocument()
  })
})
