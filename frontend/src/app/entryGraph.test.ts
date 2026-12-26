import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';

/**
 * Markdown (`react-markdown`, `remark-gfm` and the parser under them, about 50 kB gzip) stays out of
 * what the first load downloads. It gets back in by one ordinary `import` line anywhere along a chain
 * from `main.tsx`, and the build stays green, so this walks that chain: static imports only, since a
 * dynamic `import()` is what starts a chunk of its own.
 */

const SRC = join(dirname(fileURLToPath(import.meta.url)), '..');
const MARKDOWN = /^(react-markdown|remark-gfm|remark-parse|micromark|mdast-util)(\/|-|$)/;

function staticImports(file: string): string[] {
  const source = ts.createSourceFile(file, readFileSync(file, 'utf8'), ts.ScriptTarget.Latest);
  return source.statements.flatMap((statement) => {
    const loaded =
      (ts.isImportDeclaration(statement) && !statement.importClause?.isTypeOnly) ||
      (ts.isExportDeclaration(statement) && !statement.isTypeOnly);
    const from = loaded ? statement.moduleSpecifier : undefined;
    return from && ts.isStringLiteral(from) ? [from.text] : [];
  });
}

function resolveModule(from: string, specifier: string): string | null {
  if (/\.(css|json|svg|png)$|\?/.test(specifier)) return null;
  const base = resolve(dirname(from), specifier);
  const found = ['', '.ts', '.tsx', '/index.ts', '/index.tsx']
    .map((ending) => base + ending)
    .find((path) => existsSync(path) && statSync(path).isFile());
  if (!found) throw new Error(`${relative(SRC, from)} imports '${specifier}', which was not found`);
  return found;
}

/** Every source file `entry` loads statically, and every `file -> package` edge among them. */
function walk(entry: string) {
  const files = new Set<string>();
  const packages: { file: string; name: string }[] = [];
  const queue = [join(SRC, entry)];
  for (let file = queue.pop(); file; file = queue.pop()) {
    if (files.has(file)) continue;
    files.add(file);
    for (const specifier of staticImports(file)) {
      if (!specifier.startsWith('.')) {
        packages.push({ file: relative(SRC, file), name: specifier });
        continue;
      }
      const next = resolveModule(file, specifier);
      if (next) queue.push(next);
    }
  }
  return { files: [...files].map((file) => relative(SRC, file)), packages };
}

const markdownImports = (entry: string) =>
  walk(entry)
    .packages.filter(({ name }) => MARKDOWN.test(name))
    .map(({ file, name }) => `${file} imports ${name}`);

describe('what the first load downloads', () => {
  it('reaches the router and the assistant button from main.tsx', () => {
    expect(walk('main.tsx').files).toEqual(
      expect.arrayContaining(['app/router.tsx', 'features/assistant/Assistant.tsx']),
    );
  });

  it('sees markdown where it is imported', () => {
    expect(markdownImports('features/assistant/AssistantPanel.tsx')).not.toEqual([]);
  });

  it('includes no markdown', () => {
    expect(
      markdownImports('main.tsx'),
      'A static import chain from main.tsx reaches the markdown renderer. Make the screen or panel '
        + 'on that chain `lazy`, as `router.tsx` and `Assistant.tsx` do.',
    ).toEqual([]);
  });
});
