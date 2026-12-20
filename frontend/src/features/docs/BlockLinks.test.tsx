import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { BlockLink, DocPage, DocPageSummary, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { createTestQueryClient } from '../../test/queryClient'
import { heldPermissions } from '../../test/permissions'
import { aCase, aCaseSummary, aProject, aSuite, projectSettings } from '../../test/fixtures'
import { DocsPage } from './DocsPage'

/**
 * The block-link screen — §172, and the gap §169 recorded: `useLinkBlock` and `useUnlinkBlock`
 * existed with **no caller anywhere in `src/`**, so `doc_link` had an endpoint, a read model, a
 * coverage marker and a case-end panel, and no way to create one from the documentation side.
 *
 * Most of the tests here are about the payload rather than the rendering, because the rendering is
 * the half a green build already covers: the component compiled and typechecked while the hook it
 * should have called had no caller at all. §173 added the withdrawal confirmation and §174 the
 * in-place correction of the claim; both live here because both are this screen's.
 */

const PROJECT = 'p1'

const summary: DocPageSummary = {
  id: 'page-1',
  key: 'DOC-1',
  title: 'Refund policy',
  slug: 'refund-policy',
  parentId: null,
  status: 'PUBLISHED',
  updatedAt: '2026-08-01T00:00:00Z',
}

const link: BlockLink = {
  id: 'link-1',
  sourceType: 'TEST_CASE',
  sourceId: 'case-9',
  sourceKey: 'TC-42',
  sourceTitle: 'Refund is refused after 30 days',
  relationship: 'REFERENCES',
}

function page(links: BlockLink[]): DocPage {
  return {
    ...summary,
    blocks: [
      {
        id: 'block-1',
        position: 1,
        blockType: 'paragraph',
        level: null,
        text: 'A refund is issued within 30 days of purchase.',
        rows: null,
        attachmentId: null,
        links,
        coverage: null,
      },
    ],
    attachments: [],
    currentVersionNo: 1,
    lockVersion: 1,
  }
}

/**
 * The page is re-read after every write, so the reads are a function of a mutable variable rather
 * than a fixed value: `useLinkBlock` invalidates the page key, and a fixture that answered the same
 * body forever would let a hook that never invalidated pass this file.
 */
let served: BlockLink[] = []

function mockReads(keys: PermissionKey[]) {
  served = []
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys)
    if (path.includes('/doc-pages/')) return page(served)
    if (path.endsWith('/doc-pages')) return [summary]
    if (path.includes('/cases')) {
      return {
        items: [aCaseSummary({ id: 'case-9', key: 'TC-42', title: 'Refund is refused after 30 days' })],
        facets: [],
        page: 0,
        size: 20,
        total: 1,
      }
    }
    if (path.endsWith('/suites')) return [aSuite({ id: 'suite-3', key: 'TS-3', name: 'Refunds' })]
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

/** `useCan` is fail-closed while pending, so every enabled assertion needs the answer to land. */
async function linkButtonEnabled() {
  await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.AddButton')).toBeEnabled())
}

describe('a block carries the links that claim to verify it', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('names the source and what it claims, from the shared relationship map', async () => {
    mockReads(['project:read'])
    served = [link]
    renderPage()

    const item = await screen.findByTestId('Docs.Block.Links.Item')
    // "References", not REFERENCES: the three are not synonyms, and the wire value lower-cased is
    // what a second screen spells slightly differently.
    expect(item).toHaveTextContent('TC-42')
    expect(item).toHaveTextContent('Refund is refused after 30 days')
    expect(item).toHaveTextContent('References')
    expect(within(item).getByRole('link')).toHaveAttribute(
      'href',
      `/projects/${PROJECT}/cases/case-9`,
    )
  })

  it('offers no way to link or unlink without project:contribute', async () => {
    mockReads(['project:read'])
    served = [link]
    renderPage()

    await screen.findByTestId('Docs.Block.Links.Item')
    // Disabled rather than absent (§31) — a caller without the key sees that the product does this.
    await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.AddButton')).toBeDisabled())
    // Remove is absent rather than disabled, matching the case end's half of the same act.
    expect(screen.queryByTestId('Docs.Block.Links.Remove')).not.toBeInTheDocument()
  })

  it('posts the chosen case to the block it was opened from, and shows it', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      served = [link]
      return link
    }) as never)
    renderPage()
    await linkButtonEnabled()

    await user.click(screen.getByTestId('Docs.Block.Links.AddButton'))
    await user.click(await screen.findByRole('combobox', { name: 'Case' }))
    await user.click(await screen.findByRole('option', { name: /TC-42/ }))
    await user.click(screen.getByTestId('Docs.Block.LinkDialog.Confirm'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        `/projects/${PROJECT}/doc-pages/page-1/blocks/block-1/links`,
        { sourceType: 'TEST_CASE', sourceId: 'case-9', relationship: 'VERIFIES' },
      ),
    )
    // The block's own list, not the create's answer: `DocBlock.links` is read straight off
    // `doc_link` in the same request, so invalidating is right here and wrong on the case end,
    // where the panel is served from a projection an event refreshes (§169).
    expect(await screen.findByTestId('Docs.Block.Links.Item')).toHaveTextContent('TC-42')
  })

  it('sends the kind the toggle holds, not the picker that was touched last', async () => {
    // The defect the toggle exists to prevent: pick a case, change your mind, pick a suite. A form
    // inferring the kind from whichever control has a value would send TEST_CASE with a suite's id
    // — a real row of the wrong table, so the server's project check passes and the link points at
    // something nobody chose.
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    const post = vi.spyOn(api, 'post').mockResolvedValue(link as never)
    renderPage()
    await linkButtonEnabled()

    await user.click(screen.getByTestId('Docs.Block.Links.AddButton'))
    await user.click(await screen.findByRole('combobox', { name: 'Case' }))
    await user.click(await screen.findByRole('option', { name: /TC-42/ }))
    await user.click(screen.getByTestId('Docs.Block.LinkDialog.Kind.SUITE'))
    await user.click(screen.getByRole('combobox', { name: 'Suite' }))
    await user.click(await screen.findByRole('option', { name: /TS-3/ }))
    await user.click(screen.getByTestId('Docs.Block.LinkDialog.Confirm'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(expect.any(String), {
        sourceType: 'SUITE',
        sourceId: 'suite-3',
        relationship: 'VERIFIES',
      }),
    )
  })

  it('withdraws a link by its own id, on the page rather than the block', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    served = [link]
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.Remove')).toBeInTheDocument())
    await user.click(screen.getByTestId('Docs.Block.Links.Remove'))
    await user.click(await screen.findByTestId('Docs.Block.Links.Unlink.Confirm'))

    // `.../doc-pages/{pageId}/links/{linkId}` — the block id is not in the path, because a link
    // row is unique in the page and the delete names the row rather than re-deriving it.
    await waitFor(() =>
      expect(del).toHaveBeenCalledWith(`/projects/${PROJECT}/doc-pages/page-1/links/link-1`),
    )
  })

  /**
   * §173. The two rows below are the ones a "does the button call the hook?" test cannot make: the
   * click used to BE the delete, and the whole change is that it is no longer.
   */
  it('names the case in the confirmation and sends nothing until it is confirmed', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    served = [link]
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.Remove')).toBeInTheDocument())
    await user.click(screen.getByTestId('Docs.Block.Links.Remove'))

    // The object by name, not "this link" — `ui-rules` §4. The key alone would not do it either:
    // a page can carry the same key twice under different blocks.
    expect(await screen.findByTestId('Docs.Block.Links.Unlink.Target')).toHaveTextContent(
      'TC-42 — Refund is refused after 30 days',
    )
    // The dialog is open and NOTHING has been sent. This is the assertion the slice exists for.
    expect(del).not.toHaveBeenCalled()
  })

  /**
   * §174. The claim is the field the coverage matrix counts, and until now the only way to fix one
   * was to withdraw the link and make another — which rewrote createdBy to whoever noticed.
   */
  it('corrects the claim in place, on the link rather than the block', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    served = [link]
    const patch = vi.spyOn(api, 'patch').mockImplementation((async () => {
      served = [{ ...link, relationship: 'VERIFIES' }]
      return served[0]
    }) as never)
    const post = vi.spyOn(api, 'post')
    renderPage()

    await waitFor(() =>
      expect(screen.getByTestId('Docs.Block.Links.Relationship')).toBeEnabled(),
    )
    await user.click(screen.getByTestId('Docs.Block.Links.Relationship'))
    await user.click(await screen.findByTestId('Docs.Block.Links.Relationship.VERIFIES'))

    await waitFor(() =>
      expect(patch).toHaveBeenCalledWith(
        `/projects/${PROJECT}/doc-pages/page-1/links/link-1`,
        { relationship: 'VERIFIES' },
      ),
    )
    // PATCH on the link, not a second POST on the block: the create is keyed on (block, source)
    // and answers 200 without writing when that pair is already linked, so re-posting a different
    // relationship changes nothing at all.
    expect(post).not.toHaveBeenCalled()
  })

  it('does not spend a request on choosing the value it already has', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    served = [link]
    const patch = vi.spyOn(api, 'patch').mockResolvedValue(link as never)
    renderPage()

    await waitFor(() =>
      expect(screen.getByTestId('Docs.Block.Links.Relationship')).toBeEnabled(),
    )
    await user.click(screen.getByTestId('Docs.Block.Links.Relationship'))
    // REFERENCES is what the fixture link already claims. The server answers 200 and writes
    // nothing, which is right of the server and pointless from here — the round trip also
    // invalidates the page.
    await user.click(await screen.findByTestId('Docs.Block.Links.Relationship.REFERENCES'))

    await waitFor(() =>
      expect(screen.queryByTestId('Docs.Block.Links.Relationship.REFERENCES')).not.toBeInTheDocument(),
    )
    expect(patch).not.toHaveBeenCalled()
  })

  it('sends nothing when the confirmation is cancelled', async () => {
    const user = userEvent.setup()
    mockReads(['project:read', 'project:contribute'])
    served = [link]
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    renderPage()

    await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.Remove')).toBeInTheDocument())
    await user.click(screen.getByTestId('Docs.Block.Links.Remove'))
    await user.click(await screen.findByTestId('Docs.Block.Links.Unlink.Cancel'))

    await waitFor(() =>
      expect(screen.queryByTestId('Docs.Block.Links.Unlink')).not.toBeInTheDocument(),
    )
    expect(del).not.toHaveBeenCalled()
    // The chip survives — a cancelled confirmation must not have removed the row optimistically.
    expect(screen.getByTestId('Docs.Block.Links.Item')).toHaveTextContent('TC-42')
  })
})

/**
 * A8 (§230) — a case carried here from its own screen.
 *
 * `doc_link`'s block arm is writable from this side alone, so the trip is the product's only path
 * from "this case verifies a requirement" to a recorded link. What matters is that the case
 * **survives the journey**: the reader arrives on a page they did not choose, walks the tree to the
 * one they want, and presses Link on a paragraph — three navigations after the intent was formed.
 *
 * The `linkCase` id is read once by the page and drilled down, which is also why the picker has to
 * accept a value the case *search* did not return: the query is the case's own label and the server
 * answers whatever it answers.
 */
describe('a case carried in from its own screen is already chosen', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  function mockIntentReads(keys: PermissionKey[]) {
    served = []
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path.startsWith('/me/permissions')) return heldPermissions(keys)
      if (path.includes('/doc-pages/')) return page(served)
      if (path.endsWith('/doc-pages')) return [summary]
      // The detail read, before the list arm below it — `/cases/case-9` matches both.
      if (/\/cases\/[^/]+$/.test(path)) {
        return aCase({ id: 'case-9', key: 'TC-42', title: 'Refund is refused after 30 days' })
      }
      // Deliberately empty: the carried case is not in the search answer, which is the ordinary
      // case once the query is its own label. A picker that trusted the served options alone would
      // hold a value matching nothing.
      if (path.includes('/cases')) return { items: [], facets: [], page: 0, size: 20, total: 1 }
      if (path.endsWith('/suites')) return [aSuite({ id: 'suite-3', key: 'TS-3', name: 'Refunds' })]
      if (/^\/projects\/[^/]+$/.test(path)) return aProject({ id: PROJECT, name: 'Banking' })
      // A doc page is a review subject since 005 S9b, so ReviewPanel reads the project's policy on
      // every page here. Without the arm the catch-all answers `[]` — an ARRAY where the contract
      // declares an object, which is the shape the conformance check exists to catch.
      if (/^\/projects\/[^/]+\/settings$/.test(path)) return projectSettings({ projectId: PROJECT })
      return []
    }) as never)
  }

  function renderCarrying(query: string) {
    return render(
      <TestProviders
        client={createTestQueryClient()}
        route={`/projects/${PROJECT}/docs/page-1${query}`}
      >
        <Routes>
          <Route path="/projects/:projectId/docs/:pageId" element={<DocsPage />} />
        </Routes>
      </TestProviders>,
    )
  }

  it('says whose coverage is being claimed, and names the case on every Link', async () => {
    mockIntentReads(['project:read', 'project:contribute'])
    renderCarrying('?linkCase=case-9')

    // The banner renders on the id alone — it is the first thing on screen and the case read is
    // still in flight — so what is awaited here is the *name*, not the element.
    await waitFor(() =>
      expect(screen.getByTestId('Docs.LinkIntent')).toHaveTextContent('TC-42'),
    )
    const banner = screen.getByTestId('Docs.LinkIntent')
    expect(banner).toHaveTextContent('Refund is refused after 30 days')
    // The way back to the case, so a dismissible banner is not the only exit.
    expect(within(banner).getByTestId('Docs.LinkIntent.Case')).toHaveAttribute(
      'href',
      `/projects/${PROJECT}/cases/case-9`,
    )
    await waitFor(() =>
      expect(screen.getByTestId('Docs.Block.Links.AddButton')).toHaveTextContent('Link TC-42'),
    )
  })

  it('posts the carried case without it being picked again', async () => {
    const user = userEvent.setup()
    mockIntentReads(['project:read', 'project:contribute'])
    const post = vi.spyOn(api, 'post').mockImplementation((async () => {
      served = [link]
      return link
    }) as never)
    renderCarrying('?linkCase=case-9')

    await waitFor(() => expect(screen.getByTestId('Docs.Block.Links.AddButton')).toBeEnabled())
    await user.click(screen.getByTestId('Docs.Block.Links.AddButton'))
    // Straight to Confirm: nothing is typed and no option is opened, which is the point of the
    // whole feature — and a Confirm still disabled here would mean the seed reached the input and
    // not the value.
    await user.click(await screen.findByTestId('Docs.Block.LinkDialog.Confirm'))

    await waitFor(() =>
      expect(post).toHaveBeenCalledWith(
        `/projects/${PROJECT}/doc-pages/page-1/blocks/block-1/links`,
        { sourceType: 'TEST_CASE', sourceId: 'case-9', relationship: 'VERIFIES' },
      ),
    )
  })

  it('stops carrying it when asked, and the dialog goes back to empty', async () => {
    const user = userEvent.setup()
    mockIntentReads(['project:read', 'project:contribute'])
    renderCarrying('?linkCase=case-9')

    await screen.findByTestId('Docs.LinkIntent')
    await user.click(screen.getByTestId('Docs.LinkIntent.Stop'))

    await waitFor(() => expect(screen.queryByTestId('Docs.LinkIntent')).not.toBeInTheDocument())
    await waitFor(() =>
      expect(screen.getByTestId('Docs.Block.Links.AddButton')).toHaveTextContent('Link a case'),
    )
    await user.click(screen.getByTestId('Docs.Block.Links.AddButton'))
    // Nothing chosen, so nothing to send: the intent is gone from the dialog too, not just from
    // the banner that announced it.
    expect(await screen.findByTestId('Docs.Block.LinkDialog.Confirm')).toBeDisabled()
  })

  it('keeps the case while the reader walks the tree to another page', async () => {
    const user = userEvent.setup()
    mockIntentReads(['project:read', 'project:contribute'])
    renderCarrying('?linkCase=case-9')

    await waitFor(() =>
      expect(screen.getByTestId('Docs.LinkIntent')).toHaveTextContent('TC-42'),
    )
    // The first click of the journey: the page somebody lands on is rarely the page their case
    // verifies, so a tree link that rebuilt only the path would end the intent immediately.
    await user.click(await screen.findByTestId('Docs.Tree.Item'))

    expect(await screen.findByTestId('Docs.LinkIntent')).toHaveTextContent('TC-42')
  })
})
