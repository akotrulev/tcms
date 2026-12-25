import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import type { Stack } from '../../api/types'
import { aStack } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { TestProviders } from '../../test/TestProviders'
import { SprintStackPicker } from './SprintStackPicker'
import { useSprint } from './useSprint'

const STACKS = [aStack({ id: 'st1', name: 'Web' }), aStack({ id: 'st2', name: 'App', position: 1 })]

function Subject({ allStacks }: { allStacks?: boolean }) {
  const sprint = useSprint('p1', { allStacks })
  return (
    <>
      <SprintStackPicker sprint={sprint} testId="Board.StackPicker" />
      <p>{sprint.state.isSuccess ? `on ${sprint.stack?.name ?? 'all'}` : 'loading'}</p>
    </>
  )
}

function open(stacks: Stack[], allStacks?: boolean) {
  vi.spyOn(api, 'get').mockImplementation((async (path: string) => {
    if (/^\/projects\/[^/]+\/stacks$/.test(path)) return stacks
    throw new Error(`unmocked read: ${path}`)
  }) as typeof api.get)
  render(
    <TestProviders client={createTestQueryClient()}>
      <Subject allStacks={allStacks} />
    </TestProviders>,
  )
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('SprintStackPicker', () => {
  it('picks a stack', async () => {
    const user = userEvent.setup()
    open(STACKS)
    await screen.findByText('on Web')

    await user.selectOptions(screen.getByRole('combobox', { name: 'Stack' }), 'App')

    expect(screen.getByText('on App')).toBeInTheDocument()
    expect(screen.getByTestId('Board.StackPicker')).toHaveValue('st2')
    expect(screen.queryByRole('option', { name: 'All stacks' })).not.toBeInTheDocument()
  })

  it('goes back to all stacks where the screen allows it', async () => {
    const user = userEvent.setup()
    open(STACKS, true)
    await screen.findByText('on all')
    const picker = screen.getByRole('combobox', { name: 'Stack' })
    await user.selectOptions(picker, 'App')

    await user.selectOptions(picker, 'All stacks')

    expect(screen.getByText('on all')).toBeInTheDocument()
  })

  it('is not drawn for a project with one stack', async () => {
    open([STACKS[0] as Stack])

    await screen.findByText('on Web')

    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })
})
