import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { aPackEntry, aPackQuestion, aUserRef } from '../../test/fixtures'
import { PackEntryEditor } from './PackEntryEditor'
import { draftOf, type EntryDraft } from './packView'

/** Plan 044, S2 — one entry being edited. The view holds the draft; this draws and reports it. */

const QUESTION = aPackQuestion({ question: 'Are refunds rounded?', assume: 'To the cent.' })
const DRAFT = draftOf(aPackEntry({ body: 'The total is right.', questions: [QUESTION] }))

function open(draft: EntryDraft = DRAFT, saving = false) {
  const handlers = { onChange: vi.fn(), onSave: vi.fn(), onCancel: vi.fn() }
  render(<PackEntryEditor issueKey="PAY-1" draft={draft} saving={saving} {...handlers} />)
  return { ...handlers, user: userEvent.setup() }
}

const save = () => screen.getByRole('button', { name: 'Save' })

describe('PackEntryEditor', () => {
  it('holds the text and each question with its assumption', () => {
    open()

    expect(screen.getByRole('textbox', { name: 'What to check: PAY-1' })).toHaveValue('The total is right.')
    expect(screen.getByRole('textbox', { name: 'Question 1' })).toHaveValue('Are refunds rounded?')
    expect(screen.getByRole('textbox', { name: 'Assumption 1' })).toHaveValue('To the cent.')
  })

  it('reports what is typed in the text, a question and its assumption', async () => {
    const { user, onChange } = open()

    await user.type(screen.getByRole('textbox', { name: 'What to check: PAY-1' }), '!')
    await user.type(screen.getByRole('textbox', { name: 'Question 1' }), '?')
    await user.type(screen.getByRole('textbox', { name: 'Assumption 1' }), '!')

    expect(onChange.mock.calls[0][0].body).toBe('The total is right.!')
    expect(onChange.mock.calls[1][0].questions[0].question).toBe('Are refunds rounded??')
    expect(onChange.mock.calls[2][0].questions[0].assume).toBe('To the cent.!')
  })

  it('adds a row with an identity of its own, and removes one', async () => {
    const { user, onChange } = open()

    await user.click(screen.getByRole('button', { name: 'Add a question' }))
    await user.click(screen.getByRole('button', { name: 'Remove question 1' }))

    expect(onChange.mock.calls[0][0].questions.map((row: { id: number }) => row.id)).toEqual([0, 1])
    expect(onChange.mock.calls[1][0].questions).toEqual([])
  })

  it('saves and cancels', async () => {
    const { user, onSave, onCancel } = open()

    await user.click(save())
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onSave).toHaveBeenCalledOnce()
    expect(onCancel).toHaveBeenCalledOnce()
  })

  it('says why Save waits', () => {
    open({ ...DRAFT, body: '' })

    expect(save()).toBeDisabled()
    expect(screen.getByText('Write what to check.')).toBeInTheDocument()
  })

  it('takes no more typing while the save is in flight', () => {
    open(DRAFT, true)

    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
    expect(screen.getByRole('textbox', { name: 'What to check: PAY-1' })).toHaveAttribute('readonly')
  })

  it('shows a refusal beside what was typed', () => {
    open({ ...DRAFT, refusal: 'The release is closed.' })

    expect(screen.getByRole('alert')).toHaveTextContent('The release is closed.')
  })

  it('shows what somebody else saved, their questions and how their mark differs', () => {
    open({
      ...DRAFT,
      theirs: aPackEntry({
        body: 'Milo’s text.',
        editedBy: aUserRef({ displayName: 'Milo' }),
        questions: [QUESTION],
        evidenceOnly: true,
      }),
    })

    const theirs = screen.getByRole('alert')
    expect(theirs).toHaveTextContent('Milo saved this entry while you were here.')
    expect(theirs).toHaveTextContent('Milo’s text.')
    expect(theirs).toHaveTextContent('Are refunds rounded? Assume: To the cent.')
    expect(theirs).toHaveTextContent('Theirs is marked evidence only.')
  })

  it('names the writer of a token’s save, and says their mark is off where this one is on', () => {
    open({
      ...DRAFT,
      evidenceOnly: true,
      theirs: aPackEntry({ writtenBy: aUserRef({ displayName: 'Agent' }) }),
    })

    expect(screen.getByRole('alert')).toHaveTextContent('Agent saved this entry')
    expect(screen.getByRole('alert')).toHaveTextContent('Theirs is not marked evidence only.')
  })
})
