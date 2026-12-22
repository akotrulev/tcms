import { describe, expect, it } from 'vitest'
import { aReleaseArea, aReleaseContents, aReleaseIssue, aUserRef } from '../../test/fixtures'
import {
  MINE,
  NOBODY,
  NONE,
  filterIssues,
  isFiltering,
  peopleOf,
  readFilters,
  type ReleaseFilters,
} from './releaseFilters'

const NORA = aUserRef({ id: 'u1', displayName: 'Nora' })
const MILO = aUserRef({ id: 'u2', displayName: 'Milo' })

const CONTENTS = aReleaseContents({
  status: 'CUT',
  audiences: [{ id: 'u-sho', name: 'Shoppers' }],
  areas: [{ id: 'a-chk', name: 'Checkout' }],
  releaseAreas: [
    aReleaseArea({ areaId: 'a-chk', part: 1, owner: NORA }),
    aReleaseArea({ areaId: 'a-chk', part: 2, owner: MILO }),
    aReleaseArea(),
  ],
  issues: [
    aReleaseIssue({ key: 'A-1', title: 'Saved card', areaId: 'a-chk', audienceId: 'u-sho' }),
    aReleaseIssue({ key: 'A-2', title: 'Refund', areaId: 'a-chk', part: 2, summary: 'Shows the CARD' }),
    aReleaseIssue({ key: 'A-3', title: 'Banner', areaId: 'a-gone', audienceId: 'u-gone' }),
  ],
})

const filters = (overrides: Partial<ReleaseFilters> = {}): ReleaseFilters => ({
  audience: null,
  area: null,
  owner: null,
  areaState: null,
  result: null,
  mustTest: false,
  query: '',
  ...overrides,
})

const keysOf = (overrides: Partial<ReleaseFilters>, me: string | undefined = NORA.id) =>
  filterIssues(CONTENTS, filters(overrides), me).map((issue) => issue.key)

describe('filterIssues', () => {
  it.each([
    ['nothing', {}, ['A-1', 'A-2', 'A-3']],
    ['an audience', { audience: 'u-sho' }, ['A-1']],
    ['no audience, an unlisted one included', { audience: NONE }, ['A-2', 'A-3']],
    ['an area', { area: 'a-chk' }, ['A-1', 'A-2']],
    ['no area, an unlisted one included', { area: NONE }, ['A-3']],
    ['the caller’s own parts', { owner: MINE }, ['A-1']],
    ['one person’s', { owner: MILO.id }, ['A-2']],
    ['nobody’s', { owner: NOBODY }, ['A-3']],
    ['a key', { query: 'a-3' }, ['A-3']],
    ['a title or a summary, in any case', { query: ' card ' }, ['A-1', 'A-2']],
    ['two filters at once', { area: 'a-chk', query: 'refund' }, ['A-2']],
  ])('lets through %s', (_what, overrides, keys) => {
    expect(keysOf(overrides)).toEqual(keys)
  })

  it('finds nothing as Mine with nobody signed in', () => {
    expect(filterIssues(CONTENTS, filters({ owner: MINE }), undefined)).toEqual([])
  })
})

describe('readFilters', () => {
  it('reads each filter from the address', () => {
    const params = new URLSearchParams('audience=u-sho&area=none&owner=mine&q=show+the+card')

    expect(readFilters(params, CONTENTS)).toEqual(
      filters({ audience: 'u-sho', area: NONE, owner: MINE, query: 'show the card' }),
    )
  })

  it('drops an audience or area the release no longer lists, and an empty value', () => {
    const params = new URLSearchParams('audience=u-gone&area=a-gone&owner=')

    expect(readFilters(params, CONTENTS)).toEqual(filters())
  })

  it('keeps them until the contents have loaded', () => {
    expect(readFilters(new URLSearchParams('audience=u-gone'), undefined).audience).toBe('u-gone')
  })
})

describe('isFiltering', () => {
  it.each([
    [{}, false],
    [{ query: '  ' }, false],
    [{ query: 'card' }, true],
    [{ audience: NONE }, true],
    [{ area: 'a-chk' }, true],
    [{ owner: MINE }, true],
  ])('%j: %s', (overrides, filtering) => {
    expect(isFiltering(filters(overrides))).toBe(filtering)
  })
})

describe('peopleOf', () => {
  it('names each once, owners who left included, by name then id', () => {
    const twin = aUserRef({ id: 'u0', displayName: 'Nora' })

    expect(peopleOf([NORA, twin], CONTENTS.releaseAreas).map((person) => person.id)).toEqual([
      'u2',
      'u0',
      'u1',
    ])
  })
})
