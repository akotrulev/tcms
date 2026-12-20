import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { Artifact, PermissionKey } from '../../api/types'
import { TestProviders } from '../../test/TestProviders'
import { anArtifact } from '../../test/fixtures'
import { heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { ArtifactTable } from './ArtifactTable'

/**
 * The register's three reachable kinds render **three different controls**, and one of them must
 * not be an anchor.
 *
 * This row exists because the table is the one place in the product where a link that leaves for
 * somebody else's site sits directly beside a link that fetches from this API with a bearer token.
 * An `EXTERNAL_URL` *is* an `<a href>` — it has to be — and a `FILE` copied from it would render
 * identically, look correct in a review, and answer **401** the moment anyone clicked it. Nothing
 * about the string in `url` says which of the two it is; `kind` does, and that is what this asserts.
 */

const base = {
  scope: 'PROJECT',
  category: 'SignOff',
  status: 'ACTIVE',
  inherited: false,
  description: null,
  docPageId: null,
  filename: null,
  sizeBytes: null,
  updatedBy: { id: 'u1', displayName: 'L. Lead', email: 'l@x.test', avatarUrl: null },
  updatedAt: '2026-08-02T00:00:00Z',
} as const

const rows = [
  {
    ...base,
    id: 'a-file',
    kind: 'FILE',
    title: 'Release 1 sign-off',
    filename: 'sign-off.pdf',
    sizeBytes: 82_000,
    url: '/api/v1/projects/p1/artifacts/a-file/content',
  },
  {
    ...base,
    id: 'a-link',
    kind: 'EXTERNAL_URL',
    title: 'Environment wiki',
    url: 'https://wiki.example.test/env',
  },
] as unknown as Artifact[]

/**
 * The row actions read `project:contribute` at the ROW's scope, so every render in this file issues the
 * permission query — see §202: a test whose read fails now fails, rather than quietly rendering the
 * fail-closed state and asserting against it.
 */
function mockPermissions(
  permissions: PermissionKey[],
  qualified: Record<string, 'OWN' | 'PLAN_SCOPE'> = {},
) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(permissions, qualified)
    throw new Error(`unmocked read: ${path}`)
  }) as never)
}

function renderTable(given: Artifact[] = rows) {
  return render(
    <TestProviders client={createTestQueryClient()}>
      <ArtifactTable rows={given} showInheritance={false} projectId="p1" />
    </TestProviders>,
  )
}

describe('ArtifactTable', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    mockPermissions(['project:contribute'])
  })

  it('downloads a FILE through a button and links an EXTERNAL_URL through an anchor', () => {
    renderTable()

    const download = screen.getByTestId('Artifacts.Row.Download')
    expect(download.tagName).toBe('BUTTON')
    expect(download).not.toHaveAttribute('href')

    // The other half of the pair, asserted in the same render: the external link keeps its `href`.
    // Without it this file would pass equally well against a table that turned BOTH into buttons,
    // which would break the one kind that genuinely is a hyperlink.
    expect(screen.getByTestId('Artifacts.Row.Link')).toHaveAttribute(
      'href',
      'https://wiki.example.test/env',
    )
  })

  it('names the uploaded file for a screen reader while showing the artifact title', () => {
    // Two different strings on purpose: the register lists documents by what they ARE, and what
    // lands in the downloads folder is what the uploader called the file.
    renderTable()

    const download = screen.getByTestId('Artifacts.Row.Download')
    expect(download).toHaveTextContent('Release 1 sign-off')
    expect(download).toHaveAccessibleName('Download sign-off.pdf')
  })

  /*
    §209 — the two acts, and the gate read at the row's own scope.

    The register is the one table in the product holding rows at two scopes side by side, and
    `project:contribute` is qualified by exactly that. Asking the plain key would enable the control on
    every row for a Member and turn each project-scope click into a 403 — `ui-rules` §4's
    renders-then-rejects.
  */
  describe('Row actions', () => {
    const superseded = anArtifact({
      id: 'a-old',
      title: 'Sign-off v1',
      status: 'SUPERSEDED',
      supersededById: 'a-new',
    })
    const replacement = anArtifact({ id: 'a-new', title: 'Sign-off v2' })
    const planRow = anArtifact({ id: 'a-plan', scope: 'PLAN', title: 'Cycle snapshot' })

    it('archives an ACTIVE row and offers Restore as a second, disabled item', async () => {
      const put = vi
        .spyOn(api, 'put')
        .mockResolvedValue(anArtifact({ id: 'a-new', status: 'ARCHIVED' }) as never)
      renderTable([replacement])

      // The gate is fail-closed while the permission query is in flight, so a pending verdict and
      // a refused one render identically — §208's rule for the same shape one module over.
      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))
      // Both items are rendered, always. One control flipping between Archive and Restore is the
      // meaning-swapping toggle `ui-rules` §4 refuses; the state decides which is live.
      expect(await screen.findByTestId('Artifacts.Row.Restore')).toHaveAttribute('aria-disabled', 'true')
      await userEvent.click(screen.getByTestId('Artifacts.Row.Archive'))

      await waitFor(() =>
        expect(put).toHaveBeenCalledWith('/projects/p1/artifacts/a-new/status', {
          status: 'ARCHIVED',
        }),
      )
    })

    it('names what replaced a superseded row, and refuses the two STATUS acts on it', async () => {
      renderTable([superseded, replacement])

      const chip = screen.getAllByTestId('Artifacts.Row.Status')[0]
      expect(chip).toHaveTextContent('Superseded')
      // Titles, never ids: the pointer is a uuid and the reader needs the document's name. It is
      // resolved from the rows already on screen, which the same-scope rule guarantees.
      await userEvent.hover(chip)
      expect(await screen.findByRole('tooltip')).toHaveTextContent('Sign-off v2')

      /*
        ~~The whole kebab was disabled here~~ → **A6**: the menu opens, and only the two acts that
        have nowhere to go are greyed. `SUPERSEDED` is a fact about another row, so neither status
        act applies; correcting a title is not a status act and the server does not refuse it — so
        a shut kebab would put the register's one edit path out of reach on every row anybody has
        ever replaced.
      */
      const actions = screen
        .getAllByTestId('Artifacts.Row.Actions')
        .find((button) => button.getAttribute('aria-label')?.includes('Sign-off v1'))!
      await waitFor(() => expect(actions).toBeEnabled())
      await userEvent.click(actions)

      expect(await screen.findByTestId('Artifacts.Row.Edit')).not.toHaveAttribute(
        'aria-disabled',
        'true',
      )
      expect(screen.getByTestId('Artifacts.Row.Archive')).toHaveAttribute('aria-disabled', 'true')
      expect(screen.getByTestId('Artifacts.Row.Restore')).toHaveAttribute('aria-disabled', 'true')
    })

    it('A6: corrects a row through PATCH, sending only the three editable fields', async () => {
      const patch = vi
        .spyOn(api, 'patch')
        .mockResolvedValue(anArtifact({ id: 'a-new', title: 'Sign-off v2 (final)' }) as never)
      renderTable([replacement])

      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))
      await userEvent.click(await screen.findByTestId('Artifacts.Row.Edit'))

      const title = await screen.findByTestId('Artifacts.Edit.Title')
      await userEvent.clear(title)
      await userEvent.type(title, 'Sign-off v2 (final)')
      await userEvent.click(screen.getByTestId('Artifacts.Edit.Submit'))

      await waitFor(() => expect(patch).toHaveBeenCalled())
      const [path, body] = patch.mock.calls[0] as [string, Record<string, unknown>]
      expect(path).toBe('/projects/p1/artifacts/a-new')
      expect(body.title).toBe('Sign-off v2 (final)')
      // Scope, kind and the payload columns are `updatable = false` — a control for any of them
      // would be `ui-rules`' write-path-ignores defect, so the body must not carry them either.
      expect(body).not.toHaveProperty('scope')
      expect(body).not.toHaveProperty('kind')
      expect(body).not.toHaveProperty('url')
    })

    it('A6: an emptied description is sent as null, not as an empty string', async () => {
      const patch = vi.spyOn(api, 'patch').mockResolvedValue(anArtifact({ id: 'a-new' }) as never)
      renderTable([anArtifact({ id: 'a-new', description: 'The old note' })])

      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))
      await userEvent.click(await screen.findByTestId('Artifacts.Row.Edit'))

      await userEvent.clear(await screen.findByTestId('Artifacts.Edit.Description'))
      await userEvent.click(screen.getByTestId('Artifacts.Edit.Submit'))

      await waitFor(() => expect(patch).toHaveBeenCalled())
      const [, body] = patch.mock.calls[0] as [string, Record<string, unknown>]
      // '' would store a description that is present and blank, which renders as an empty caption
      // line under the title. `null` is the wire's "clear it".
      expect(body.description).toBeNull()
    })

    it('A6: Remove confirms first, and the confirmation names what a FILE costs', async () => {
      mockPermissions(['project:contribute'])
      const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
      renderTable([anArtifact({ id: 'a-file', kind: 'FILE', title: 'Environment guide' })])

      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))
      await userEvent.click(await screen.findByTestId('Artifacts.Row.Delete'))

      // The dialog, not the request — archiving skips confirmation because it destroys nothing and
      // this does not: for a FILE the bytes go with the row.
      expect(await screen.findByText(/deletes the uploaded file as well/i)).toBeInTheDocument()
      expect(del).not.toHaveBeenCalled()

      await userEvent.click(screen.getByTestId('Artifacts.Delete.Confirm'))
      await waitFor(() => expect(del).toHaveBeenCalledWith('/projects/p1/artifacts/a-file'))
    })

    it('A6: shuts the row actions for a reader without project:contribute', async () => {
      mockPermissions(['project:read'])
      renderTable([replacement])

      const actions = await screen.findByTestId('Artifacts.Row.Actions')
      // The tooltip is the barrier: a refused row and a pending one are both disabled.
      await userEvent.hover(actions.parentElement as HTMLElement)
      await waitFor(() => expect(screen.getByRole('tooltip')).toHaveTextContent('held by Member'))
      expect(actions).toBeDisabled()
    })

    /*
      C7 — the row's own promise, which is not a permission and must not be mixed into one.

      Until `writeOnce` reached the wire both refusals were `409`s the client could not predict, so
      Correct… enabled on a frozen row and the register answered after the correction had been
      typed — §31's disable-don't-hide, unfollowable for want of one boolean. What the pair below
      pins is that the same caller, with the same keys, gets opposite verdicts on two rows: only a
      property of the ROW can produce that.
    */
    it('greys Correct… and Remove… on a sign-off record, and says why inside the menu', async () => {
      mockPermissions(['project:contribute'])
      renderTable([anArtifact({ id: 'a-signed', title: 'Signed off', writeOnce: true })])

      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))

      expect(await screen.findByTestId('Artifacts.Row.Edit'))
        .toHaveAttribute('aria-disabled', 'true')
      expect(screen.getByTestId('Artifacts.Row.Delete')).toHaveAttribute('aria-disabled', 'true')
      // Archive is untouched: circulation is not content, and a signed record out of use is
      // exactly what ARCHIVED says. Without this the test would pass against a menu that shut
      // itself entirely, which is the §229 mistake one status over.
      expect(screen.getByTestId('Artifacts.Row.Archive')).not.toHaveAttribute(
        'aria-disabled',
        'true',
      )
      // MUI raises no hover events on a disabled MenuItem, so the reason is a line in the menu
      // rather than a tooltip nobody can read.
      expect(screen.getByTestId('Artifacts.Row.WriteOnce')).toHaveTextContent(/sign-off record/i)
    })

    it('leaves both live on an ordinary row, so the test above is about writeOnce', async () => {
      mockPermissions(['project:contribute'])
      renderTable([replacement])

      await waitFor(() => expect(screen.getByTestId('Artifacts.Row.Actions')).toBeEnabled())
      await userEvent.click(screen.getByTestId('Artifacts.Row.Actions'))

      expect(await screen.findByTestId('Artifacts.Row.Edit'))
        .not.toHaveAttribute('aria-disabled', 'true')
      expect(screen.getByTestId('Artifacts.Row.Delete')).not.toHaveAttribute('aria-disabled', 'true')
      expect(screen.queryByTestId('Artifacts.Row.WriteOnce')).not.toBeInTheDocument()
    })

    it('refuses Correct on a PROJECT row under a PLAN_SCOPE grant, and not on a plan row', async () => {
      // No grant carries the qualifier today; the mechanism is retained, so the client keeps to it.
      mockPermissions(['project:contribute'], { 'project:contribute': 'PLAN_SCOPE' })
      renderTable([replacement, planRow])

      const byRow = (title: string) =>
        screen
          .getAllByTestId('Artifacts.Row.Actions')
          .find((button) => button.getAttribute('aria-label')?.includes(title))!

      await waitFor(() => expect(byRow('Cycle snapshot')).toBeEnabled())
      await userEvent.click(byRow('Sign-off v2'))
      expect(await screen.findByTestId('Artifacts.Row.Edit')).toHaveAttribute('aria-disabled', 'true')
      // The server checks a delete on the key alone.
      expect(screen.getByTestId('Artifacts.Row.Delete')).not.toHaveAttribute('aria-disabled', 'true')

      await userEvent.keyboard('{Escape}')
      await userEvent.click(byRow('Cycle snapshot'))
      expect(await screen.findByTestId('Artifacts.Row.Edit')).not.toHaveAttribute('aria-disabled', 'true')
    })
  })
})

describe('the table has real column headers', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    mockPermissions(['project:contribute'])
  })

  it('emits th, not td, in its header row', () => {
    // Renders audit 1.10, the only accessibility defect it found: built from `TableCell`, this
    // header row emitted `<td>`, so a screen-reader user got no column headers at all — and it
    // was visibly the odd table out, sentence case in the sans face against mono uppercase
    // everywhere else, because `TableHeaderCell` is what carries that treatment.
    const { container } = renderTable()
    const head = container.querySelector('thead')!
    expect(head.querySelectorAll('th').length).toBeGreaterThan(0)
    expect(head.querySelectorAll('td')).toHaveLength(0)
  })
})
