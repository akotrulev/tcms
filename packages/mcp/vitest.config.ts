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
     * As `../client/vitest.config.ts`. A file's first test to reach the `fetch` double also reads
     * `docs/specs/openapi.yaml` (1.5 MB) for the contract check, and vitest does that once per file:
     * about 0.3 s on a laptop for that test, a few ms for the next. On the runner, sharing its host with
     * the backend build, 28 such tests went over vitest's 5 s default (2026-12-26).
     */
    testTimeout: 30_000,
  },
});
