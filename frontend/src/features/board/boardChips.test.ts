/** Plan 051: the Board's chips and their counts, as functions. */
import { describe, expect, it } from 'vitest'
import { aBoardIssueCard, aBoardLane, aProofCase, aProofIssue, aUserRef } from '../../test/fixtures'
import { asBoardChip, cardsOf, chipCounts, isReadyToTest, matchesChip, stackOf } from './boardChips'

const toRun = [aProofCase({ outcome: 'NOT_RUN' })]
const passed = [aProofCase({ outcome: 'PASSED' })]

const ISSUES = [
  aProofIssue({ key: 'A-1', proof: 'TO_TEST', releaseState: 'IN', cases: toRun }),
  aProofIssue({ key: 'A-2', proof: 'FAILING', releaseState: 'IN', cases: [aProofCase({ outcome: 'FAILED' })] }),
  aProofIssue({ key: 'A-3', proof: 'NO_CASES' }),
]

const facts = { userId: 'u1', proofOf: (key: string) => ISSUES.find((issue) => issue.key === key) }

describe('isReadyToTest', () => {
  it.each([
    ['a built story with a case to run', 'TO_TEST', 'IN', toRun, true],
    ['a story not built yet', 'TO_TEST', 'TARGETING', toRun, false],
    ['a story whose cases all passed', 'TO_TEST', 'IN', passed, false],
    ['a failing story', 'FAILING', 'IN', toRun, false],
  ] as const)('answers for %s', (_, proof, releaseState, cases, ready) => {
    expect(isReadyToTest(aProofIssue({ proof, releaseState, cases: [...cases] }))).toBe(ready)
  })
})

describe('the chips', () => {
  const cards = [
    aBoardIssueCard({ key: 'A-1', assignee: aUserRef({ id: 'u1' }) }),
    aBoardIssueCard({ key: 'A-2', blocked: { reason: 'Waiting', since: '2026-12-20T09:00:00Z', by: null } }),
    aBoardIssueCard({ key: 'A-3' }),
    aBoardIssueCard({ key: 'A-4' }),
  ]

  it('counts each chip over the cards', () => {
    expect(chipCounts(cards, facts)).toEqual({
      mine: 1,
      'to-test': 1,
      failing: 1,
      blocked: 1,
      'no-case': 1,
    })
  })

  it('matches no card as mine without a signed-in user', () => {
    expect(matchesChip('mine', aBoardIssueCard(), { ...facts, userId: undefined })).toBe(false)
  })

  it.each([
    ['failing', 'failing'],
    ['no-case', 'no-case'],
    ['everything', undefined],
    [null, undefined],
  ])('reads %s from the address as %s', (value, chip) => {
    expect(asBoardChip(value)).toBe(chip)
  })
})

describe('the cards of a board', () => {
  const story = aBoardIssueCard({ key: 'A-1', stack: { id: 'st1', name: 'Web' } })
  const task = aBoardIssueCard({ key: 'A-2', typeLevel: 'TASK', parentKey: 'A-1' })

  it('holds a card filed in two lanes once', () => {
    const lanes = [aBoardLane({ cards: [story, task] }), aBoardLane({ key: 'x', cards: [story] })]

    expect([...cardsOf(lanes).keys()]).toEqual(['A-1', 'A-2'])
  })

  it.each([
    ['its own stack', story, 'st1'],
    ['its story’s stack, for a sub-task with none', task, 'st1'],
    ['none, for a story with none', aBoardIssueCard({ parentKey: 'A-1' }), undefined],
    ['none, for a sub-task whose story is not on the board', { ...task, parentKey: 'B-9' }, undefined],
  ])('gives a card %s', (_, card, stack) => {
    expect(stackOf(card, cardsOf([aBoardLane({ cards: [story] })]))).toBe(stack)
  })
})
