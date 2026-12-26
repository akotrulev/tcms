/**
 * The panel's code arriving: what the dialog shows until it does, and where focus goes. `./AssistantPanel`
 * is held back by hand here, and the panel is opened by its shortcut so that one import is in flight:
 * Vitest answers a second, concurrent one with the real module.
 */
import * as DialogPrimitive from '@radix-ui/react-dialog'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createRef } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { anAssistModel, anAssistStatus } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { Assistant } from './Assistant'

const chunk = vi.hoisted(() => {
  let release!: () => void
  const held = new Promise<void>((resolve) => {
    release = resolve
  })
  return { held, release }
})

vi.mock('./AssistantPanel', async (importOriginal) => {
  await chunk.held
  return importOriginal()
})

beforeEach(() => {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (path === '/assist') return anAssistStatus({ models: [anAssistModel()] })
    if (path === '/projects') return []
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
})

describe('the assistant panel’s chunk', () => {
  it('leaves the dialog usable while it loads, then focuses the field', async () => {
    const user = userEvent.setup()
    render(
      <TestProviders client={createTestQueryClient()} userId="u1">
        <Assistant />
      </TestProviders>,
    )
    await screen.findByRole('button', { name: 'Ask the assistant' })

    await user.keyboard('{Control>}j{/Control}')

    const dialog = screen.getByRole('dialog', { name: 'Assistant' })
    expect(screen.getByTestId('Assistant.Loading')).toHaveAttribute('aria-busy', 'true')
    expect(screen.getByRole('button', { name: 'Close the assistant' })).toBeInTheDocument()
    await waitFor(() => expect(dialog).toHaveFocus())

    chunk.release()

    await waitFor(() => expect(screen.getByTestId('Assistant.Input')).toHaveFocus())
    expect(screen.queryByTestId('Assistant.Loading')).not.toBeInTheDocument()
  })

  it('leaves focus where the person put it when the panel arrives late', async () => {
    const { AssistantPanel } = await vi.importActual<typeof import('./AssistantPanel')>('./AssistantPanel')
    const panel = (
      <DialogPrimitive.Root open modal={false}>
        <AssistantPanel
          models={[anAssistModel()]}
          projectId={undefined}
          projectName={undefined}
          page={null}
          from="/"
          conversations={{ exchanges: [], answering: false, send: vi.fn(), stop: vi.fn(), restart: vi.fn() }}
          input={createRef<HTMLTextAreaElement>()}
          onLeave={vi.fn()}
          close={null}
        />
      </DialogPrimitive.Root>
    )
    render(
      <TestProviders client={createTestQueryClient()} userId="u1">
        <button autoFocus>Elsewhere</button>
        {panel}
      </TestProviders>,
    )

    expect(screen.getByRole('button', { name: 'Elsewhere' })).toHaveFocus()
  })
})
