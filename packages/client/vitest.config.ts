import { defineConfig } from 'vitest/config';

/**
 * Node environment, not jsdom. Everything in this package runs in a CLI process or an MCP
 * server; a test that passed only because jsdom supplied a browser global would be testing a
 * runtime this code never sees.
 */
export default defineConfig({
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts'],
    /*
     * As `frontend/vitest.config.ts`. `citedFiles`, `tierClaims` and `retiredKeys` read every source
     * file of the repository: under a second on a laptop, over vitest's 5 s default on the runner while
     * its host is busy (2026-12-23).
     */
    testTimeout: 30_000,
  },
});
