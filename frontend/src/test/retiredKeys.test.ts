/**
 * No retired permission key or role name survives in the SPA — plan 034 §2, spec E15.
 *
 * A retired key left in a gate hides a control from everybody, and one left in copy sends a person
 * to ask for something no administrator can grant. The compiler catches the first only where the
 * string is typed as `PermissionKey`, and never the second.
 *
 * What is read is everything the parser calls a token with text: strings, templates, regular
 * expressions, JSX text and identifiers. Comments are not, and neither is a struck-through span.
 */
import ts from 'typescript'
import { describe, expect, it } from 'vitest'

import { allPermissions } from '../lib/permissions'

const RETIRED_KEYS = [
  'case:read', 'case:edit', 'case:delete', 'case:comment', 'case:review', 'case:approve',
  'suite:manage', 'suite:delete', 'suite:review', 'suite:approve', 'library:manage',
  'plan:create', 'plan:edit', 'plan:delete', 'plan:review', 'plan:approve',
  'run:create', 'run:execute', 'run:close', 'evidence:attach', 'evidence:delete', 'result:amend',
  'report:view', 'report:export', 'doc:read', 'doc:edit', 'doc:review', 'doc:publish',
  'artifact:read', 'artifact:edit', 'artifact:delete',
  'issue:read', 'issue:create', 'issue:edit', 'issue:comment', 'issue:delete', 'issue:import',
  'issue:workflow', 'defect:create', 'board:read', 'board:rank', 'board:configure',
  'release:read', 'release:manage', 'release:publish', 'integration:manage',
  'time:read', 'time:edit', 'staffing:read', 'staffing:allocate', 'workitem:manage',
] as const

const KEYS = new RegExp(`(?<![\\w:-])(?:${RETIRED_KEYS.join('|')}|\\*:(?:approve|review))(?![\\w:-])`, 'g')
const ROLES = /\bViewer\b|\bVIEWER\b|\b(?:[Tt]est[ _]?(?:[Ee]ngineer|[Ll]ead)|[Pp]roject[ _]?[Mm]anager|TEST_(?:ENGINEER|LEAD)|PROJECT_MANAGER)\b/g

const SOURCES = import.meta.glob<string>(['../**/*.{ts,tsx}', '!../api/schema.d.ts'], {
  query: '?raw',
  import: 'default',
  eager: true,
})

function texts(path: string, source: string): string[] {
  const found: string[] = []
  const walk = (node: ts.Node): void => {
    if (ts.isStringLiteralLike(node) || ts.isTemplateHead(node) || ts.isTemplateMiddle(node)
      || ts.isTemplateTail(node) || ts.isRegularExpressionLiteral(node) || ts.isJsxText(node)
      || ts.isIdentifier(node)) {
      found.push(node.text)
    }
    ts.forEachChild(node, walk)
  }
  const kind = path.endsWith('.tsx') ? ts.ScriptKind.TSX : ts.ScriptKind.TS
  walk(ts.createSourceFile(path, source, ts.ScriptTarget.Latest, false, kind))
  return found
}

function retiredIn(path: string, source: string): string[] {
  return texts(path, source).flatMap((text) => {
    const live = text.replace(/~~[\s\S]{0,300}?~~/g, ' ')
    return [...(live.match(KEYS) ?? []), ...(live.match(ROLES) ?? [])]
  })
}

describe('retired permission keys and role names', () => {
  it('appear nowhere under src outside comments', () => {
    const files = Object.entries(SOURCES)
    // Vacuity: a glob that matched nothing would pass by having nothing to read.
    expect(files.length).toBeGreaterThan(400)

    const offences = files.flatMap(([path, source]) => retiredIn(path, source).map((name) => `${path}: ${name}`))

    expect(offences).toEqual([])
  })

  it('are none of them in the catalogue, so the list cannot ban a live key', () => {
    expect(RETIRED_KEYS.filter((key) => (allPermissions as string[]).includes(key))).toEqual([])
  })

  it.each([
    ["const a = 'case:edit'", ['case:edit']],
    ['const b = `ask a ${role} or a Test Lead`', ['Test Lead']],
    ['const c = /run:close/', ['run:close']],
    ['const d = <p>Ask a project manager for it.</p>', ['project manager']],
    ['const VIEWER = 1', ['VIEWER']],
  ])('are found in %s', (source, expected) => {
    expect(retiredIn('probe.tsx', source)).toEqual(expected)
  })

  it.each([
    '// case:delete\n/* Viewer */\nconst a = 1',
    "const b = 'project:contribute, test_case:read and each viewer’s own preview'",
    'const c = <p>~~Test Lead~~ → Manager</p>',
  ])('are not found in %s', (source) => {
    expect(retiredIn('probe.tsx', source)).toEqual([])
  })
})
