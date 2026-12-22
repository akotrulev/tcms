/**
 * Acceptance tests for testing a cut release on the command line — AC21 of
 * `docs/specs/2026-12-20-test-and-close-a-release-design.md` (and `## API surface`, "Consumers"),
 * rows TP-062 to TP-065 of `docs/test-plans/043-test-and-close-a-release.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals.
 * A state or a result is matched as the spec's words or as the contract's code, so how it is
 * spelled is left to the command.
 */
import { describe, expect, it } from 'vitest';

import {
  dimension,
  issue,
  issueStatus,
  issueType,
  release,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseRef,
  releaseSummary,
  releaseTesting,
  stack,
  testVerdictSummary,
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

const DONE = issueStatus({ id: 'is-3', name: 'Done', kind: 'DONE', position: 2, role: 'DONE' });
const WORKING = issueStatus({ id: 'is-2', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' });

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

type Contents = ReturnType<typeof releaseContents>;

/** Backend with `2.4` cut, holding `contents`, and `2.5` open. */
function cutRelease(contents: Partial<Contents>, extra: Record<string, Answer> = {}): Api {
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
    'GET /releases/rl-1/contents': {
      status: 200,
      body: releaseContents({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA, ...contents }),
    },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /members': { status: 200, body: [MARA, MILO, NORA] },
    ...extra,
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function bodyOf(stub: Api, suffix: string): unknown {
  return JSON.parse(stub.write(suffix).body ?? 'null');
}

/** What is printed for `key`: from the line that starts with it up to the line that starts `next`. */
function printedFor(text: string, key: string, next: string): string {
  const lines = text.split('\n');
  const lineOf = (wanted: string) => lines.findIndex((line) => new RegExp(`^\\s*${wanted}\\b`).test(line));
  const from = lineOf(key);
  const to = lineOf(next);
  expect(from, `no line starts with ${key} in:\n${text}`).toBeGreaterThanOrEqual(0);
  expect(to, `no line starts with ${next} after ${key} in:\n${text}`).toBeGreaterThan(from);
  return lines.slice(from, to).join('\n');
}

describe('AC21 TP-062: release show prints each issue\'s state and verdict', () => {
  it('says the state of every issue, and the result recorded on those that have one', async () => {
    const out = recorder();
    const stub = cutRelease({
      testing: releaseTesting({ toTest: 3, passed: 1, failed: 1, retest: 1, notTested: 1 }),
      issues: [
        releaseIssue({
          key: 'ACME-101',
          title: 'Saved cards',
          status: DONE,
          testState: 'PASSED',
          verdict: testVerdictSummary({ id: 'ck-1' }),
        }),
        releaseIssue({
          key: 'ACME-102',
          title: 'Partial refunds',
          status: WORKING,
          testState: 'FAILED',
          verdict: testVerdictSummary({ id: 'ck-2', result: 'FAIL', note: 'The total is wrong.' }),
        }),
        releaseIssue({
          key: 'ACME-103',
          title: 'Quieter emails',
          status: DONE,
          testState: 'RETEST',
          verdict: testVerdictSummary({ id: 'ck-3', result: 'FAIL', note: 'Two emails arrived.' }),
        }),
        releaseIssue({
          key: 'ACME-104',
          title: 'Faster basket',
          status: DONE,
          testState: 'NOT_TESTED',
          verdict: testVerdictSummary({ id: 'ck-4', result: 'NOT_TESTED', checked: null, note: 'No sandbox card.' }),
        }),
        releaseIssue({ key: 'ACME-105', title: 'Gift wrap', status: DONE }),
        // Cleared: the latest row is still served, and it is not a result.
        releaseIssue({
          key: 'ACME-106',
          title: 'Dark mode',
          status: DONE,
          verdict: testVerdictSummary({ id: 'ck-6', result: 'CLEARED', checked: null }),
        }),
        // Ends the entry before it, so nothing printed under the list is read as ACME-106's.
        releaseIssue({ key: 'ACME-199', title: 'Order history', status: DONE }),
      ],
    });

    expect(await mainWith(['release', 'show', 'Backend', '2.4'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    const passed = printedFor(out.stdout, 'ACME-101', 'ACME-102');
    const failed = printedFor(out.stdout, 'ACME-102', 'ACME-103');
    const retest = printedFor(out.stdout, 'ACME-103', 'ACME-104');
    const notTested = printedFor(out.stdout, 'ACME-104', 'ACME-105');
    const toTest = printedFor(out.stdout, 'ACME-105', 'ACME-106');
    const cleared = printedFor(out.stdout, 'ACME-106', 'ACME-199');

    expect(passed).toMatch(/\bpass(ed)?\b/i);
    expect(failed).toMatch(/\bfail(ed)?\b/i);
    // Its state and its verdict differ, so both are there.
    expect(retest).toMatch(/re-?test/i);
    expect(retest).toMatch(/\bfail(ed)?\b/i);
    expect(notTested).toMatch(/not[ _]tested/i);
    for (const nothingRecorded of [toTest, cleared]) {
      expect(nothingRecorded).toMatch(/to[ _]test/i);
      expect(nothingRecorded).not.toMatch(/\b(pass|fail)(ed)?\b|not[ _]tested|re-?test/i);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC21 TP-063: release show --passed-keys and --failed-keys', () => {
  it('prints the keys alone, comma-separated and in number order, re-tests with the failed', async () => {
    // Served by audience, so neither the served order nor the alphabetical one is number order.
    const contents: Partial<Contents> = {
      audiences: [{ id: SHOPPERS, name: 'Shoppers' }, { id: STAFF, name: 'Staff' }],
      testing: releaseTesting({ toTest: 1, passed: 3, failed: 1, retest: 1, notTested: 1 }),
      issues: [
        releaseIssue({ key: 'ACME-10', audienceId: SHOPPERS, status: DONE, testState: 'PASSED', verdict: testVerdictSummary({ id: 'ck-1' }) }),
        releaseIssue({
          key: 'ACME-11',
          audienceId: SHOPPERS,
          status: WORKING,
          testState: 'FAILED',
          verdict: testVerdictSummary({ id: 'ck-2', result: 'FAIL', note: 'The total is wrong.' }),
        }),
        releaseIssue({ key: 'ACME-9', audienceId: STAFF, status: DONE, testState: 'PASSED', verdict: testVerdictSummary({ id: 'ck-3' }) }),
        releaseIssue({
          key: 'ACME-4',
          status: DONE,
          testState: 'RETEST',
          verdict: testVerdictSummary({ id: 'ck-4', result: 'FAIL', note: 'Two emails arrived.' }),
        }),
        releaseIssue({
          key: 'ACME-5',
          status: DONE,
          testState: 'NOT_TESTED',
          verdict: testVerdictSummary({ id: 'ck-5', result: 'NOT_TESTED', checked: null, note: 'No sandbox card.' }),
        }),
        releaseIssue({
          key: 'ACME-2',
          status: DONE,
          testState: 'PASSED',
          verdict: testVerdictSummary({ id: 'ck-6' }),
          tasks: [{ key: 'ACME-3', title: 'Store the card token', type: issueType({ id: 'it-3', name: 'Task' }) }],
        }),
        releaseIssue({ key: 'ACME-6', status: DONE }),
      ],
    };

    const passed = recorder();
    const first = cutRelease(contents);
    expect(await mainWith(['release', 'show', 'Backend', '2.4', '--passed-keys'], passed, first.fetch), passed.stderr)
      .toBe(EXIT.ok);
    expect(passed.stdout.trim()).toMatch(/^ACME-2, *ACME-9, *ACME-10$/);

    const failed = recorder();
    const second = cutRelease(contents);
    expect(await mainWith(['release', 'show', 'Backend', '2.4', '--failed-keys'], failed, second.fetch), failed.stderr)
      .toBe(EXIT.ok);
    expect(failed.stdout.trim()).toMatch(/^ACME-4, *ACME-11$/);

    expect([...writes(first), ...writes(second)]).toHaveLength(0);
  });
});

describe('AC21 TP-064: release area --start', () => {
  it('sends started with the area\'s owner and name as they are', async () => {
    const areas: Partial<Contents> = {
      areas: [{ id: CHECKOUT, name: 'Checkout' }, { id: PAYMENTS, name: 'Payments' }],
      releaseAreas: [
        releaseArea({ areaId: CHECKOUT, part: 1, name: 'Sign-in' }),
        releaseArea({ areaId: PAYMENTS, part: 1, owner: NORA }),
      ],
    };

    // Nobody owns it: the body says so, and the server makes the caller its owner.
    const unowned = recorder();
    const first = cutRelease(areas, {
      'PUT /releases/rl-1/areas': {
        status: 200,
        body: releaseArea({
          areaId: CHECKOUT, part: 1, name: 'Sign-in', owner: MILO, startedAt: CUT_AT, testState: 'IN_TEST',
        }),
      },
    });
    expect(await mainWith(
      ['release', 'area', 'Backend', '2.4', '--area', 'Checkout', '--part', '1', '--start'],
      unowned,
      first.fetch,
    ), unowned.stderr).toBe(EXIT.ok);

    expect(bodyOf(first, '/releases/rl-1/areas')).toEqual({
      areaId: CHECKOUT, part: 1, ownerId: null, name: 'Sign-in', started: true,
    });
    expect(first.write('/releases/rl-1/areas').method).toBe('PUT');
    expect(writes(first)).toHaveLength(1);
    expect(unowned.stdout).toContain('Milo Tester');

    const owned = recorder();
    const second = cutRelease(areas, {
      'PUT /releases/rl-1/areas': {
        status: 200,
        body: releaseArea({ areaId: PAYMENTS, part: 1, owner: NORA, startedAt: CUT_AT, testState: 'IN_TEST' }),
      },
    });
    expect(await mainWith(
      ['release', 'area', 'Backend', '2.4', '--area', 'Payments', '--part', '1', '--start'],
      owned,
      second.fetch,
    ), owned.stderr).toBe(EXIT.ok);

    expect(bodyOf(second, '/releases/rl-1/areas')).toEqual({
      areaId: PAYMENTS,
      part: 1,
      ownerId: 'b1000000-0000-4000-8000-000000000003',
      name: null,
      started: true,
    });
    expect(writes(second)).toHaveLength(1);
  });
});

describe('AC21 TP-065: issue edit --must-test and --no-must-test', () => {
  it('sends mustTest true or false, and nothing about it when neither is given', async () => {
    const edit = async (flags: readonly string[], mustTest: boolean): Promise<unknown> => {
      const out = recorder();
      const stub = api({
        'GET /projects': { status: 200, body: [PROJECT] },
        'PATCH /issues/ACME-124': { status: 200, body: issue({ mustTest }) },
      });

      expect(await mainWith(['issue', 'edit', 'ACME-124', ...flags], out, stub.fetch), out.stderr).toBe(EXIT.ok);

      expect(writes(stub)).toHaveLength(1);
      expect(stub.write('/issues/ACME-124').method).toBe('PATCH');
      return bodyOf(stub, '/issues/ACME-124');
    };

    expect(await edit(['--must-test'], true)).toEqual({ mustTest: true });
    expect(await edit(['--no-must-test'], false)).toEqual({ mustTest: false });
    expect(await edit(['--summary', 'Sign-out ends the session.'], false))
      .toEqual({ summary: 'Sign-out ends the session.' });
  });
});
