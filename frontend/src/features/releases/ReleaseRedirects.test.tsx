import { render, screen } from '@testing-library/react'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { aRelease } from '../../test/fixtures'
import { ReleaseNewRedirect, ReleaseRedirect } from './ReleaseRedirects'

function Where() {
  const location = useLocation()
  return <span data-testid="Where">{location.pathname}</span>
}

function renderAt(route: string) {
  return render(
    <TestProviders client={createTestQueryClient()} route={route}>
      <Routes>
        <Route path="/projects/:projectId/releases/new" element={<ReleaseNewRedirect />} />
        <Route path="/releases/:releaseId" element={<ReleaseRedirect />} />
        <Route path="/projects/:projectId/releases" element={<Where />} />
        <Route path="/projects/:projectId/releases/:releaseId" element={<Where />} />
      </Routes>
    </TestProviders>,
  )
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('the retired New release address', () => {
  it('lands on the release list of the same project', async () => {
    renderAt('/projects/p1/releases/new')

    expect(await screen.findByTestId('Where')).toHaveTextContent('/projects/p1/releases')
    expect(screen.getByTestId('Where').textContent).not.toContain('new')
  })
})

describe('the project-less release address an issue links to', () => {
  it('reads the release and lands on it under its project', async () => {
    vi.spyOn(api, 'get').mockResolvedValue(aRelease({ id: 'r-24', projectId: 'p9' }) as never)
    renderAt('/releases/r-24')

    expect(await screen.findByTestId('Where')).toHaveTextContent('/projects/p9/releases/r-24')
  })

  it('shows the failed region, not a blank page, when the release cannot be read', async () => {
    const { drivingAFailedRead } = await import('../../test/renderFailures')
    drivingAFailedRead()
    vi.spyOn(api, 'get').mockRejectedValue(new Error('gone'))
    renderAt('/releases/missing')

    expect(await screen.findByTestId('ReleaseRedirect.Error')).toBeInTheDocument()
  })
})
