import { describe, expect, it } from 'vitest'
import type { MergeWaitingReason, NeedLink, NeedStage, ReleaseIssue } from '../../api/types'
import {
  aCutPreview,
  anIssueNeed,
  anIssueType,
  aNeedLink,
  aReleaseContents,
  aReleaseIssue,
  aStatusRef,
} from '../../test/fixtures'
import { cutNeeds, releaseName, type CutSelection } from './cutNeeds'

/** Plan 042 §2's unmet table: WEB-12 (Frontend) needs API-7 (Backend), each in its open release. */

const at = (
  key: string,
  releaseId: string,
  stack: string,
  overrides: Partial<NeedLink> = {},
): NeedLink =>
  aNeedLink({
    key,
    releaseId,
    version: '1.0',
    stack: { id: releaseId, name: stack },
    ...overrides,
  })

const web = (overrides: Partial<NeedLink> = {}) => at('WEB-12', 'web', 'Frontend', overrides)
const api = (overrides: Partial<NeedLink> = {}) => at('API-7', 'api', 'Backend', overrides)
const link = (needing = web(), needed = api()) => anIssueNeed({ issue: needing, needs: needed })

const task = (key: string) => ({ key, title: key, type: anIssueType({ level: 'TASK' }) })

function release(
  releaseId: string,
  issues: ReleaseIssue[],
  needs = [link()],
  held: string[] = [],
): CutSelection {
  return {
    preview: aCutPreview({ contents: aReleaseContents({ releaseId, issues }), needs }),
    held: new Set(held),
  }
}

const frontend = (needs = [link()], held: string[] = []) =>
  release('web', [aReleaseIssue({ key: 'WEB-12' })], needs, held)
const backend = (needs = [link()], held: string[] = []) =>
  release('api', [aReleaseIssue({ key: 'API-7' })], needs, held)

const unmetPairs = (releases: CutSelection[]) =>
  cutNeeds(releases).unmet.map(({ need }) => `${need.issue.key}>${need.needs.key}`)

describe('unmet', () => {
  it.each([
    ['Frontend alone', [frontend()], ['WEB-12>API-7']],
    ['both', [frontend(), backend()], []],
    ['both, the needed one held back', [frontend(), backend([link()], ['API-7'])], ['WEB-12>API-7']],
    ['both, the needing one held back', [frontend([link()], ['WEB-12']), backend()], []],
    ['Backend alone', [backend()], []],
  ])('%s', (_, releases, expected) => {
    expect(unmetPairs(releases)).toEqual(expected)
  })

  it.each<NeedStage>(['CUT', 'CLOSED'])('is met by a needed issue already %s', (stage) => {
    expect(unmetPairs([frontend([link(web(), api({ stage }))])])).toEqual([])
  })

  it('is not met by one in production', () => {
    expect(unmetPairs([frontend([link(web(), api({ stage: 'PRODUCTION' }))])])).toEqual([])
  })

  it.each<NeedStage>(['CUT', 'PRODUCTION', 'CLOSED'])(
    'counts a needed issue that failed testing, though its release is %s',
    (stage) => {
      const failed = api({ stage, failed: true })

      expect(cutNeeds([frontend([link(web(), failed)])]).unmet[0].why).toEqual({
        kind: 'failed',
        release: 'Backend 1.0',
      })
    },
  )

  it('counts a story’s tasks as going, and holds them back with their story', () => {
    const needing = web({ key: 'WEB-16' })
    const needs = [link(needing)]
    const story = aReleaseIssue({ key: 'WEB-12', tasks: [task('WEB-16')] })

    expect(unmetPairs([release('web', [story], needs)])).toEqual(['WEB-16>API-7'])
    expect(unmetPairs([release('web', [story], needs, ['WEB-12'])])).toEqual([])
  })

  it('lists a link both previews carry once', () => {
    const releases = [frontend(), backend([link()], ['API-7'])]

    expect(cutNeeds(releases).unmet).toHaveLength(1)
  })
})

describe('why a need is unmet', () => {
  const loose = { stage: 'NOT_IN_RELEASE', releaseId: null, version: null } as const
  const done = aStatusRef({ kind: 'DONE' })
  const waiting: MergeWaitingReason = 'NEEDS_SECOND_PERSON'

  const why = (needed: Partial<NeedLink>) =>
    cutNeeds([frontend([link(web(), api(needed))])]).unmet[0].why

  it('names the other open release, so the page can offer it', () => {
    expect(why({})).toEqual({ kind: 'other-release', releaseId: 'api', release: 'Backend 1.0' })
  })

  it.each([
    ['done', { ...loose, status: done }, 'done'],
    ['merged and waiting', { ...loose, mergeWaiting: waiting }, 'done'],
    ['neither', loose, 'not-merged'],
    ['with no stack, done or not', { ...loose, stack: null, status: done }, 'no-stack'],
  ])('reads an issue in no release that is %s as %s', (_, needed, kind) => {
    expect(why(needed)).toEqual({ kind })
  })

  it('says held back for one that is in the cut and ticked', () => {
    const { unmet } = cutNeeds([frontend(), backend([link()], ['API-7'])])

    expect(unmet[0].why).toEqual({ kind: 'held-back' })
  })
})

describe('the needed side’s notes', () => {
  const notes = (releases: CutSelection[]) =>
    cutNeeds(releases).notes.map((need) => need.issue.key)

  it('notes an issue waiting in another open release for one that goes', () => {
    expect(notes([backend()])).toEqual(['WEB-12'])
  })

  it.each([
    ['its release is in the cut, going or held back', [backend(), frontend([link()], ['WEB-12'])]],
    ['the needed issue is held back', [backend([link()], ['API-7'])]],
    ['it is in no release', [backend([link(web({ stage: 'NOT_IN_RELEASE', releaseId: null }))])]],
    ['it is already cut', [backend([link(web({ stage: 'CUT' }))])]],
  ])('says nothing when %s', (_, releases) => {
    expect(notes(releases)).toEqual([])
  })
})

describe('releaseName', () => {
  it('is the stack and version, the version alone once the stack was cleared', () => {
    expect(releaseName(api())).toBe('Backend 1.0')
    expect(releaseName(api({ stack: null }))).toBe('1.0')
  })
})
