import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import router from '../../app/router.tsx?raw'
import { AccessRedirect } from './AccessRedirect'

function Where() {
  return <p>{useLocation().pathname}</p>
}

describe('AccessRedirect', () => {
  it('TP-052 (AC17): sends /access to People', async () => {
    render(
      <MemoryRouter initialEntries={['/projects/p1/access']}>
        <Routes>
          <Route path="/projects/:projectId/access" element={<AccessRedirect />} />
          <Route path="/projects/:projectId/settings/people" element={<Where />} />
        </Routes>
      </MemoryRouter>,
    )

    expect(await screen.findByText('/projects/p1/settings/people')).toBeInTheDocument()
  })

  it('TP-052: is what the router serves at /access', () => {
    expect(router).toContain('path="/projects/:projectId/access" element={<AccessRedirect />}')
  })
})
