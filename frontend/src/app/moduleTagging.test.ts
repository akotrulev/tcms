import { describe, expect, it } from 'vitest'
import type { CompanyModule } from '../api/types'
import { NAV, SETTINGS_SECTIONS, TABS, isFolder } from './nav'
import { PLACES } from './places'
import routerSource from './router.tsx?raw'

/**
 * Plan 050: whatever leads to a module names it. The addresses of the four are written here once,
 * and the router, the navigation and the palette's places are each compared with them.
 */
const MODULE_ADDRESSES: readonly [RegExp, CompanyModule][] = [
  [/^\/timesheets(\/|$)/, 'time'],
  [/^\/(staffing|directory)(\/|$)/, 'staffing'],
  [/^\/projects\/[^/]+\/staffing(\/|$)/, 'staffing'],
  [/^\/clients(\/|$)/, 'clients'],
  [/^\/billing(\/|$)/, 'billing'],
]

const moduleAt = (path: string) => MODULE_ADDRESSES.find(([address]) => address.test(path))?.[1]

const paths = (source: string) => [...source.matchAll(/\bpath="([^"]+)"/g)].map((match) => match[1] as string)

const tagged = (path: string, module: string | undefined) => `${path} → ${module ?? 'no module'}`

describe('every way into a module names it', () => {
  it('puts each module route under its ModuleRoute, and no other route under one', () => {
    const guarded = [...routerSource.matchAll(/<ModuleRoute module="(\w+)" \/>\}>([\s\S]*?)\n\s*<\/Route>/g)]
      .flatMap((group) => paths(group[2] as string).map((path) => tagged(path, group[1])))
    const expected = paths(routerSource)
      .filter((path) => moduleAt(path) !== undefined)
      .map((path) => tagged(path, moduleAt(path)))

    expect(expected.length).toBeGreaterThan(8)
    expect(guarded.sort()).toEqual(expected.sort())
  })

  it('tags every navigation entry, settings section, tab and place with the module of its address', () => {
    const entries = [
      ...NAV.flatMap((zone) => zone.entries.flatMap((entry) => (isFolder(entry) ? entry.items : [entry]))),
      ...SETTINGS_SECTIONS,
      ...Object.values(TABS).flat(),
      ...PLACES,
    ]
    const actual = entries.map((entry) => tagged(entry.to('p1'), 'module' in entry ? entry.module : undefined))
    const expected = entries.map((entry) => tagged(entry.to('p1'), moduleAt(entry.to('p1'))))

    expect(actual).toEqual(expected)
  })
})
