import { render, screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { RunbookSummary } from '../../api/types'
import { aRunbookSummary } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { RunbooksPage } from './RunbooksPage'

/** Plan 045, S6. */

function show(rows: RunbookSummary[]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/runbooks') return rows
    throw new Error(`unmocked read: ${path}`)
  }) as never)
  render(
    <TestProviders client={createTestQueryClient()} route="/projects/p1/runbooks">
      <Routes>
        <Route path="/projects/:projectId/runbooks" element={<RunbooksPage />} />
      </Routes>
    </TestProviders>,
  )
}

beforeEach(() => vi.restoreAllMocks())

describe('the runbooks of a project', () => {
  it('lists areas by name with “No area” last, each linking to its runbook', async () => {
    show([
      aRunbookSummary({ areaId: null, areaName: null, testCount: 1, lastRunAt: null }),
      aRunbookSummary({ areaId: 'a-pay', areaName: 'Payments', testCount: 2 }),
      aRunbookSummary({ areaId: 'a-acc', areaName: 'Accounts' }),
    ])

    const links = await screen.findAllByTestId('Runbooks.AreaLink')

    expect(links.map((link) => [link.textContent, link.getAttribute('href')])).toEqual([
      ['Accounts', '/projects/p1/runbooks/a-acc'],
      ['Payments', '/projects/p1/runbooks/a-pay'],
      ['No area', '/projects/p1/runbooks/none'],
    ])
    expect(screen.getByTestId('Runbooks.List')).toHaveTextContent('Never run')
    expect(screen.getByTestId('Runbooks.List')).toHaveTextContent('2 live tests')
  })

  it('says how a first runbook is made when there is none', async () => {
    show([])

    expect(await screen.findByTestId('Runbooks.Content.Empty')).toHaveTextContent('No runbook yet')
  })
})
