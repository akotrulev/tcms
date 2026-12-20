import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { anAttachment } from '../test/fixtures'
import { createTestQueryClient } from '../test/queryClient'
import { TestProviders } from '../test/TestProviders'
import { FileList } from './FileList'

const older = anAttachment({ id: 'at2', filename: 'b.zip', contentType: 'application/zip', uploadedAt: '2026-01-01T00:00:00Z' })
const newer = anAttachment({ id: 'at1', filename: 'a.zip', contentType: 'application/zip', uploadedAt: '2026-02-01T00:00:00Z' })
const tied = anAttachment({ id: 'at3', filename: 'c.zip', contentType: 'application/zip', uploadedAt: '2026-02-01T00:00:00Z' })

function show(text: string, attachments = [tied, newer, older]) {
  return render(
    <TestProviders client={createTestQueryClient()}>
      <FileList attachments={attachments} text={text} testId="Issue.Files" />
    </TestProviders>,
  )
}

describe('FileList (035 AC8)', () => {
  it('lists the files the text does not name, oldest first', () => {
    show('nothing named')

    expect(screen.getByRole('region', { name: 'Files' })).toBeInTheDocument()
    expect(screen.getAllByTestId('Issue.Files.Item').map((row) => row.textContent)).toEqual([
      expect.stringContaining('b.zip'),
      expect.stringContaining('a.zip'),
      expect.stringContaining('c.zip'),
    ])
  })

  it('leaves out a file the text shows', () => {
    show('see ![b](attachment:at2)')

    expect(screen.queryByRole('button', { name: 'Download b.zip' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Download a.zip' })).toBeInTheDocument()
  })

  it('is not there when there is nothing to list', () => {
    show('![b](attachment:at2)', [older])

    expect(screen.queryByTestId('Issue.Files')).toBeNull()
  })
})
