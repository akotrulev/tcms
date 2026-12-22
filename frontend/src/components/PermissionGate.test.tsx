import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import type { EffectivePermissions, PermissionKey } from '../api/types'
import { allModules } from '../test/permissions'
import { TestProviders } from '../test/TestProviders'
import { createTestQueryClient } from '../test/queryClient'
import { PermissionGate } from './PermissionGate'
import { drivingAFailedRead } from '../test/renderFailures'

/**
 * The one component that turns a denied permission into a disabled control with a reason.
 *
 * Both defects §31's browser pass found are locked here, because both were invisible to the
 * build and the linter:
 *
 *   1. **A `Tooltip` wrapped directly around a disabled control never fires** — a disabled control
 *      has `pointer-events: none`, so no hover event reaches it and the control greys out and
 *      explains nothing, which is the *worse* half of the original defect.
 *   2. **`wrapper="block"` inside a menu.** A menu list is a plain `<ul>`; an `inline-flex`
 *      anchor in it makes the items flow along one line. The suite tree's kebab menu rendered
 *      its three items side by side, and both gates were green while it was unreadable.
 *
 * ## What T16 changed about how defect 2 is asserted
 *
 * It used to read `getComputedStyle(anchor).display`, which worked because Emotion injected the
 * `sx` prop into jsdom as a real stylesheet. Tailwind's utilities are compiled into `index.css`
 * and **jsdom loads no stylesheet**, so that expression now returns `''` for every class this
 * component could carry — it would pass, or fail, without reference to the code. The assertion is
 * on the class the wrapper carries instead. That is genuinely weaker: it proves the component
 * chose `block`, not that `block` laid out as a block. What still holds the layout honest is
 * `index.css`'s own utility, which is Tailwind's and not this app's to get wrong.
 */

const PROJECT = '11111111-1111-1111-1111-111111111111'

/**
 * A `/me/permissions` body. Keys are `ALL` unless named in `qualified` — the same "list only the
 * exceptions" rule the seeded catalogue follows, so a test that does not care about qualifiers
 * reads exactly as it did before §65 put them on the wire.
 */
const answer = (
  permissions: PermissionKey[],
  qualified: Partial<Record<PermissionKey, 'OWN' | 'PLAN_SCOPE'>> = {},
): EffectivePermissions => ({
  projectId: PROJECT,
  permissions: permissions.map((key) => ({ key, qualifier: qualified[key] ?? 'ALL' })),
  modules: allModules(),
})

function renderGated(ui: ReactNode) {
  return render(<TestProviders client={createTestQueryClient()}>{ui}</TestProviders>)
}

describe('PermissionGate', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('renders the control enabled and unwrapped when the caller holds the permission', async () => {
    vi.spyOn(api, 'get').mockResolvedValue(answer(['case:create']))

    renderGated(
      <PermissionGate projectId={PROJECT} permission="case:create">
        {({ allowed }) => (
          <button type="button" disabled={!allowed} data-testid="NewCase">
            New case
          </button>
        )}
      </PermissionGate>,
    )

    await waitFor(() => expect(screen.getByRole('button', { name: 'New case' })).toBeEnabled())
  })

  it('disables the control and explains why when the caller does not', async () => {
    vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))

    renderGated(
      <PermissionGate projectId={PROJECT} permission="case:create">
        {({ allowed }) => (
          <button type="button" disabled={!allowed} data-testid="NewCase">
            New case
          </button>
        )}
      </PermissionGate>,
    )

    const button = await screen.findByRole('button', { name: 'New case' })
    await waitFor(() => expect(button).toBeDisabled())
    // The gated control keeps its testid — a disabled button is still the button under test.
    expect(button).toHaveAttribute('data-testid', 'NewCase')
  })

  /**
   * Defect 1. The assertion is on the *hover reaching the tooltip*, not on the wrapper's
   * existence — remove the span and MUI's `pointer-events: none` swallows the event, so this
   * test goes red for the reason the user would have noticed.
   */
  it('shows the reason on hover, which a Tooltip wrapped directly on a disabled control cannot', async () => {
    const user = userEvent.setup()
    vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))

    renderGated(
      <PermissionGate projectId={PROJECT} permission="project:contribute">
        {({ allowed }) => (
          <button type="button" disabled={!allowed} data-testid="Delete">
            Delete
          </button>
        )}
      </PermissionGate>,
    )

    const button = await screen.findByRole('button', { name: 'Delete' })
    await waitFor(() => expect(button).toBeDisabled())

    await user.hover(button.parentElement as HTMLElement)

    expect(await screen.findByRole('tooltip')).toHaveTextContent(
      'Needs Edit, review and approve work, held by Member, Manager and Company Admin.',
    )
  })

  it('does not wrap or explain an allowed control, so an enabled button carries no tooltip', async () => {
    const user = userEvent.setup()
    vi.spyOn(api, 'get').mockResolvedValue(answer(['project:contribute']))

    renderGated(
      <PermissionGate projectId={PROJECT} permission="project:contribute">
        {({ allowed }) => (
          <button type="button" disabled={!allowed} data-testid="Delete">
            Delete
          </button>
        )}
      </PermissionGate>,
    )

    // Re-queried inside `waitFor` rather than captured once: the denied branch nests the control
    // in a Tooltip anchor and the allowed branch does not, so the transition REMOUNTS the button
    // and a reference taken while pending is detached by the time it is enabled.
    await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled())

    await user.hover(screen.getByRole('button', { name: 'Delete' }))
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
  })

  /**
   * Defect 2. Asserted on the anchor rather than as a screenshot: the readable symptom was three
   * menu items on one line, and the mechanical cause is an inline anchor inside a `<ul>`. See the
   * module header for why this reads the class rather than the computed `display`.
   */
  describe('the wrapper the denied branch needs', () => {
    const denied = (wrapper: 'inline' | 'block') => (
      <ul role="menu">
        <PermissionGate projectId={PROJECT} permission="project:contribute" wrapper={wrapper}>
          {({ allowed }) => (
            <li role="menuitem" aria-disabled={!allowed} data-testid="Delete">
              Delete
            </li>
          )}
        </PermissionGate>
      </ul>
    )

    it('lays out as a block inside a menu, so the items stack instead of flowing inline', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))
      renderGated(denied('block'))

      const item = await screen.findByTestId('Delete')
      const anchor = item.parentElement as HTMLElement
      await waitFor(() => expect(item).toHaveAttribute('aria-disabled', 'true'))

      expect(anchor).toHaveClass('block')
    })

    it('lays out inline by default, for a flex row of buttons', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))
      renderGated(denied('inline'))

      const anchor = (await screen.findByTestId('Delete')).parentElement as HTMLElement
      expect(anchor).toHaveClass('inline-flex')
    })

    it('marks the wrapper presentational, so it does not break menu/menuitem for a screen reader', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))
      renderGated(denied('block'))

      const anchor = (await screen.findByTestId('Delete')).parentElement as HTMLElement
      expect(anchor).toHaveAttribute('role', 'none')
    })
  })

  describe('the three-state policy reaches the rendered control', () => {
    it('renders disabled while the answer is in flight, never enabled-then-disabled', () => {
      // The window in which a click would land before the answer does.
      vi.spyOn(api, 'get').mockReturnValue(new Promise(() => {}))

      renderGated(
        <PermissionGate projectId={PROJECT} permission="case:create">
          {({ allowed }) => (
            <button type="button" disabled={!allowed} data-testid="NewCase">
              New case
            </button>
          )}
        </PermissionGate>,
      )

      expect(screen.getByRole('button', { name: 'New case' })).toBeDisabled()
    })

    it('renders enabled when the permission call failed — the fall-open path, on screen', async () => {
      // The failed permission read is the subject: this is the fall-open path, on screen.
      drivingAFailedRead()
      vi.spyOn(api, 'get').mockRejectedValue(new TypeError('Failed to fetch'))

      renderGated(
        <PermissionGate projectId={PROJECT} permission="case:create">
          {({ allowed }) => (
            <button type="button" disabled={!allowed} data-testid="NewCase">
              New case
            </button>
          )}
        </PermissionGate>,
      )

      await waitFor(() => expect(screen.getByRole('button', { name: 'New case' })).toBeEnabled())
    })
  })

  it('lets the child decide what disabled means for it, rather than cloning a prop on', async () => {
    // A render prop, not `cloneElement`: an `<a>` takes neither `disabled` nor `aria-disabled`
    // meaningfully, and cloning a prop onto whatever arrives is how a disabled-LOOKING anchor
    // ships — one that still navigates on Enter and on middle-click (§31).
    vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))

    renderGated(
      <PermissionGate projectId={PROJECT} permission="project:contribute">
        {({ allowed }) =>
          allowed ? (
            <a href="/projects/x/cases/1/edit" data-testid="EditCase">
              Edit case
            </a>
          ) : (
            <button type="button" disabled data-testid="EditCase">
              Edit case
            </button>
          )
        }
      </PermissionGate>,
    )

    const control = await screen.findByTestId('EditCase')
    await waitFor(() => expect(control.tagName).toBe('BUTTON'))
    expect(control).not.toHaveAttribute('href')
    expect(control).toBeDisabled()
  })

  /**
   * `authorId` — the gate asking about the ROW, not only about the caller.
   *
   * Asserted through the rendered button rather than through `useCan`, because §62's lesson is
   * exactly that a component test can pass for the wrong reason: an element the framework never
   * processed is neither enabled nor disabled, and "not disabled" read identically to "not there".
   */
  describe('authorId — project:contribute OWN', () => {
    const CALLER = '99999999-9999-4999-8999-999999999999'
    const COLLEAGUE = '88888888-8888-4888-8888-888888888888'

    const renderDelete = (authorId: string | null) =>
      render(
        <TestProviders client={createTestQueryClient()} userId={CALLER}>
          <PermissionGate projectId={PROJECT} permission="project:contribute" authorId={authorId}>
            {({ allowed }) => (
              <button type="button" disabled={!allowed} data-testid="Delete">
                Delete
              </button>
            )}
          </PermissionGate>
        </TestProviders>,
      )

    it('enables Delete on the callers own case and disables it on a colleagues', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:contribute'], { 'project:contribute': 'OWN' }))

      const mine = renderDelete(CALLER)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled())
      mine.unmount()

      renderDelete(COLLEAGUE)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled())
    })

    it('explains it with the restriction, and the tooltip is reachable', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:contribute'], { 'project:contribute': 'OWN' }))
      renderDelete(COLLEAGUE)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled())

      // Hovering the WRAPPER, not the button: MUI puts `pointer-events: none` on a disabled
      // control, which is the defect this component exists to prevent and would leave the
      // greyed-out button explaining nothing.
      await userEvent.hover(screen.getByTestId('Delete').parentElement as HTMLElement)
      expect(await screen.findByRole('tooltip')).toHaveTextContent(/you created/)
    })

    it('disables Delete on an UNAUTHORED case rather than treating null as a match', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:contribute'], { 'project:contribute': 'OWN' }))
      renderDelete(null)

      await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeDisabled())
    })

    it('leaves an unqualified grant enabled on every row, author or not', async () => {
      // The guard that keeps the three tests above from passing against a gate that disables
      // Delete for everybody — which is what a wrong `authorId` comparison would produce, and
      // which would look like a working feature to anyone who only tested the Member.
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:contribute']))
      renderDelete(COLLEAGUE)

      await waitFor(() => expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled())
    })
  })

  /**
   * The any-of form (§255), for an action a caller can reach by more than one route.
   *
   * The `.feature` import is the one that needed it: a folder plans `CREATE` rows and `UPDATE`
   * rows, so either `case:create` or `project:contribute` gives a caller work the screen can do — and the
   * server answers 200 with the rest of the rows refused. Gating on one of the two would grey the
   * entry point out for somebody it would have served, which is this component's own rule inverted.
   */
  describe('several keys, any one of which is enough', () => {
    function renderImport() {
      return renderGated(
        <PermissionGate projectId={PROJECT} permission={['case:create', 'project:contribute']}>
          {({ allowed }) => (
            <button type="button" disabled={!allowed} data-testid="Import">
              Import feature files
            </button>
          )}
        </PermissionGate>,
      )
    }

    it('enables the control on the SECOND key alone', async () => {
      // `project:contribute` and not `case:create`: a gate asking only about the first would disable this,
      // and the caller can still have every existing case rewritten from the file.
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read', 'project:contribute']))
      renderImport()

      await waitFor(() => expect(screen.getByRole('button', { name: 'Import feature files' })).toBeEnabled())
    })

    it('disables it only when neither is held, and names both', async () => {
      vi.spyOn(api, 'get').mockResolvedValue(answer(['project:read']))
      renderImport()

      await waitFor(() => expect(screen.getByRole('button', { name: 'Import feature files' })).toBeDisabled())
      await userEvent.hover(screen.getByTestId('Import').parentElement as HTMLElement)
      // Both, joined with "or": the caller needs one, and naming only the first would send somebody
      // to ask for a permission when the other was already on its way to them. The holders are the
      // UNION for the same reason — a role holding either key is a role that could unblock this.
      expect(await screen.findByRole('tooltip')).toHaveTextContent(
        'Needs Create test cases or edit, review and approve work, held by Member, Manager and Company Admin.',
      )
    })
  })
})
