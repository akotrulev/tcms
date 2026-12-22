import { describe, expect, it } from 'vitest'
import type { IssueTestState } from '../../api/types'
import {
  aCarriedIssue,
  aReleaseArea,
  aReleaseContents,
  aReleaseIssue,
  aStatusRef,
  aTestVerdictSummary,
  aUserRef,
  anIssueType,
} from '../../test/fixtures'
import {
  areasTested,
  blockingKeys,
  byOwner,
  countStates,
  followUpOf,
  hasTesting,
  isMustTest,
  keysToCopy,
  leftOf,
} from './testingSummary'

/** Plan 043 D6 — the page's counting over what it was served. */

const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })

const issue = (n: number, testState: IssueTestState, overrides = {}) =>
  aReleaseIssue({ key: `STK-${n}`, testState, ...overrides })

const task = (mustTest: boolean) => ({
  key: 'STK-99',
  title: 'A task',
  type: anIssueType({ level: 'TASK' as const }),
  mustTest,
})

const EVERY_STATE = [
  issue(1, 'PASSED'),
  issue(2, 'FAILED'),
  issue(3, 'RETEST'),
  issue(4, 'NOT_TESTED'),
  issue(5, 'TO_TEST'),
  issue(10, 'PASSED'),
]

describe('counting', () => {
  it('counts each test state', () => {
    expect(countStates(EVERY_STATE)).toEqual({
      passed: 2,
      failed: 1,
      retest: 1,
      notTested: 1,
      toTest: 1,
    })
  })

  it('leaves what is neither passed nor failed, to re-test and not tested included', () => {
    expect(leftOf(countStates(EVERY_STATE))).toBe(3)
  })

  it('counts the areas that read Tested', () => {
    const releaseAreas = [
      aReleaseArea({ testState: 'TESTED' }),
      aReleaseArea({ testState: 'IN_TEST' }),
      aReleaseArea({ testState: 'TO_DO' }),
    ]

    expect(areasTested({ releaseAreas })).toEqual({ tested: 1, total: 3 })
  })
})

describe('must-test', () => {
  it.each([
    ['its own mark', true, [], true],
    ['a task’s', false, [task(true)], true],
    ['neither', false, [task(false)], false],
  ])('reads a story as must-test by %s', (_by, mustTest, tasks, expected) => {
    expect(isMustTest(aReleaseIssue({ mustTest, tasks }))).toBe(expected)
  })

  it('names those that have not passed, in number order', () => {
    const issues = [
      issue(10, 'FAILED', { mustTest: true }),
      issue(9, 'TO_TEST', { tasks: [task(true)] }),
      issue(2, 'PASSED', { mustTest: true }),
      issue(3, 'TO_TEST'),
    ]

    expect(blockingKeys(issues)).toEqual(['STK-9', 'STK-10'])
  })
})

describe('the copied keys', () => {
  const contents = aReleaseContents({
    issues: EVERY_STATE,
    carried: [aCarriedIssue({ key: 'STK-7' })],
  })

  it('gives the passed ones in number order', () => {
    expect(keysToCopy(contents, 'passed')).toEqual(['STK-1', 'STK-10'])
  })

  it('gives the failed, ready-to-re-test and carried-over ones', () => {
    expect(keysToCopy(contents, 'failed')).toEqual(['STK-2', 'STK-3', 'STK-7'])
  })
})

describe('whether a release has testing to show', () => {
  const imported = {
    status: 'CLOSED' as const,
    productionAt: null,
    issues: [aReleaseIssue()],
    carried: [],
  }

  it('says no for one closed by import', () => {
    expect(hasTesting(imported)).toBe(false)
  })

  it.each([
    ['it is cut', { status: 'CUT' as const }],
    ['it was in production', { productionAt: '2026-12-22T09:00:00Z' }],
    ['issues were carried over', { carried: [aCarriedIssue()] }],
    ['a verdict was recorded', { issues: [aReleaseIssue({ verdict: aTestVerdictSummary() })] }],
  ])('says yes when %s', (_when, change) => {
    expect(hasTesting({ ...imported, ...change })).toBe(true)
  })
})

describe('byOwner', () => {
  const contents = aReleaseContents({
    areas: [
      { id: 'a-pay', name: 'Payments' },
      { id: 'a-acc', name: 'Accounts' },
    ],
    releaseAreas: [
      aReleaseArea({ areaId: null, testState: 'TO_DO' }),
      aReleaseArea({ areaId: 'a-pay', part: 1, owner: NORA, testState: 'TESTED' }),
      aReleaseArea({ areaId: 'a-pay', part: 2, owner: MILO, testState: 'IN_TEST' }),
      aReleaseArea({ areaId: 'a-acc', owner: NORA, testState: 'TO_DO' }),
    ],
    issues: [
      issue(1, 'PASSED', { areaId: 'a-pay', part: 1 }),
      issue(2, 'FAILED', { areaId: 'a-pay', part: 2 }),
      issue(3, 'TO_TEST', { areaId: 'a-acc' }),
      issue(4, 'PASSED', { areaId: 'a-retired' }),
    ],
  })

  it('lists each owner by name with their areas, and the unowned ones last', () => {
    const rows = byOwner(contents).map((owner) => ({
      name: owner.name,
      areas: owner.areas.map((area) => `${area.name}: ${area.testState}`),
    }))

    expect(rows).toEqual([
      { name: 'Milo', areas: ['Payments, part 2: IN_TEST'] },
      { name: 'Nora', areas: ['Payments, part 1: TESTED', 'Accounts: TO_DO'] },
      { name: 'Nobody', areas: ['No area: TO_DO'] },
    ])
  })

  it('counts each owner’s issues, a retired area’s under No area', () => {
    const counts = byOwner(contents).map(({ counts }) => [
      counts.passed,
      counts.failed,
      leftOf(counts),
    ])

    expect(counts).toEqual([
      [0, 1, 0],
      [1, 0, 1],
      [1, 0, 0],
    ])
  })
})

describe('followUpOf', () => {
  const done = aStatusRef({ kind: 'DONE' })
  const working = aStatusRef({ kind: 'IN_PROGRESS' })

  it.each([
    ['RETEST', null, done, 'Fix merged, ready to re-test'],
    ['FAILED', 'NEEDS_SECOND_PERSON', working, 'Fix merged, waiting for a second person'],
    ['FAILED', 'MOVE_NOT_ALLOWED', working, 'Fix merged, needs a move'],
    ['FAILED', null, done, 'Still marked done'],
    ['FAILED', null, working, null],
    ['PASSED', 'NEEDS_SECOND_PERSON', done, null],
  ] as const)('says for %s with merge wait %s: %#', (testState, mergeWaiting, status, said) => {
    expect(followUpOf({ testState, mergeWaiting, status })).toBe(said)
  })
})
