/**
 * The edge in front of the gateway (plan 039 S1, `docs/security/039-custody-review.md`): a text check of
 * `deploy/shanks/Caddyfile`, so that a later edit cannot quietly undo what was verified under Caddy.
 */
import { readFileSync } from 'node:fs';

import { describe, expect, it } from 'vitest';

const repo = (path: string) => readFileSync(new URL(`../../../${path}`, import.meta.url), 'utf8');
const caddyfile = repo('deploy/shanks/Caddyfile');

/** The body of the block `header {`, by brace depth. */
function block(header: string): string {
  const at = caddyfile.indexOf(`${header} {`);
  if (at < 0) return '';
  let depth = 0;
  for (let i = caddyfile.indexOf('{', at + header.length); i < caddyfile.length; i += 1) {
    if (caddyfile[i] === '{') depth += 1;
    if (caddyfile[i] === '}' && (depth -= 1) === 0) return caddyfile.slice(at, i);
  }
  return '';
}

describe('the edge', () => {
  // Caddy redacts `Authorization` and `Cookie` by itself, and no other header: a proxy error would write
  // a person's model key to the journal (AC1).
  it('S1-F1 AC1 deletes the model key from every Caddy log line', () => {
    expect(block('log default')).toContain('request>headers>X-Model-Key delete');
  });

  it('TP-207 AC14 answers 404 to the API routes the gateway secret opens, and to its health route', () => {
    for (const path of ['/api/v1/assist/gateway/*', '/healthz']) {
      expect(block(`handle ${path}`)).toContain('respond 404');
      expect(block(`handle ${path}`)).not.toContain('reverse_proxy');
    }
  });
});
