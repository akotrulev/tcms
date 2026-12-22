import { describe, expect, it } from 'vitest'
import type { IssueTestState, NeedLink, NeedStage, ReleaseContents } from '../../api/types'
import {
  aNeedLink,
  aReleaseContents,
  aReleaseIssue,
  aSmokeTest,
  anIssueType,
} from '../../test/fixtures'
import {
  movesAtClose,
  releasesToOffer,
  stepBlockers,
  stepInput,
  unmetAtStep,
  unpassedIssues,
  type ReleaseStep,
} from './releaseSteps'

/** Plan 043 §2: blockers, the unpassed list, needs and what is sent. */

const AT = '2026-12-22T09:00:00Z'
const cut = (overrides: Partial<ReleaseContents> = {}) =>
  aReleaseContents({ status: 'CUT', productionAt: AT, smokeTest: aSmokeTest(), ...overrides })
const issue = (
  key: string,
  testState: IssueTestState = 'PASSED',
  overrides: Parameters<typeof aReleaseIssue>[0] = {},
) => aReleaseIssue({ key, testState, ...overrides })
const need = (key: string, stage: NeedStage, overrides: Partial<NeedLink> = {}) =>
  aNeedLink({
    key,
    stage,
    releaseId: 'other',
    stack: { id: 'st2', name: 'Backend' },
    version: '2.5.0',
    ...overrides,
  })
const task = (key: string, needs: NeedLink[] = [], mustTest = false) => ({
  key,
  title: key,
  type: anIssueType({ level: 'TASK' }),
  needs,
  mustTest,
})

describe('what stops a step', () => {
  const kinds = (step: ReleaseStep, contents: ReleaseContents) =>
    stepBlockers(step, contents).map((blocker) => blocker.kind)

  it.each<[string, Partial<ReleaseContents>, string[]]>([
    ['nothing', {}, []],
    ['a release already closed', { status: 'CLOSED' }, ['not-cut']],
    ['no production mark', { productionAt: null }, ['not-in-production']],
    ['no smoke test', { smokeTest: null }, ['smoke-missing']],
    ['a failed smoke test', { smokeTest: aSmokeTest({ result: 'FAIL' }) }, ['smoke-failed']],
    [
      'no smoke test and a must-test issue',
      { smokeTest: null, issues: [issue('A-1', 'TO_TEST', { mustTest: true })] },
      ['smoke-missing', 'must-test'],
    ],
  ])('closing: %s', (_, overrides, expected) => {
    expect(kinds('close', cut(overrides))).toEqual(expected)
  })

  it('names the must-test issues that have not passed, a story by its task’s mark', () => {
    const issues = [
      issue('A-10', 'FAILED', { mustTest: true }),
      issue('A-2', 'NOT_TESTED', { tasks: [task('A-3', [], true)] }),
      issue('A-4', 'PASSED', { mustTest: true }),
    ]

    expect(stepBlockers('close', cut({ issues }))).toEqual([
      { kind: 'must-test', keys: ['A-2', 'A-10'] },
    ])
  })

  it.each<[string, Partial<ReleaseContents>, string[]]>([
    ['a failed must-test issue, which only warns', { productionAt: null, issues: [issue('A-1', 'FAILED', { mustTest: true })] }, []],
    ['a release marked already', {}, ['already-in-production']],
    ['a release not cut', { status: 'OPEN', productionAt: null }, ['not-cut']],
  ])('marking in production: %s', (_, overrides, expected) => {
    expect(kinds('production', cut(overrides))).toEqual(expected)
  })
})

describe('what has not passed', () => {
  it('lists every state but Passed, in number order', () => {
    const issues = [issue('A-10', 'TO_TEST'), issue('A-9', 'RETEST'), issue('A-1'), issue('A-2', 'NOT_TESTED')]

    expect(unpassedIssues({ issues }).map((each) => each.key)).toEqual(['A-2', 'A-9', 'A-10'])
  })

  it.each<[IssueTestState, boolean]>([
    ['FAILED', true],
    ['RETEST', true],
    ['TO_TEST', false],
    ['NOT_TESTED', false],
  ])('moves a %s issue at the close: %s', (testState, moves) => {
    expect(movesAtClose({ testState })).toBe(moves)
  })
})

describe('unmet needs at a step', () => {
  const pairs = (step: ReleaseStep, releases: ReleaseContents[]) =>
    unmetAtStep(step, releases).map(({ pair }) => `${pair.key}>${pair.needsKey}`)
  const needing = (needed: NeedLink) => cut({ issues: [issue('W-1', 'PASSED', { needs: [needed] })] })

  it.each<[ReleaseStep, NeedStage, boolean]>([
    ['production', 'NOT_IN_RELEASE', true],
    ['production', 'OPEN', true],
    ['production', 'CUT', true],
    ['production', 'PRODUCTION', false],
    ['production', 'CLOSED', false],
    ['close', 'CUT', true],
    ['close', 'PRODUCTION', true],
    ['close', 'CLOSED', false],
  ])('at %s, a need of an issue %s is unmet: %s', (step, stage, unmet) => {
    expect(pairs(step, [needing(need('API-1', stage))])).toEqual(unmet ? ['W-1>API-1'] : [])
  })

  it('counts a failed needed issue however far it has got, taking the step or not', () => {
    const failed = need('API-1', 'CLOSED', { failed: true })
    const other = cut({ releaseId: 'other', issues: [issue('API-1', 'FAILED')] })

    expect(pairs('close', [needing(failed), other])).toEqual(['W-1>API-1'])
  })

  it('is met by a needed issue in a release taking the step, a task of it included', () => {
    const other = cut({ releaseId: 'other', issues: [issue('API-1', 'PASSED', { tasks: [task('API-2')] })] })
    const story = issue('W-1', 'PASSED', {
      needs: [need('API-1', 'PRODUCTION')],
      tasks: [task('W-2', [need('API-2', 'CUT')])],
    })

    expect(pairs('close', [cut({ issues: [story] }), other])).toEqual([])
    expect(pairs('close', [cut({ issues: [story] })])).toEqual(['W-1>API-1', 'W-2>API-2'])
  })

  it('offers the needed issue’s release at the stage the step starts from, once', () => {
    const offered = (step: ReleaseStep, needs: NeedLink[], chosen: string[] = []) =>
      releasesToOffer(
        step,
        unmetAtStep(step, [cut({ issues: [issue('W-1', 'PASSED', { needs })] })]),
        new Set(chosen),
      )

    const both = [need('API-1', 'PRODUCTION'), need('API-2', 'PRODUCTION')]
    expect(offered('close', both)).toEqual([{ releaseId: 'other', name: 'Backend 2.5.0' }])
    expect(offered('close', both, ['other'])).toEqual([])
    expect(offered('close', [need('API-1', 'CUT')])).toEqual([])
    expect(offered('production', [need('API-1', 'CUT')])).toHaveLength(1)
    expect(offered('close', [need('API-1', 'PRODUCTION', { failed: true })])).toEqual([])
    expect(offered('close', [need('API-1', 'NOT_IN_RELEASE', { releaseId: null })])).toEqual([])
  })
})

describe('what is sent', () => {
  it('names each release’s unpassed keys and the pairs shown', () => {
    const first = cut({ issues: [issue('A-1', 'TO_TEST'), issue('A-2')] })
    const second = cut({ releaseId: 'other', issues: [issue('B-1', 'FAILED')] })
    const unmet = [{ pair: { key: 'A-1', needsKey: 'B-9' }, need: need('B-9', 'OPEN') }]

    expect(stepInput([first, second], unmet)).toEqual({
      unpassedKeys: ['A-1'],
      acknowledgedNeeds: [{ key: 'A-1', needsKey: 'B-9' }],
      also: [{ releaseId: 'other', unpassedKeys: ['B-1'] }],
    })
  })

  it('leaves `also` out for one release', () => {
    expect(stepInput([cut()], [])).toEqual({ unpassedKeys: [], acknowledgedNeeds: [] })
  })
})
