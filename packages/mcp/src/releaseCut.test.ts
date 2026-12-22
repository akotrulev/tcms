/**
 * The branches of the release contents read and the two release arms (plan 041 T1) beside the
 * acceptance tests.
 */
import { describe, expect, it } from 'vitest';

import {
  dimension,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { TOOLS } from './tools.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });

const CONTENTS = releaseContents({
  status: 'CUT',
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO })],
  issues: [
    releaseIssue({ key: 'ACME-1', areaId: CHECKOUT }),
    releaseIssue({ key: 'ACME-2', areaId: CHECKOUT, part: 2 }),
    releaseIssue({ key: 'ACME-3' }),
  ],
});

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /stacks': { status: 200, body: [stack()] },
    'GET /releases': { status: 200, body: [releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })] },
    'GET /releases/rl-1/contents': { status: 200, body: CONTENTS },
    'GET /classification': {
      status: 200,
      body: [dimension({
        id: 'a4000000-0000-4000-8000-0000000000a1',
        key: 'area',
        name: 'Area',
        appliesTo: 'BOTH',
        values: [{ id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null }],
      })],
    },
    'GET /members': { status: 200, body: [MILO] },
    'PUT /releases/rl-1/areas': { status: 200, body: releaseArea({ areaId: CHECKOUT }) },
    ...extra,
  }));
}

const tool = (name: string) => TOOLS.find((candidate) => candidate.name === name)!;

async function run(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  return withApi(stub, () => tool(name).run({ ...session, callId: 'mcp-7' }, input));
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const bodyOf = (stub: Api) => JSON.parse(writes(stub)[0]?.body ?? 'null') as unknown;

interface Answered {
  audiences: { audience: string | null; issueCount: number; areas: Record<string, unknown>[] }[];
  total: number;
  hasMore: boolean;
}

describe('tcms_read_release contents', () => {
  const read = { stack: 'Backend', version: '2.4', contents: true };

  it('pages the issues in page order and keeps the counts of the whole release', async () => {
    const answer = await run(routes(), 'tcms_read_release', { ...read, size: 1, page: 1 }) as Answered;

    expect(answer.total).toBe(3);
    expect(answer.hasMore).toBe(true);
    expect(answer.audiences).toEqual([{
      audience: null,
      issueCount: 3,
      areas: [expect.objectContaining({
        area: 'Checkout', part: 2, parts: 2, owner: null, issueCount: 1,
        issues: [expect.objectContaining({ key: 'ACME-2' })],
      })],
    }]);
  });

  it('lists no audience for a page past the end', async () => {
    const answer = await run(routes(), 'tcms_read_release', { ...read, page: 9 }) as Answered;

    expect(answer.audiences).toEqual([]);
  });

  it.each([
    ['contents without a stack', { contents: true }, /need a `stack`/],
    ['contents with readiness', { ...read, readiness: true }, /one per call/],
  ])('refuses %s', async (_what, input, said) => {
    await expect(run(routes(), 'tcms_read_release', input)).rejects.toThrow(said);
  });
});

describe('tcms_write_release set-area and move-part', () => {
  const area = { action: 'set-area', stack: 'Backend', release: '2.4', area: 'Checkout', part: 1 };

  it.each([
    ['keeps the name when only the owner is given', { owner: 'milo@acme.test' }, { ownerId: MILO.id, name: 'Card flows' }],
    ['keeps the owner when only the name is given', { name: 'Vouchers' }, { ownerId: MILO.id, name: 'Vouchers' }],
    ['clears with null', { owner: null, name: null }, { ownerId: null, name: null }],
    ['clears with `none` and an empty name', { owner: 'none', name: '' }, { ownerId: null, name: null }],
  ])('%s', async (_what, change, expected) => {
    const stub = routes();

    await run(stub, 'tcms_write_release', { ...area, ...change });

    expect(bodyOf(stub)).toEqual({ areaId: CHECKOUT, part: 1, ...expected });
  });

  it('sends a null area without reading the classification', async () => {
    const stub = routes();

    await run(stub, 'tcms_write_release', { ...area, area: null, owner: null, name: 'Rest' });

    expect(bodyOf(stub)).toEqual({ areaId: null, part: 1, ownerId: null, name: 'Rest' });
    expect(stub.sent.some((request) => request.path.endsWith('/classification'))).toBe(false);
  });

  it.each([
    ['no release', { ...area, release: undefined, owner: null }, /'release' is required/],
    ['no area', { action: 'set-area', stack: 'Backend', release: '2.4', part: 1, owner: null }, /'area' is required/],
    ['no part', { ...area, part: undefined, owner: null }, /'part' is required/],
    ['a part below one', { ...area, part: 0, owner: null }, /'part' is required/],
    ['nothing to set', area, /Give 'owner', 'name' or both/],
    ['an unknown area', { ...area, area: 'Nope', owner: null }, /It has: Checkout/],
    ['an unknown owner', { ...area, owner: 'Nobody Here' }, /It has: Milo Tester/],
    ['move-part without an issue', { action: 'move-part', stack: 'Backend', release: '2.4', part: 2 }, /'issue' is required/],
  ])('refuses %s and writes nothing', async (_what, input, said) => {
    const stub = routes();

    await expect(run(stub, 'tcms_write_release', input as Record<string, unknown>)).rejects.toThrow(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('answers a move with where the issue landed, not the whole release', async () => {
    const stub = routes({ 'PUT /releases/rl-1/issues/acme-2/part': { status: 200, body: CONTENTS } });

    const answer = await run(stub, 'tcms_write_release', {
      action: 'move-part', stack: 'Backend', release: '2.4', issue: 'acme-2', part: 2,
    });

    expect(answer).toEqual({ stack: 'Backend', version: '2.4', issue: 'ACME-2', area: 'Checkout', part: 2 });
  });

  it('keeps both descriptions inside the 2KB a host shows', () => {
    for (const name of ['tcms_read_release', 'tcms_write_release']) {
      expect(Buffer.byteLength(tool(name).description), name).toBeLessThanOrEqual(2048);
    }
  });
});
