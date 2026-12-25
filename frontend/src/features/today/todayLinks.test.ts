/**
 * Plan 051 FE1: what each Today item says and where it goes. The eighteen kinds shared with `needs-you`
 * keep the sentences and addresses Home gave them (the table moved here from ~~`HomePage.test.tsx`~~).
 */
import { describe, expect, it } from 'vitest'
import type { TodayItem, TodayKind } from '../../api/types'
import { aTodayItem } from '../../test/fixtures'
import {
  releaseLine,
  storyHref,
  testingSummary,
  todayActionLabel,
  todayHref,
  todaySentence,
  whyNext,
  withKeys,
} from './todayLinks'

const item = (kind: TodayKind, overrides: Partial<TodayItem> = {}) =>
  aTodayItem({
    kind,
    projectId: 'p1',
    releaseId: 'rel1',
    issueKey: 'PRJ-7',
    runId: 'rr1',
    findingId: 'f1',
    ...overrides,
  })

const RELEASE = '/projects/p1/releases/rel1'
const DRAWER = '/projects/p1/board?issue=PRJ-7'

describe('todayLinks', () => {
  it.each<[TodayKind, string, string, string]>([
    ['VERDICT_FAILED', 'Testing failed', 'Open', '/issues/PRJ-7'],
    ['RETEST', 'Ready to test again', 'Retest', RELEASE],
    ['RUN_CHECK', 'A run result waits for a check', 'Check', `${RELEASE}/runs/rr1`],
    ['RUN_ASSUMPTION', 'A run’s assumption waits to be confirmed', 'Confirm', `${RELEASE}/runs/rr1`],
    ['FINDING', 'A bug finding is open', 'Open', `${RELEASE}/findings/f1`],
    ['FINDING_QUESTION', 'A question finding is open', 'Answer', `${RELEASE}/findings/f1`],
    ['AREA_UNOWNED', 'A part of a release has no tester', 'Assign', RELEASE],
    ['CLOSE_BLOCKED', 'A release in production cannot close yet', 'Open', RELEASE],
    ['ISSUE_BLOCKED', 'An issue is blocked', 'Open', '/issues/PRJ-7'],
    ['MERGE_WAITING', 'A merged issue could not enter a release', 'Open', '/issues/PRJ-7'],
    ['AREA_PROPOSED', 'AI proposed a new area', 'Review', '/projects/p1/settings/classification'],
    ['REFINEMENT_ITEMS', 'Proposed criteria and tasks wait for a decision', 'Review', '/issues/PRJ-7'],
    ['REFINEMENT_QUESTION', 'Questions about an issue have no answer', 'Answer', '/issues/PRJ-7'],
    ['CASE_REVIEW', 'Proposed test cases for an issue wait for review', 'Review', '/issues/PRJ-7'],
    ['CASE_PROPOSAL', 'Test case proposals wait for review', 'Review', '/projects/p1/generated-cases'],
    ['REVIEW_REQUESTED', 'A review is waiting', 'Review', '/my-work'],
    ['AI_WAITING', 'AI work is waiting', 'Open', '/projects/p1/ai'],
    ['AI_FAILED', 'AI work failed', 'Open', '/projects/p1/ai'],
    ['CASES_TO_RUN', 'Ready to test', 'Start testing', DRAWER],
    ['CASES_FAILED', 'Failed in testing', 'See what failed', DRAWER],
  ])('says %s in plain words, with its action and address', (kind, sentence, action, href) => {
    expect(todaySentence(item(kind))).toBe(sentence)
    expect(todayActionLabel(item(kind))).toBe(action)
    expect(todayHref(item(kind))).toBe(href)
  })

  it('says why AI work waits, and how many jobs', () => {
    const waiting = item('AI_WAITING', { waitingReason: 'BUDGET_SPENT', count: 3 })

    expect(todaySentence(waiting)).toBe('AI work waits: this month’s budget is spent (3)')
  })

  it('leaves the count of cases to the testing line', () => {
    expect(todaySentence(item('CASES_TO_RUN', { count: 3 }))).toBe('Ready to test')
  })

  it('offers to continue where a run is unfinished', () => {
    expect(todayActionLabel(item('CASES_TO_RUN', { testRunId: 'tr1' }))).toBe('Continue testing')
  })

  it('opens the Board itself where a testing item names no story', () => {
    expect(todayHref(item('CASES_FAILED', { issueKey: null }))).toBe('/projects/p1/board')
  })

  it.each<[TodayKind, string | null, string | null]>([
    ['CASES_TO_RUN', 'PRJ-7', DRAWER],
    ['CASES_FAILED', 'PRJ-7', '/issues/PRJ-7'],
    ['RETEST', 'PRJ-7', '/issues/PRJ-7'],
    ['RETEST', null, null],
  ])('finds the story behind %s of %s', (kind, issueKey, href) => {
    expect(storyHref(item(kind, { issueKey }))).toBe(href)
  })

  it.each<[TodayKind, Partial<TodayItem>, string | null]>([
    ['CASES_TO_RUN', { casesToRun: 3, estimatedSec: 1500 }, '3 cases to run, about 25 min'],
    ['CASES_TO_RUN', { casesToRun: 1, estimatedSec: 20 }, '1 case to run, about 1 min'],
    ['CASES_TO_RUN', { casesToRun: 2, estimatedSec: null }, '2 cases to run'],
    ['CASES_TO_RUN', { casesToRun: null, count: 4 }, '4 cases to run'],
    ['CASES_FAILED', { count: 2 }, '2 cases failed'],
    ['AI_WAITING', { count: 3 }, null],
    ['RETEST', { count: 1 }, null],
  ])('sums up the testing of %s with %o', (kind, overrides, summary) => {
    expect(testingSummary(item(kind, overrides))).toBe(summary)
  })

  it.each<[Partial<TodayItem>, string | null]>([
    [{ stackName: 'Web', releaseVersion: '2.4', targetDate: '2027-01-29' }, 'Web 2.4, target 2027-01-29'],
    [{ stackName: 'Web', releaseVersion: '2.4', targetDate: null }, 'Web 2.4, no target date'],
    [{ releaseVersion: null }, null],
  ])('names the release of %o', (overrides, line) => {
    expect(releaseLine(item('RETEST', overrides))).toBe(line)
  })

  it.each<[Partial<TodayItem>, string]>([
    [{ tier: 1 }, 'Somebody is waiting on you'],
    [{ tier: 2 }, 'Your own work is stuck'],
    [{ tier: 3 }, 'Work for you to pick up'],
    [{ tier: 9 }, 'It waits on you'],
    [{ tier: 1, owner: 'ANYONE' }, 'Nothing waits on you, so this one is open to anyone'],
  ])('says why %o is next', (overrides, reason) => {
    expect(whyNext(item('RETEST', overrides))).toBe(reason)
  })

  it('keys twins apart', () => {
    const [first, second] = withKeys([item('RETEST'), item('RETEST')])

    expect(first.key).not.toBe(second.key)
  })
})
