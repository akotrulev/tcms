/** Plan 040 T1: the branches of the sorting flags and rows that Q5's tests leave. */
import { describe, expect, it } from 'vitest';

import { dimension, issue } from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000001';

function routes(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /classification': {
      status: 200,
      body: [dimension({
        key: 'area',
        values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
      })],
    },
    'PATCH /issues/ACME-124': { status: 200, body: issue() },
    'GET /issues/ACME-124/comments': { status: 200, body: [] },
    'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    ...extra,
  });
}

describe('issue edit', () => {
  it.each([
    [['--area', 'none'], { areaId: null }],
    [['--audience', ''], { audienceId: null }],
    [['--summary', ''], { summary: null }],
  ])('clears with %j, sending null', async (flags, body) => {
    const stub = routes();

    const out = recorder();

    expect(await mainWith(['issue', 'edit', 'ACME-124', ...flags], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? 'null')).toEqual(body);
  });

  it('refuses a call that names nothing, listing the flags', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['issue', 'edit', 'ACME-124'], out, stub.fetch)).toBe(EXIT.usage);

    expect(out.stderr).toContain('--summary');
    expect(stub.sent).toHaveLength(0);
  });
});

describe('issue show', () => {
  it('marks a suggested stack, prints a proposed area and strips control characters', async () => {
    const out = recorder();
    const stub = routes({
      'GET /issues/ACME-124': {
        status: 200,
        body: issue({
          stack: { id: 'st-1', name: 'Backend' },
          proposedArea: 'Exports',
          summary: 'One\u001b[31m line.',
          suggested: ['STACK'],
        }),
      },
    });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);

    expect(out.stdout).toMatch(/^Stack:\s+Backend \(suggested\)$/m);
    expect(out.stdout).toMatch(/^Proposed area:\s+Exports$/m);
    expect(out.stdout).toMatch(/^Area:\s+—$/m);
    expect(out.stdout).not.toContain('\u001b');
  });
});
