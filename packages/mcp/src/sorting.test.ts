/** Plan 040 T1: the branches of the sorting inputs and the sorting tool that Q5's tests leave. */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import { dimension, issue } from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000001';

const SORTED = issue({
  area: { id: PAYMENTS, name: 'Payments' },
  audience: null,
  summary: 'Refunds are no longer paid twice.',
  suggested: ['AREA', 'SUMMARY'],
});

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /classification': {
      status: 200,
      body: [dimension({
        key: 'area',
        values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
      })],
    },
    'PATCH /issues/ACME-124': { status: 200, body: issue() },
    'GET /issues/ACME-124': { status: 200, body: SORTED },
    'POST /sorting/apply': { status: 200, body: { results: [] } },
    ...extra,
  }));
}

async function call(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  return { failed: result.isError === true, text: JSON.stringify(result.content) };
}

const bodyOf = (stub: Api, suffix: string): unknown => JSON.parse(stub.write(suffix).body ?? 'null');

describe('tcms_write_issue', () => {
  it('clears with null, and reads no classification to do it', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_issue', {
      action: 'update', issue: 'ACME-124', area: null, audience: null, summary: null,
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/issues/ACME-124')).toEqual({ areaId: null, audienceId: null, summary: null });
    expect(stub.sent.some((request) => request.path.endsWith('/classification'))).toBe(false);
  });
});

describe('tcms_read_issue', () => {
  it('answers the names and which of them are suggested', async () => {
    const result = await call(routes(), 'tcms_read_issue', { issue: 'ACME-124' });

    expect(result.failed, result.text).toBe(false);
    const answer = JSON.parse((JSON.parse(result.text) as { text: string }[])[0]!.text) as Record<string, unknown>;
    expect(JSON.stringify(answer)).not.toContain(PAYMENTS);
    expect(result.text).toContain('Payments');
    expect(result.text).toContain('SUMMARY');
  });
});

describe('tcms_write_sorting', () => {
  it('leaves null answers out of apply', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_sorting', {
      action: 'apply', results: [{ key: 'ACME-124', area: null, summary: 'One line.' }],
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/sorting/apply')).toEqual({ results: [{ key: 'ACME-124', summary: 'One line.' }] });
  });

  it.each([
    ['no results', { action: 'apply' }, 'results'],
    ['an empty list', { action: 'apply', results: [] }, 'results'],
    ['21 answers', { action: 'apply', results: Array.from({ length: 21 }, () => ({ key: 'ACME-1' })) }, 'results'],
    ['an answer that is no object', { action: 'apply', results: ['ACME-124'] }, 'results[0]'],
    ['an answer with no key', { action: 'apply', results: [{ summary: 'x' }] }, 'results[0].key'],
    ['an id field', { action: 'apply', results: [{ key: 'ACME-124', areaId: PAYMENTS }] }, 'results[0].areaId'],
    ['a number for a name', { action: 'apply', results: [{ key: 'ACME-124', area: 3 }] }, 'results[0].area'],
    ['a limit of 0', { action: 'take', limit: 0 }, 'limit'],
    ['a limit of 21', { action: 'take', limit: 21 }, 'limit'],
    ['half an issue', { action: 'take', limit: 1.5 }, 'limit'],
    ['an unknown action', { action: 'confirm' }, 'confirm'],
  ])('refuses %s, sending nothing', async (_what, input, named) => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_sorting', input);

    expect(result.failed).toBe(true);
    expect(result.text).toContain(named);
    expect(stub.sent.filter((request) => request.method !== 'GET')).toHaveLength(0);
  });
});
