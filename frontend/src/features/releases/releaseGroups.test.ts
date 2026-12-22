import { describe, expect, it } from 'vitest'
import { aReleaseArea, aReleaseIssue } from '../../test/fixtures'
import {
  areaTotals,
  byAudienceAndArea,
  cutLooks,
  partNumbers,
  partsAtLeast,
  releaseAreaAt,
} from './releaseGroups'

const LISTS = {
  audiences: [
    { id: 'u-sho', name: 'Shoppers' },
    { id: 'u-sta', name: 'Staff' },
  ],
  areas: [
    { id: 'a-chk', name: 'Checkout' },
    { id: 'a-pay', name: 'Payments' },
  ],
}

const issue = (key: string, audienceId: string | null, areaId: string | null) =>
  aReleaseIssue({ key, audienceId, areaId })

const outline = (groups: ReturnType<typeof byAudienceAndArea>) =>
  groups.map((group) => [
    group.name,
    group.count,
    group.areas.map((area) => `${area.name}: ${area.issues.map((row) => row.key).join(' ')}`),
  ])

describe('byAudienceAndArea', () => {
  it('follows the project’s lists, with no audience and no area last', () => {
    const issues = [
      issue('A-1', null, null),
      issue('A-2', 'u-sta', 'a-pay'),
      issue('A-3', 'u-sho', null),
      issue('A-4', 'u-sho', 'a-pay'),
      issue('A-5', 'u-sho', 'a-chk'),
      issue('A-6', 'u-sho', 'a-chk'),
    ]

    expect(outline(byAudienceAndArea(LISTS, issues))).toEqual([
      ['Shoppers', 4, ['Checkout: A-5 A-6', 'Payments: A-4', 'No area: A-3']],
      ['Staff', 1, ['Payments: A-2']],
      ['No audience', 1, ['No area: A-1']],
    ])
  })

  it('files an id the lists no longer name under none', () => {
    const groups = byAudienceAndArea(LISTS, [issue('A-1', 'u-gone', 'a-gone')])

    expect(outline(groups)).toEqual([['No audience', 1, ['No area: A-1']]])
  })
})

describe('areaTotals', () => {
  it('adds an area up across the audiences it appears under', () => {
    const groups = byAudienceAndArea(LISTS, [
      issue('A-1', 'u-sho', 'a-chk'),
      issue('A-2', 'u-sta', 'a-chk'),
      issue('A-3', 'u-sta', null),
    ])

    expect([...areaTotals(groups)]).toEqual([
      ['a-chk', 2],
      [null, 1],
    ])
  })
})

describe('partsAtLeast', () => {
  it.each([
    [9, 9, null],
    [10, 9, 2],
    [12, 9, 2],
    [19, 9, 3],
    [30, null, null],
  ])('%i issues with a limit of %s: %s', (count, limit, parts) => {
    expect(partsAtLeast(count, limit)).toBe(parts)
  })
})

describe('cutLooks', () => {
  it.each([
    ['no-area', { areaId: null }],
    ['no-audience', { audienceId: null }],
    ['unconfirmed', { suggested: ['SUMMARY' as const] }],
    ['proposed-area', { proposedArea: 'Refunds' }],
    ['unsorted', { sortingPending: true }],
  ])('%s picks that issue out and leaves a tidy one', (key, flaw) => {
    const look = cutLooks.find((entry) => entry.key === key)
    const tidy = aReleaseIssue({ areaId: 'a-chk', audienceId: 'u-sho' })

    expect(look?.matches({ ...tidy, ...flaw })).toBe(true)
    expect(look?.matches(tidy)).toBe(false)
  })
})

describe('the parts of an area', () => {
  const contents = {
    areas: LISTS.areas,
    releaseAreas: [
      aReleaseArea({ areaId: 'a-chk', part: 1, name: 'Cards' }),
      aReleaseArea({ areaId: 'a-chk', part: 4 }),
      aReleaseArea({ areaId: null, part: 1 }),
    ],
    issues: [
      aReleaseIssue({ key: 'A-1', areaId: 'a-chk', part: 3 }),
      aReleaseIssue({ key: 'A-2', areaId: 'a-chk', part: 1 }),
      aReleaseIssue({ key: 'A-3', areaId: 'a-gone', part: 2 }),
    ],
  }

  it('groups an area’s issues by part, ascending', () => {
    const [group] = byAudienceAndArea(LISTS, contents.issues.slice(0, 2))

    expect(group.areas[0].parts.map((entry) => [entry.part, entry.issues.map((row) => row.key)])).toEqual([
      [1, ['A-2']],
      [3, ['A-1']],
    ])
  })

  it('lists the parts with a release area and those an issue reads as, keeping the gaps', () => {
    expect(partNumbers(contents, 'a-chk')).toEqual([1, 3, 4])
  })

  it('counts an issue of an unlisted area under none', () => {
    expect(partNumbers(contents, null)).toEqual([1, 2])
  })

  it('finds the release area of one part, and none where there is no row', () => {
    expect(releaseAreaAt(contents, 'a-chk', 1)?.name).toBe('Cards')
    expect(releaseAreaAt(contents, 'a-pay', 1)).toBeUndefined()
  })
})
