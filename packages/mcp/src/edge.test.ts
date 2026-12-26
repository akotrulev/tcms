/**
 * The edge in front of `/mcp` (plan 052 D2): a text check of `deploy/shanks/Caddyfile`. An API token
 * reaches this server with AI off and on, and with AI on anything else reaches the gateway.
 */
import { existsSync, readFileSync } from 'node:fs';

import { describe, expect, it } from 'vitest';

const lab = new URL('../../../deploy/shanks/', import.meta.url);

/** The file without its comment lines, so a struck-out directive neither passes nor fails a check. */
const directives = () => readFileSync(new URL('Caddyfile', lab), 'utf8').replace(/^\s*#.*$/gm, '');

/** The body of the block `header {`, by brace depth. */
function block(header: string): string {
  const caddyfile = directives();
  const at = caddyfile.indexOf(`${header} {`);
  if (at < 0) return '';
  let depth = 0;
  for (let i = caddyfile.indexOf('{', at + header.length); i < caddyfile.length; i += 1) {
    if (caddyfile[i] === '{') depth += 1;
    if (caddyfile[i] === '}' && (depth -= 1) === 0) return caddyfile.slice(at, i);
  }
  return '';
}

// The public copy of this repository runs this suite without the lab host's files.
describe.skipIf(!existsSync(lab))('the edge in front of /mcp', () => {
  it('052 D2 chooses the /mcp route by whether the gateway is switched on, off by default', () => {
    expect(block('handle /mcp')).toContain('import mcp_{$TCMS_ASSIST_ROUTES:off}');
    expect(directives()).not.toContain('gateway_path /mcp');
  });

  it('052 D2 proxies to this server on loopback, with a 1 MB body cap', () => {
    expect(block('(mcp_upstream)')).toContain('reverse_proxy 127.0.0.1:8081 ');
    expect(block('(mcp_upstream)')).toContain('max_size 1MB');
  });

  it('052 D2 sends every request here while the gateway is off', () => {
    expect(block('(mcp_off)')).toContain('import mcp_upstream');
    expect(block('(mcp_off)')).not.toContain('gateway');
  });

  it('052 D2 sends an API token here and everything else to the gateway while it is on', () => {
    const on = block('(mcp_on)');

    expect(on).toContain('@api_token header_regexp Authorization (?i)^Bearer\\s+tcms_');
    expect(on).toMatch(/handle @api_token \{\s*import mcp_upstream\s*\}/);
    expect(on).toMatch(/handle \{\s*import gateway_on\s*\}/);
  });
});
