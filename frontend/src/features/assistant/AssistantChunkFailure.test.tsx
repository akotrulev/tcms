/**
 * A deploy under an open tab: the panel's chunk is gone when it is first asked for. The panel is opened
 * by its shortcut, not the click: a click also focuses the button, which preloads, and Vitest answers
 * a second, concurrent import of a mocked module with the real one.
 */
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { anAssistModel, anAssistStatus } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { renderingIntoAnErrorBoundary } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { Assistant } from './Assistant'

const requested = vi.hoisted(() => vi.fn())

vi.mock('./AssistantPanel', () => {
  requested()
  return {
    get AssistantPanel(): never {
      throw new TypeError('Failed to fetch dynamically imported module: /assets/AssistantPanel-old.js')
    },
  }
})

describe('the assistant panel’s chunk, gone', () => {
  it('is asked for on hover, then offers a reload inside the panel and still closes', async () => {
    renderingIntoAnErrorBoundary() // the failed chunk is the subject
    vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
      if (path === '/assist') return anAssistStatus({ models: [anAssistModel()] })
      if (path === '/projects') return []
      throw new Error(`unmocked read: ${path}`)
    }) as typeof api.get)
    const user = userEvent.setup()
    render(
      <TestProviders client={createTestQueryClient()} userId="u1">
        <Assistant />
      </TestProviders>,
    )

    const button = await screen.findByRole('button', { name: 'Ask the assistant' })
    expect(requested).not.toHaveBeenCalled()
    await user.hover(button)
    await vi.dynamicImportSettled()
    expect(requested).toHaveBeenCalled()
    expect(screen.queryByTestId('Assistant.Panel')).not.toBeInTheDocument()

    await user.keyboard('{Control>}j{/Control}')

    expect(await screen.findByTestId('Assistant.Content.Skew')).toHaveTextContent('A newer version is available')
    expect(screen.getByRole('button', { name: 'Reload' })).toBeInTheDocument()
    expect(screen.getByRole('dialog', { name: 'Assistant' })).toBeInTheDocument()
    expect(sessionStorage.getItem('tcms.skewReloadAttempted')).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Close the assistant' }))
    await waitFor(() => expect(screen.queryByTestId('Assistant.Panel')).not.toBeInTheDocument())
  })
})
