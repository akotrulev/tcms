import { describe, expect, it } from 'vitest'
import type { AiJob } from '../../api/types'
import { aPackEntry, aPackIssue, aPackQuestion, anAiJob } from '../../test/fixtures'
import {
  ENTRY_LIMIT,
  ENTRY_TEMPLATE,
  QUESTION_LIMIT,
  draftBlocker,
  draftInput,
  draftOf,
  entryMarks,
  openQuestions,
  packPath,
  partKey,
  partWriting,
  readPart,
  sheetState,
  splitByEvidence,
  type EntryDraft,
} from './packView'

/** Plan 044, S2 — what the pack view works out from the pack. */

const question = (n: number) => ({ id: n, question: `Q${n}?`, assume: `A${n}.` })

const draft = (change: Partial<EntryDraft> = {}): EntryDraft => ({ ...draftOf(aPackEntry()), ...change })

describe('a part and its address', () => {
  it.each([
    ['area=a-pay&part=2', { areaId: 'a-pay', part: 2 }],
    ['area=none&part=1', { areaId: null, part: 1 }],
    ['', { areaId: null, part: 1 }],
    ['area=&part=0', { areaId: null, part: 1 }],
    ['part=1.5', { areaId: null, part: 1 }],
    ['part=second', { areaId: null, part: 1 }],
  ])('reads “%s”', (search, address) => {
    expect(readPart(new URLSearchParams(search))).toEqual(address)
  })

  it('writes the address it reads, and names the part’s jobs', () => {
    expect(packPath('p1', 'rel1', { areaId: 'a-pay', part: 2 }))
      .toBe('/projects/p1/releases/rel1/pack?area=a-pay&part=2')
    expect(packPath('p1', 'rel1', { areaId: null, part: 1 }))
      .toBe('/projects/p1/releases/rel1/pack?area=none&part=1')
    expect(partKey({ areaId: null, part: 3 })).toBe('none:3')
  })
})

describe('whether the part is being written', () => {
  it.each([
    ['queued', [anAiJob({ state: 'QUEUED', waitingReason: null })], { state: 'writing' }],
    ['running beside a waiting one', [anAiJob(), anAiJob({ state: 'RUNNING' })], { state: 'writing' }],
    ['waiting', [anAiJob()], { state: 'waiting', reason: 'NO_SERVER_AGENT' }],
    ['finished', [anAiJob({ state: 'DONE', waitingReason: null })], null],
    ['never asked', [], null],
  ])('is read from a %s job', (_name, jobs, expected) => {
    expect(partWriting(jobs)).toEqual(expected)
  })
})

describe('the entries of a part', () => {
  const toRun = aPackIssue({ key: 'A-1', entry: aPackEntry() })
  const byEvidence = aPackIssue({
    key: 'A-2',
    entry: aPackEntry({
      evidenceOnly: true,
      questions: [aPackQuestion({ question: 'Which run?' }), aPackQuestion({ question: 'Which log?' })],
    }),
  })
  const unwritten = aPackIssue({ key: 'A-3' })

  it('lists evidence only apart, and an unwritten issue with those to run', () => {
    expect(splitByEvidence([toRun, byEvidence, unwritten])).toEqual({
      toRun: [toRun, unwritten],
      evidenceOnly: [byEvidence],
    })
  })

  it('gathers every open question with its issue, in order', () => {
    expect(openQuestions([toRun, byEvidence, unwritten]).map(({ id, issueKey }) => [id, issueKey]))
      .toEqual([['A-2:0', 'A-2'], ['A-2:1', 'A-2']])
  })

  it('marks what has happened since an entry was written', () => {
    expect(entryMarks(aPackEntry())).toEqual([])
    expect(entryMarks(aPackEntry({ changedSince: true, beforeFix: true, redraftRequested: true })))
      .toEqual(['changedSince', 'beforeFix', 'redraftRequested'])
  })
})

describe('an entry being edited', () => {
  it('starts from the five headings, with no version, when nothing is written', () => {
    expect(draftOf(null)).toMatchObject({ body: ENTRY_TEMPLATE, questions: [], lockVersion: null })
    expect(draftInput({ ...draftOf(null), body: 'Typed.' })).toEqual({
      body: 'Typed.',
      questions: [],
      evidenceOnly: false,
    })
  })

  it('sends the version shown and drops a row nothing was typed in', () => {
    const typed = draft({
      lockVersion: 0,
      evidenceOnly: true,
      questions: [question(1), { id: 2, question: ' ', assume: '' }],
    })

    expect(draftInput(typed)).toEqual({
      body: aPackEntry().body,
      questions: [{ question: 'Q1?', assume: 'A1.' }],
      evidenceOnly: true,
      lockVersion: 0,
    })
  })

  it.each([
    ['nothing written', { body: ' \n ' }, 'Write what to check.'],
    ['the headings alone', { body: ENTRY_TEMPLATE }, 'Fill in the headings.'],
    ['a text over the limit', { body: 'a'.repeat(ENTRY_LIMIT + 1) }, 'The text is over 20,000 characters.'],
    [
      'a question with no assumption',
      { questions: [{ id: 0, question: 'Why?', assume: '' }] },
      'Give each question its assumption.',
    ],
    [
      'an assumption over the limit',
      { questions: [{ id: 0, question: 'Why?', assume: 'a'.repeat(QUESTION_LIMIT + 1) }] },
      'A question or an assumption is over 500 characters.',
    ],
    [
      'eleven questions',
      { questions: Array.from({ length: 11 }, (_, n) => question(n)) },
      'An entry holds at most 10 questions.',
    ],
    ['a full entry', { questions: [question(1)] }, null],
  ])('answers why Save waits for %s', (_name, change, reason) => {
    expect(draftBlocker(draft(change))).toBe(reason)
  })
})

describe('sheetState', () => {
  const job = (state: AiJob['state'], id = 'aj1') => anAiJob({ id, state, waitingReason: null })

  it.each([
    ['a running job over a newer failure', [job('FAILED'), job('RUNNING', 'aj2')], { state: 'writing' }],
    ['the newest failure', [job('FAILED')], { state: 'failed', jobId: 'aj1' }],
    ['no entry and no job', [], { state: 'unwritten' }],
  ])('reads %s', (_, jobs, expected) => {
    expect(sheetState(jobs, 0, 2)).toEqual(expected)
  })
})
