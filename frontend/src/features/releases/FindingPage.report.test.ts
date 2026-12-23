import { describe, expect, it } from 'vitest'
import { ApiError, TimeoutError } from '../../api/client'
import { aFinding } from '../../test/fixtures'
import { queryOf, readFindingFilters } from './findingFilters'
import { changedParts, findingRefusal, isFindingChanged, reportOf, valuesOf } from './findingReport'

/** Plan 046 — the report as sent, what differs between two reads, and what a refusal says. */

const stackName = (id: string) => (id === 'st1' ? 'Backend' : 'Unknown stack')

describe('the report as sent', () => {
  it('trims every text and sends an empty one as absent', () => {
    const values = { ...valuesOf(aFinding()), title: '  Total is wrong  ', account: '   ', steps: ' 1. Go. ' }

    expect(reportOf(values, 'rt4')).toMatchObject({
      title: 'Total is wrong',
      account: null,
      steps: '1. Go.',
      testId: 'rt4',
      stillFails: false,
    })
    expect(reportOf(values, null)).not.toHaveProperty('draftIds')
  })

  it('names the drafts a save adds', () => {
    expect(reportOf(valuesOf(aFinding()), null, ['d1']).draftIds).toEqual(['d1'])
  })
})

describe('what somebody else changed', () => {
  it('names each part in the page’s words', () => {
    const before = aFinding({ stackId: 'st1', account: 'anna' })
    const after = aFinding({
      status: 'CLOSED',
      kind: 'QUESTION',
      severity: 'LOW',
      stillFails: true,
      stackId: null,
      account: null,
      actual: 'Nothing happens.',
    })

    expect(changedParts(before, after, stackName)).toEqual([
      { label: 'Status', theirs: 'Closed' },
      { label: 'Kind', theirs: 'Question' },
      { label: 'Severity', theirs: 'Low' },
      { label: 'What happened', theirs: 'Nothing happens.' },
      { label: 'Account', theirs: 'Cleared' },
      { label: 'The found-in bug still fails', theirs: 'Yes' },
      { label: 'Fix side', theirs: 'Not sure' },
    ])
  })

  it('names a fix side picked and a still-fails mark taken off', () => {
    const before = aFinding({ stillFails: true })
    const after = aFinding({ stackId: 'st1' })

    expect(changedParts(before, after, stackName)).toEqual([
      { label: 'The found-in bug still fails', theirs: 'No' },
      { label: 'Fix side', theirs: 'Backend' },
    ])
  })
})

describe('what a refusal says', () => {
  const refused = (status: number, problemType: string | null, correlationId: string | null = null) =>
    new ApiError(status, 'The report is missing: ACCOUNT.', null, correlationId, null, null, null, null, null, problemType)

  it('tells finding-changed from every other refusal', () => {
    expect(isFindingChanged(refused(409, 'finding-changed'))).toBe(true)
    expect(isFindingChanged(refused(422, 'finding-incomplete'))).toBe(false)
    expect(isFindingChanged(new TimeoutError(1))).toBe(false)
  })

  it('is the server’s own sentence, with its reference', () => {
    expect(findingRefusal(refused(422, 'finding-incomplete'))).toBe('The report is missing: ACCOUNT.')
    expect(findingRefusal(refused(422, null, 'c-9'))).toBe('The report is missing: ACCOUNT. Reference c-9.')
    expect(findingRefusal(null)).toBeNull()
  })
})

describe('the list’s query', () => {
  it('asks for the caller’s own findings by their id', () => {
    const filters = readFindingFilters(new URLSearchParams('owner=mine&page=2'))

    expect(queryOf(filters, 'rel1', 'u1')).toMatchObject({ ownerId: 'u1', page: 2 })
  })
})
