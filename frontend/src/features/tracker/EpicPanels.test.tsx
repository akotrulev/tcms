/** Plan 048 FE1: an epic shows its acceptance criteria, as a story does. */
import { render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { Issue } from '../../api/types'
import { TooltipProvider } from '../../components/ui'
import { anIssue, anIssueType } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { EpicPanels } from './EpicPanels'

const EPIC = anIssueType({ id: 'ty-epic', name: 'Epic', level: 'EPIC' })

function open(overrides: Partial<Issue> = {}) {
  render(
    <TestProviders client={createTestQueryClient()} route="/issues/PRJ-1">
      <TooltipProvider>
        <EpicPanels issue={anIssue({ type: EPIC, ...overrides })} />
      </TooltipProvider>
    </TestProviders>,
  )
}

beforeEach(() => {
  vi.restoreAllMocks()
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(MEMBER_KEYS)
    if (/^\/issues\/[^/]+\/doc-links$/.test(path)) return []
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

describe('EpicPanels acceptance criteria', () => {
  it('lists the criteria in order with how many are met', () => {
    open({
      acceptanceCriteria: [
        { id: 'ac-2', text: 'Exports are logged', done: false, position: 1 },
        { id: 'ac-1', text: 'Invoices import from CSV', done: true, position: 0 },
      ],
    })

    const rows = screen.getAllByTestId('Epic.Criteria.Item')
    expect(rows.map((row) => row.textContent)).toEqual([
      expect.stringContaining('Invoices import from CSV'),
      expect.stringContaining('Exports are logged'),
    ])
    expect(screen.getByTestId('Epic.Criteria.Count')).toHaveTextContent('1 of 2')
  })

  it.each([
    ['none is written', []],
    ['the server sends none', undefined],
  ])('draws no criteria panel when %s', (_name, acceptanceCriteria) => {
    open({ acceptanceCriteria })

    expect(screen.queryByTestId('Epic.Criteria')).not.toBeInTheDocument()
    expect(screen.getByTestId('Epic.Children')).toBeInTheDocument()
  })
})
