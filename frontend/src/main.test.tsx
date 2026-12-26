import { act } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { BUILD_ID } from './lib/reportClientError'

/*
  Starting the app must not hand a build its reload attempt back. `main.tsx` used to clear the mark
  on every start, and a start is exactly what a reload causes: a chunk that stayed missing reloaded
  the page, the start cleared the mark, the chunk failed again, and so on for ever. `/login` is a
  lazy chunk, so a signed-out user could reach that with nothing on screen to stop it.

  The router and the providers are stubbed because the subject is what the entry module itself does.
*/
vi.mock('./app/router', () => ({ AppRouter: () => <p>started</p> }))
vi.mock('./app/Providers', () => ({
  Providers: ({ children }: { children: React.ReactNode }) => children,
}))

const GUARD_KEY = 'tcms.skewReloadAttempted'

beforeEach(() => {
  sessionStorage.clear()
  document.body.innerHTML = '<div id="root"></div>'
})

afterEach(() => {
  sessionStorage.clear()
  document.body.innerHTML = ''
})

it("keeps this build's spent reload attempt when the app starts again", async () => {
  sessionStorage.setItem(GUARD_KEY, BUILD_ID)

  await act(async () => {
    await import('./main')
  })

  expect(document.body).toHaveTextContent('started')
  expect(sessionStorage.getItem(GUARD_KEY)).toBe(BUILD_ID)
})
