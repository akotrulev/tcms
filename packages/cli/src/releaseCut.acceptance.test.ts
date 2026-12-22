/**
 * Acceptance tests for cutting a release on the command line — AC15 of
 * `docs/specs/2026-12-20-cut-a-release-design.md`, rows TP-033 to TP-037 of
 * `docs/test-plans/041-cut-a-release.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals.
 */
import { describe, expect, it } from 'vitest';

import {
  cutPreview,
  cutResult,
  dimension,
  issueType,
  release,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseRef,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const SHOPPERS = 'a4000000-0000-4000-8000-000000000003';
const STAFF = 'a4000000-0000-4000-8000-000000000004';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });
const NORA = userRef({ id: 'b1000000-0000-4000-8000-000000000003', displayName: 'Nora Tester', email: 'nora@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';

/** Release `2.4` of Backend as it reads once cut, in the order the server answers it. */
const CUT_CONTENTS = releaseContents({
  status: 'CUT',
  cutAt: CUT_AT,
  cutBy: MARA,
  audiences: [{ id: SHOPPERS, name: 'Shoppers' }, { id: STAFF, name: 'Staff' }],
  areas: [{ id: CHECKOUT, name: 'Checkout' }, { id: PAYMENTS, name: 'Payments' }],
  releaseAreas: [
    releaseArea({ areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO }),
    releaseArea({ areaId: CHECKOUT, part: 2, name: 'Refund flows', owner: NORA }),
    releaseArea({ areaId: PAYMENTS, part: 1 }),
    releaseArea({ areaId: null, part: 1 }),
  ],
  issues: [
    releaseIssue({
      key: 'ACME-101',
      title: 'Saved cards',
      areaId: CHECKOUT,
      audienceId: SHOPPERS,
      summary: 'Pay with a saved card.',
      tasks: [{ key: 'ACME-102', title: 'Store the card token', type: issueType({ id: 'it-3', name: 'Task' }) }],
    }),
    releaseIssue({ key: 'ACME-103', title: 'Partial refunds', areaId: CHECKOUT, audienceId: SHOPPERS, part: 2 }),
    releaseIssue({ key: 'ACME-104', title: 'Quieter emails', audienceId: SHOPPERS }),
    releaseIssue({
      key: 'ACME-105',
      title: 'Card on the refund screen',
      areaId: PAYMENTS,
      audienceId: STAFF,
      summary: 'Refunds show the card used.',
    }),
    releaseIssue({ key: 'ACME-106', title: 'Faster basket', areaId: CHECKOUT }),
  ],
});

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [
      { id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null },
      { id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null },
    ],
  }),
];

/** Backend with `2.4` cut and `2.5` open. */
function afterTheCut(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-2', version: '2.5' }),
        releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      ],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }) },
    'GET /releases/rl-1/readiness': { status: 200, body: releaseReadiness({ status: 'CUT' }) },
    'GET /releases/rl-1/contents': { status: 200, body: CUT_CONTENTS },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /members': { status: 200, body: [MARA, MILO, NORA] },
    ...extra,
  });
}

/** Backend with `2.4` open, holding three issues, one of them a story with a task. */
function beforeTheCut(): Api {
  const preview = cutPreview({
    nextVersion: '2.5',
    contents: releaseContents({
      issues: [
        releaseIssue({
          key: 'ACME-124',
          tasks: [{ key: 'ACME-125', title: 'Remember the choice', type: issueType({ id: 'it-3', name: 'Task' }) }],
        }),
        releaseIssue({ key: 'ACME-130', title: 'Refund twice' }),
        releaseIssue({ key: 'ACME-131', title: 'Export the statement' }),
      ],
    }),
  });

  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack()] },
    'GET /releases': { status: 200, body: [releaseSummary()] },
    'GET /releases/rl-1': { status: 200, body: release() },
    'GET /releases/rl-1/cut-preview': { status: 200, body: preview },
    'POST /releases/rl-1/cut': {
      status: 200,
      body: cutResult({
        contents: releaseContents({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
        next: release({ id: 'rl-2', version: '2.6', targetDate: '2027-01-15' }),
      }),
    },
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function bodyOf(stub: Api, suffix: string): unknown {
  return JSON.parse(stub.write(suffix).body ?? 'null');
}

/** Each word found after the one before it: headings and rows in reading order. */
function expectInOrder(text: string, words: readonly string[]): void {
  let from = 0;
  for (const word of words) {
    const at = text.indexOf(word, from);
    expect(at, `'${word}' is missing after character ${String(from)} of:\n${text}`).toBeGreaterThanOrEqual(0);
    from = at + word.length;
  }
}

/** Runs `body` as a script or a CI step does: with nobody to answer a question. */
async function withoutATerminal<T>(body: () => Promise<T>): Promise<T> {
  const before = Object.getOwnPropertyDescriptor(process.stdin, 'isTTY');
  Object.defineProperty(process.stdin, 'isTTY', { value: false, configurable: true });
  try {
    return await body();
  } finally {
    if (before) Object.defineProperty(process.stdin, 'isTTY', before);
    else delete (process.stdin as { isTTY?: boolean }).isTTY;
  }
}

describe('AC15 TP-033: release show groups a cut release as the page does', () => {
  it('prints audiences, then areas, with parts, owners, summaries and tasks under their story', async () => {
    const out = recorder();
    const stub = afterTheCut();

    expect(await mainWith(['release', 'show', 'Backend', '2.4'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    // Audiences in list order with "No audience" after them; "No area" last within its audience.
    expectInOrder(out.stdout, [
      'Shoppers', 'Checkout', 'ACME-101', 'ACME-102', 'ACME-103', 'No area', 'ACME-104',
      'Staff', 'Payments', 'ACME-105',
      'No audience', 'Checkout', 'ACME-106',
    ]);
    expectInOrder(out.stdout, ['Shoppers', 'Card flows', 'ACME-101']);
    expectInOrder(out.stdout, ['Shoppers', 'Milo Tester', 'ACME-101']);
    expectInOrder(out.stdout, ['ACME-102', 'Refund flows', 'ACME-103']);
    expectInOrder(out.stdout, ['ACME-102', 'Nora Tester', 'ACME-103']);
    expectInOrder(out.stdout, ['ACME-101', 'Pay with a saved card.', 'ACME-103']);
    expectInOrder(out.stdout, ['ACME-105', 'Refunds show the card used.', 'ACME-106']);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-034: release cut --yes sends the cut body', () => {
  it('sends the keys previewed, the held back ones and the next version and date, null when not given', async () => {
    const typed = recorder();
    const first = beforeTheCut();

    expect(await mainWith(
      [
        'release', 'cut', 'Backend', '--hold', 'ACME-130', '--hold', 'ACME-131',
        '--next-version', '2.6', '--next-date', '2027-01-15', '--yes',
      ],
      typed,
      first.fetch,
    ), typed.stderr).toBe(EXIT.ok);

    // The keys of the preview's issues: a task listed under its story is not one of them.
    expect(bodyOf(first, '/releases/rl-1/cut')).toEqual({
      seenKeys: ['ACME-124', 'ACME-130', 'ACME-131'],
      holdBack: ['ACME-130', 'ACME-131'],
      nextVersion: '2.6',
      nextTargetDate: '2027-01-15',
    });
    expect(writes(first)).toHaveLength(1);
    expect(typed.stdout).toContain('ACME-124');
    expect(typed.stdout).toContain('2.6');

    const proposed = recorder();
    const second = beforeTheCut();

    expect(await mainWith(['release', 'cut', 'Backend', '--yes'], proposed, second.fetch), proposed.stderr)
      .toBe(EXIT.ok);

    expect(bodyOf(second, '/releases/rl-1/cut')).toEqual({
      seenKeys: ['ACME-124', 'ACME-130', 'ACME-131'],
      holdBack: [],
      nextVersion: null,
      nextTargetDate: null,
    });
  });
});

describe('AC15 TP-035: release cut without --yes and with no terminal', () => {
  it('refuses, naming --yes, and sends no cut', async () => {
    const out = recorder();
    const stub = beforeTheCut();

    const code = await withoutATerminal(() => mainWith(['release', 'cut', 'Backend'], out, stub.fetch));

    expect(code).not.toBe(EXIT.ok);
    expect(out.stderr).toContain('--yes');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-036: release area sets an owner and name', () => {
  it('sends the area by id, the part, the owner by id and the name', async () => {
    const out = recorder();
    const stub = afterTheCut({
      'PUT /releases/rl-1/areas': {
        status: 200,
        body: releaseArea({ areaId: CHECKOUT, part: 2, name: 'Voucher flows', owner: MILO }),
      },
    });

    expect(await mainWith(
      [
        'release', 'area', 'Backend', '2.4', '--area', 'Checkout', '--part', '2',
        '--owner', 'Milo Tester', '--name', 'Voucher flows',
      ],
      out,
      stub.fetch,
    ), out.stderr).toBe(EXIT.ok);

    expect(bodyOf(stub, '/releases/rl-1/areas')).toEqual({
      areaId: CHECKOUT,
      part: 2,
      ownerId: 'b1000000-0000-4000-8000-000000000002',
      name: 'Voucher flows',
    });
    expect(stub.write('/releases/rl-1/areas').method).toBe('PUT');
    expect(writes(stub)).toHaveLength(1);
  });
});

describe('AC15 TP-037: release move-part moves an issue', () => {
  it('sends the part for the issue named', async () => {
    const out = recorder();
    const stub = afterTheCut({
      'PUT /releases/rl-1/issues/ACME-101/part': { status: 200, body: CUT_CONTENTS },
    });

    expect(await mainWith(
      ['release', 'move-part', 'Backend', '2.4', 'ACME-101', '--part', '2'],
      out,
      stub.fetch,
    ), out.stderr).toBe(EXIT.ok);

    expect(bodyOf(stub, '/releases/rl-1/issues/ACME-101/part')).toEqual({ part: 2 });
    expect(stub.write('/part').method).toBe('PUT');
    expect(writes(stub)).toHaveLength(1);
  });
});
