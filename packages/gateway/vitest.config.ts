import { defineConfig } from 'vitest/config';

/** Node, not jsdom: this package runs in a server process. */
export default defineConfig({
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts'],
  },
});
