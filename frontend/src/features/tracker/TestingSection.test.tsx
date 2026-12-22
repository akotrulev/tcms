import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, api } from '../../api/client'
import type { Issue, PermissionKey } from '../../api/types'
import { anIssue, aTestVerdict } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { MustTestSwitch, TestingSection } from './TestingSection'

/** Plan 043, S4 — the issue page's verdicts and its must-test mark. */

let keys: PermissionKey[]

function show(issue: Issue) {
  render(
    <TestProviders client={createTestQueryClient()} userId="u1">
      <TestingSection issue={issue} />
      <MustTestSwitch issue={issue} />
    </TestProviders>,
  )
  return { user: userEvent.setup() }
}

const mustTest = () => screen.getByRole('switch', { name: 'Must test' })

beforeEach(() => {
  vi.restoreAllMocks()
  keys = MEMBER_KEYS
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path.startsWith('/me/permissions')) return heldPermissions(keys, {}, 'p1')
    throw new Error(`unmocked read: ${path}`)
  }) as never)
})

describe('the Testing section', () => {
  it('is absent for an issue nobody has tested', () => {
    show(anIssue({ verdicts: [] }))

    expect(screen.queryByTestId('IssueDetail.TestingSection')).not.toBeInTheDocument()
  })

  it('shows each release’s latest verdict and keeps the earlier ones behind History', async () => {
    const { user } = show(
      anIssue({
        verdicts: [
          aTestVerdict({ id: 'ck3', result: 'CLEARED', checked: null, version: '2.4' }),
          aTestVerdict({ id: 'ck2', result: 'FAIL', note: 'Crashed on save', version: '2.4' }),
          aTestVerdict({ id: 'ck1', releaseId: 'rel0', version: '2.3', note: 'Fine then' }),
        ],
      }),
    )

    expect(screen.queryByText('Crashed on save')).not.toBeInTheDocument()
    expect(screen.getByText('Fine then')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'History · 1' }))

    expect(screen.getByText('Crashed on save')).toBeInTheDocument()
    expect(screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual([
      'Backend 2.4',
      'Backend 2.3',
    ])
  })
})

describe('the must-test switch', () => {
  it('reads as asked while it saves, and goes back when refused', async () => {
    drivingAFailedWrite()
    let refuse: (error: Error) => void = () => {}
    vi.spyOn(api, 'patch').mockReturnValue(
      new Promise((_, reject) => {
        refuse = reject
      }) as never,
    )
    const { user } = show(anIssue({ mustTest: false }))
    await waitFor(() => expect(mustTest()).toBeEnabled())

    await user.click(mustTest())
    expect(mustTest()).toBeChecked()
    expect(mustTest()).toBeDisabled()
    refuse(new ApiError(403, 'No.'))

    await waitFor(() => expect(mustTest()).not.toBeChecked())
  })

  it('is disabled without issue:write', async () => {
    keys = []
    show(anIssue({ mustTest: true }))

    expect(mustTest()).toBeChecked()
    await waitFor(() => expect(mustTest()).toBeDisabled())
  })
})
