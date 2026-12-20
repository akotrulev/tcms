/**
 * No retired permission key or role name survives in the packages' code — plan 034 T1.
 *
 * The catalogue went from 59 `PROJECT` keys to 11 and the four project roles to two. A retired key
 * left in a gate hides a tool from everybody, one left in a refusal sends a person to ask for
 * something no administrator can grant, and neither fails a type check: these are plain strings.
 *
 * What is read is **literals** — strings, templates and regular expressions — taken from the
 * TypeScript parser, so a comment is never one. Comments are `tierClaims.test.ts`'s to read, and
 * struck history in them is how this repository records what a key used to be.
 */
import { readFileSync, readdirSync } from 'node:fs';
import { join, relative } from 'node:path';

import ts from 'typescript';
import { describe, expect, it } from 'vitest';

import { REPO } from './corpus.js';
import { specMatrix } from './roleMatrix.js';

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
] as const;

const RETIRED_ROLES = ['Viewer', 'Test Engineer', 'Test Lead', 'Project Manager'] as const;

const RETIRED = new RegExp(
  `(?<![\\w:-])(?:${[...RETIRED_KEYS, ...RETIRED_ROLES].join('|')}|\\*:(?:approve|review))(?![\\w:-])`,
  'g',
);

/**
 * The files that quote a retired name on purpose: this list, and the instrument that tests the
 * tier-claim reader against the old sentences it was written to catch.
 */
const INSTRUMENTS = [
  'client/src/test/retiredKeys.test.ts',
  'client/src/test/tierClaims.test.ts',
];

const PACKAGES = join(REPO, 'packages');

function sources(): string[] {
  return ['client', 'cli', 'mcp'].flatMap((name) =>
    readdirSync(join(PACKAGES, name, 'src'), { recursive: true, encoding: 'utf8' })
      .filter((path) => path.endsWith('.ts'))
      .map((path) => join(PACKAGES, name, 'src', path)));
}

/** Every literal's text, as written between its delimiters. */
function literals(path: string, text: string): string[] {
  const found: string[] = [];
  const walk = (node: ts.Node): void => {
    if (ts.isStringLiteralLike(node) || ts.isTemplateHead(node) || ts.isTemplateMiddle(node)
      || ts.isTemplateTail(node)) {
      found.push(node.text);
    } else if (ts.isRegularExpressionLiteral(node)) {
      found.push(node.text);
    }
    ts.forEachChild(node, walk);
  };
  walk(ts.createSourceFile(path, text, ts.ScriptTarget.Latest));
  return found;
}

function retiredIn(path: string, text: string): string[] {
  return literals(path, text).flatMap((literal) => literal.match(RETIRED) ?? []);
}

describe('retired permission keys and role names', () => {
  it('appear in no string under packages/*/src', () => {
    const files = sources();
    // Vacuity: a walk that found nothing would pass by having nothing to read.
    expect(files.length).toBeGreaterThan(50);

    const offences = files
      .map((path) => ({ file: relative(PACKAGES, path), path }))
      .filter(({ file }) => !INSTRUMENTS.includes(file))
      .flatMap(({ file, path }) =>
        retiredIn(path, readFileSync(path, 'utf8')).map((name) => `${file}: ${name}`));

    expect(offences).toEqual([]);
  });

  it('are none of them in the catalogue today, so the list cannot ban a live key', () => {
    const live = new Set(specMatrix().keys());
    expect(RETIRED_KEYS.filter((key) => live.has(key))).toEqual([]);
  });

  it('are found in a string, a template and a pattern, and not in a comment', () => {
    const source = [
      "const a = 'case:edit';",
      'const b = `ask a ${role} or a Test Lead`;',
      'const c = /run:close/;',
      '// case:delete',
      '/* Viewer */',
      "const d = 'a project Manager holds project:contribute';",
    ].join('\n');

    expect(retiredIn('probe.ts', source)).toEqual(['case:edit', 'Test Lead', 'run:close']);
  });
});
