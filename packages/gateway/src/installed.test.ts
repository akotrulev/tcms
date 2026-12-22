import { describe, expect, it } from 'vitest';

/**
 * The first real install of Anvil from GitHub Packages: every package this project depends on must
 * resolve and load under Node's ESM resolution at the exact pinned version.
 */
const PACKAGES = [
  'agent', 'byo', 'core', 'gateway', 'governance', 'ledger', 'mcp', 'memory', 'oauth', 'site', 'store-postgres', 'telemetry',
] as const;

describe('@akotrulev packages', () => {
  it.each(PACKAGES)('%s loads and is at 0.1.0', async (name) => {
    const mod: unknown = await import(`@akotrulev/${name}`);
    expect(Object.keys(mod as object).length).toBeGreaterThan(0);
    const { default: pkg } = await import(`./../node_modules/@akotrulev/${name}/package.json`, { with: { type: 'json' } });
    expect((pkg as { version: string }).version).toBe('0.1.0');
  });
});
