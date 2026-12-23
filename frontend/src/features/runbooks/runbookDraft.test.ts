import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/client'
import { aCarriedCheck, aRunbookTest } from '../../test/fixtures'
import {
  draftOfTest,
  inputOfDraft,
  inputOfTest,
  isChangedSince,
  testBlocker,
  withWholeIssue,
} from './runbookDraft'

describe('a runbook test as it is sent', () => {
  it('sends a new test without `replaces`, its case keys split apart', () => {
    const input = inputOfDraft({ ...draftOfTest(undefined), title: ' Refund ', caseKeys: 'TC-1, TC-2  TC-3,' })

    expect(input).toEqual({
      title: 'Refund',
      body: '',
      carries: [],
      caseKeys: ['TC-1', 'TC-2', 'TC-3'],
      stackId: null,
      everyRun: false,
      retired: false,
    })
  })

  it('sends every member of a test it changes one of', () => {
    const test = aRunbookTest({ caseKeys: ['TC-9'], stackId: 'st1', everyRun: true })

    expect(inputOfTest(test, { retired: true })).toEqual({
      title: test.title,
      body: test.body,
      carries: [aCarriedCheck()],
      caseKeys: ['TC-9'],
      stackId: 'st1',
      everyRun: true,
      retired: true,
      replaces: test.revisionId,
    })
  })

  it.each([
    [{ title: '  ' }, 'Give the test a title.'],
    [{ title: 'x'.repeat(201) }, 'The title is over 200 characters.'],
    [{ body: 'x'.repeat(10_001) }, 'The text is over 10,000 characters.'],
    [
      { carries: Array.from({ length: 51 }, (_, n) => ({ issueKey: `A-${n}` })) },
      'A test carries at most 50 checks.',
    ],
    [{}, null],
  ])('holds Save for %#', (change, why) => {
    expect(testBlocker({ ...draftOfTest(aRunbookTest()), ...change })).toBe(why)
  })

  it.each(['', '  ', 'acme-1'])('adds no issue for “%s” when it is already carried whole', (typed) => {
    const carries = [{ issueKey: 'ACME-1', checkId: null }]

    expect(withWholeIssue(carries, typed)).toBe(carries)
  })

  it('adds an issue as a whole beside one of its lines', () => {
    expect(withWholeIssue([{ issueKey: 'ACME-1', checkId: 'abc' }], 'acme-1')).toHaveLength(2)
  })

  it.each([
    [new ApiError(409, 'x', null, null, null, null, null, null, null, 'runbook-changed'), true],
    [new ApiError(409, 'x'), false],
    [new Error('x'), false],
  ])('reads %s as changed since: %s', (error, changed) => {
    expect(isChangedSince(error)).toBe(changed)
  })
})
