import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { ReleaseProof, Stack } from '../../api/types'
import { aProofCase, aProofIssue, aReleaseProof } from '../../test/fixtures'
import { MEMBER_KEYS, heldPermissions } from '../../test/permissions'
import { ProofMapPage } from './ProofMapPage'
import { PROOF, WEB, renderAt } from './testSupport'

const SHARED = aProofCase({ caseId: 'c9', caseKey: 'TC-9' })
const TWICE = aReleaseProof({
  issues: [
    aProofIssue({ key: 'A-1', proof: 'TO_TEST', cases: [SHARED] }),
    aProofIssue({ key: 'A-2', proof: 'TO_TEST', cases: [SHARED] }),
  ],
})

function serving(proof: ReleaseProof = PROOF, stacks: Stack[] = [WEB]) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/projects/p1/stacks') return stacks
    if (/^\/me\/permissions/.test(path)) return heldPermissions(MEMBER_KEYS)
    if (/^\/releases\/rel1\/proof$/.test(path)) return proof
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
}

function Address() {
  return <output data-testid="Address">{useLocation().search}</output>
}

const mount = (search = '') =>
  renderAt(
    <Routes>
      <Route
        path="/projects/:projectId/ship-room/proof"
        element={
          <>
            <ProofMapPage />
            <Address />
          </>
        }
      />
    </Routes>,
    `/projects/p1/ship-room/proof${search}`,
  )

const address = () => screen.getByTestId('Address').textContent

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('ProofMapPage', () => {
  it('names the release and counts each result beside the bar', async () => {
    serving()

    mount()

    const legend = await screen.findByTestId('ProofMap.Legend')
    expect(legend).toHaveTextContent('2 passed1 failed1 blocked or skipped1 not run1 before the last change')
    expect(screen.getByText('Tests in Web 2.4.0')).toBeInTheDocument()
    expect(screen.getByText('Pick a case to see its result.')).toBeInTheDocument()
  })

  it('writes the list view to the address and takes it off again', async () => {
    serving()
    mount('?as=list')
    await screen.findByRole('table')

    await userEvent.click(screen.getByRole('button', { name: 'Map' }))

    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(address()).toBe('')
  })

  it('names the story in the address only for a case that proves two', async () => {
    serving(TWICE)
    mount()
    const marks = await screen.findAllByRole('button', { name: 'TC-9, Not run' })

    await userEvent.click(marks[1])

    expect(address()).toBe('?case=c9&story=A-2')
    await waitFor(() => expect(marks[1]).toHaveAttribute('aria-pressed', 'true'))
    expect(marks[0]).toHaveAttribute('aria-pressed', 'false')
  })

  it('drops the story from the address for a case of one story', async () => {
    serving()
    mount('?case=c9&story=A-2')

    await userEvent.click(await screen.findByRole('button', { name: 'TC-2, Failed' }))

    expect(address()).toBe('?case=c2')
  })

  it('goes back to the Ship room with no stack where there is none', async () => {
    serving(PROOF, [])

    mount()

    expect(await screen.findByTestId('ProofMap.Sprint.Empty')).toBeInTheDocument()
    expect(screen.getByTestId('ProofMap.Back')).toHaveAttribute('href', '/projects/p1/ship-room')
  })
})
