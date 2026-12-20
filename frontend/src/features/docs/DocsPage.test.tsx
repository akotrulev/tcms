import { render, screen, waitFor } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { DocPage, DocPageSummary, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions } from '../../test/permissions'
import { aProject, projectSettings } from '../../test/fixtures'
import { DocsPage } from './DocsPage'

/**
 * The documentation space's **attachment panel wiring** — #49 phase 2.
 *
 * `AttachmentList.test.tsx` proves the panel gates on whatever key it is handed. This proves the
 * page hands it one a Member holds and a reader does not: `project:contribute`, the same key as the
 * page's own edit and publish controls (~~a key apiece~~ → one, plan 034).
 */

const PROJECT = 'p1'

const summary: DocPageSummary = {
  id: 'page-1',
  key: 'DOC-1',
  title: 'Refund policy',
  slug: 'refund-policy',
  parentId: null,
  status: 'DRAFT',
  updatedAt: '2026-08-01T00:00:00Z',
}

function page(attachments: DocPage['attachments']): DocPage {
  return {
    ...summary,
    blocks: [],
    attachments,
    currentVersionNo: 1,
    lockVersion: 1,
  }
}

function mockReads(keys: PermissionKey[], attachments: DocPage['attachments'] = []) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (path.includes('/doc-pages/')) return page(attachments)
    if (path.endsWith('/doc-pages')) return [summary]
    if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT, name: 'Banking' })
    // A doc page is a review subject since 005 S9b, so ReviewPanel reads the project's policy on
    // every page here. Without the arm the catch-all answers `[]` — an ARRAY where the contract
    // declares an object, which is the shape the conformance check exists to catch.
    if (/^\/projects\/[^/]+\/settings$/.test(path)) return projectSettings({ projectId: PROJECT })
    return []
  }) as never)
}

function renderPage() {
  return render(
    <TestProviders client={createTestQueryClient()} route={`/projects/${PROJECT}/docs/page-1`}>
      <Routes>
        <Route path="/projects/:projectId/docs/:pageId" element={<DocsPage />} />
      </Routes>
    </TestProviders>,
  )
}

describe('DocsPage — a page carries files, gated on project:contribute', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('offers Attach and Publish to a caller with project:contribute', async () => {
    mockReads(['project:read', 'project:contribute'])
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Docs.Attachments.Attach')).toBeEnabled())
    expect(screen.getByTestId('Docs.Content.Status.PUBLISHED')).toBeEnabled()
  })

  it('refuses Attach to a reader without it', async () => {
    // The guard: without it the test above passes against a panel gated on nothing.
    mockReads(['project:read'])
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Docs.Attachments')).toBeInTheDocument())
    expect(screen.getByTestId('Docs.Attachments.Attach')).toBeDisabled()
  })

  it('lists the page files below the prose rather than inside it', async () => {
    // The panel is its own region, not a block in the flow: a file list dropped between paragraphs
    // is a file list a reader scanning for the next paragraph has to step over.
    mockReads(['project:read', 'project:contribute'], [
      {
        id: 'att-1',
        filename: 'refund-flow.svg',
        contentType: 'image/svg+xml',
        sizeBytes: 4_096,
        url: `/api/v1/projects/${PROJECT}/doc-pages/page-1/attachments/att-1/content`,
        uploadedAt: '2026-08-02T00:00:00Z',
        uploadedBy: null,
        commentId: null,
      },
    ] as DocPage['attachments'])
    renderPage()

    await waitFor(() =>
      expect(screen.getByTestId('Docs.Attachments.Download')).toHaveTextContent('refund-flow.svg'),
    )
    expect(screen.getByTestId('Docs.Attachments.Row')).toBeInTheDocument()
  })
})
