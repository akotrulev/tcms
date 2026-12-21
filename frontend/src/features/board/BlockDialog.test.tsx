import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { anIssue } from '../../test/fixtures'
import { createTestQueryClient } from '../../test/queryClient'
import { drivingAFailedWrite } from '../../test/renderFailures'
import { TestProviders } from '../../test/TestProviders'
import { BLOCK_REASON_LIMIT, BlockDialog } from './BlockDialog'

/**
 * S4 — the block dialog (037, TP-121). The reason is required and held to 500 characters, **Block**
 * calls `POST /issues/{key}/block` and nothing else (no comment, no transition), and a refusal is
 * shown in the dialog.
 */

function renderDialog(onClose = vi.fn(), currentReason?: string) {
  render(
    <TestProviders client={createTestQueryClient()}>
      <BlockDialog issueKey="PRJ-7" currentReason={currentReason} onClose={onClose} />
    </TestProviders>,
  )
  return { onClose }
}

beforeEach(() => {
  vi.restoreAllMocks()
})

describe('the block dialog', () => {
  it('will not send an empty reason, and says why', async () => {
    const post = vi.spyOn(api, 'post')
    const user = userEvent.setup()
    renderDialog()

    const confirm = await screen.findByTestId('BlockDialog.ConfirmButton')
    expect(confirm).toBeDisabled()
    expect(screen.getByTestId('BlockDialog.Hint')).toHaveTextContent('says what it is waiting on')

    await user.type(screen.getByTestId('BlockDialog.ReasonInput'), '   ')
    expect(confirm).toBeDisabled()
    expect(post).not.toHaveBeenCalled()
  })

  it('will not send a reason over 500 characters, and says the limit', async () => {
    const post = vi.spyOn(api, 'post')
    const user = userEvent.setup()
    renderDialog()

    await user.click(await screen.findByTestId('BlockDialog.ReasonInput'))
    await user.paste('x'.repeat(BLOCK_REASON_LIMIT + 1))

    expect(screen.getByTestId('BlockDialog.ConfirmButton')).toBeDisabled()
    expect(screen.getByTestId('BlockDialog.Hint')).toHaveTextContent('held to 500 characters')
    expect(screen.getByTestId('BlockDialog.ReasonInput')).toHaveAttribute('aria-invalid', 'true')
    expect(post).not.toHaveBeenCalled()
  })

  it('sends exactly 500 characters to the block endpoint and closes, with no other write', async () => {
    const post = vi.spyOn(api, 'post').mockResolvedValue(anIssue({ key: 'PRJ-7' }) as never)
    const user = userEvent.setup()
    const { onClose } = renderDialog()
    const reason = 'x'.repeat(BLOCK_REASON_LIMIT)

    await user.click(await screen.findByTestId('BlockDialog.ReasonInput'))
    await user.paste(reason)
    await user.click(screen.getByTestId('BlockDialog.ConfirmButton'))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(post).toHaveBeenCalledTimes(1)
    expect(post).toHaveBeenCalledWith('/issues/PRJ-7/block', { reason }, expect.anything())
  })

  it('starts from the reason already on the issue, so a replacement edits it', async () => {
    renderDialog(vi.fn(), 'Waiting on keys')

    expect(await screen.findByTestId('BlockDialog.ReasonInput')).toHaveValue('Waiting on keys')
    expect(screen.getByTestId('BlockDialog.ConfirmButton')).toBeEnabled()
  })

  it('shows the server’s refusal in the dialog and stays open', async () => {
    // The refused write is the subject.
    drivingAFailedWrite()
    vi.spyOn(api, 'post').mockRejectedValue(
      new ApiError(422, 'PRJ-7 is done. Finished work is not blocked.', null, null, null, 'Issue is done'),
    )
    const user = userEvent.setup()
    const { onClose } = renderDialog()

    await user.type(await screen.findByTestId('BlockDialog.ReasonInput'), 'Waiting')
    await user.click(screen.getByTestId('BlockDialog.ConfirmButton'))

    expect(await screen.findByTestId('BlockDialog.Refused')).toBeInTheDocument()
    expect(onClose).not.toHaveBeenCalled()
  })

  it('closes on Cancel without sending anything', async () => {
    const post = vi.spyOn(api, 'post')
    const user = userEvent.setup()
    const { onClose } = renderDialog()

    await user.click(await screen.findByTestId('BlockDialog.CancelButton'))

    expect(onClose).toHaveBeenCalled()
    expect(post).not.toHaveBeenCalled()
  })
})
