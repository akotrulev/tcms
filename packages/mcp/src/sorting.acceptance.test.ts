/**
 * Acceptance tests for issue sorting over MCP — AC5 and the surface spec
 * (`docs/specs/2026-12-20-issue-sorting-design.md`, `## API surface`), rows TP-079 and TP-080 of
 * `docs/test-plans/040-issue-sorting.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  dimension,
  issue,
  permissions,
  projectWorkflow,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000001';
const CHECKOUT = 'a4000000-0000-4000-8000-000000000002';
const INTERNAL = 'a4000000-0000-4000-8000-000000000003';
const OPERATOR = 'a4000000-0000-4000-8000-000000000004';

function value(id: string, name: string) {
  return { id, parentId: null, name, path: name, color: null };
}

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [value(PAYMENTS, 'Payments'), value(CHECKOUT, 'Checkout')],
  }),
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a2',
    key: 'audience',
    name: 'Audience',
    appliesTo: 'ISSUE',
    values: [value(INTERNAL, 'Internal'), value(OPERATOR, 'Operator facing')],
  }),
];

const BATCH = {
  areas: ['Payments', 'Checkout'],
  proposedAreas: ['Refunds'],
  audiences: ['Internal', 'Operator facing'],
  stacks: ['Backend'],
  remaining: 3,
  issues: [{
    key: 'ACME-124',
    revision: 'rev-7',
    type: 'Story',
    title: 'Refund twice',
    acceptanceCriteria: [],
    pullRequestTitles: [],
    fillable: ['AREA', 'AUDIENCE', 'STACK', 'SUMMARY'],
  }],
};

const OUTCOME = {
  results: [{
    key: 'ACME-124',
    set: ['AUDIENCE', 'SUMMARY'],
    proposedArea: 'Exports',
    skipped: [{ field: 'STACK', reason: 'unknown-value' }],
  }],
};

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /workflow': { status: 200, body: projectWorkflow() },
    'POST /issues': { status: 201, body: issue() },
    'PATCH /issues/ACME-124': { status: 200, body: issue() },
    'POST /sorting/take': { status: 200, body: BATCH },
    'POST /sorting/apply': { status: 200, body: OUTCOME },
    ...extra,
  }));
}

async function connect(stub: Api): Promise<Client> {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  return client;
}

async function call(stub: Api, name: string, input: Record<string, unknown>) {
  const client = await connect(stub);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  return { failed: result.isError === true, text: JSON.stringify(result.content) };
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function bodyOf(stub: Api, suffix: string): unknown {
  return JSON.parse(stub.write(suffix).body ?? 'null');
}

describe('AC5 TP-079: tcms_write_issue takes area, audience and summary by name', () => {
  it('declares them by name and takes no id', async () => {
    const { tools } = await (await connect(routes())).listTools();
    const properties = tools.find((tool) => tool.name === 'tcms_write_issue')?.inputSchema.properties;

    expect(Object.keys(properties ?? {})).toEqual(expect.arrayContaining(['area', 'audience', 'summary']));
    expect(properties).not.toHaveProperty('areaId');
    expect(properties).not.toHaveProperty('audienceId');
  });

  it('create sends the ids of the named area and audience, and the summary', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_issue', {
      action: 'create',
      typeName: 'Story',
      title: 'Refund twice',
      area: 'Payments',
      audience: 'Operator facing',
      summary: 'Refunds are no longer paid twice.',
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/issues')).toEqual({
      projectId: 'p-1',
      typeId: 'it-1',
      title: 'Refund twice',
      areaId: PAYMENTS,
      audienceId: OPERATOR,
      summary: 'Refunds are no longer paid twice.',
    });
  });

  it('update PATCHes only what was named, whatever the case of a name', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_issue', {
      action: 'update',
      issue: 'ACME-124',
      area: 'checkout',
      audience: 'INTERNAL',
      summary: 'The basket keeps its items.',
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/issues/ACME-124')).toEqual({
      areaId: CHECKOUT,
      audienceId: INTERNAL,
      summary: 'The basket keeps its items.',
    });
  });

  it.each([
    ['create', 'area', 'Billing', ['Payments', 'Checkout']],
    ['create', 'audience', 'Everyone', ['Internal', 'Operator facing']],
    ['update', 'area', 'Billing', ['Payments', 'Checkout']],
    ['update', 'audience', 'Everyone', ['Internal', 'Operator facing']],
  ])('%s refuses an unknown %s name with the list, writing nothing', async (action, field, wrong, offered) => {
    const stub = routes();
    const target = action === 'create' ? { typeName: 'Story', title: 'x' } : { issue: 'ACME-124' };

    const result = await call(stub, 'tcms_write_issue', { action, ...target, [field]: wrong });

    expect(result.failed).toBe(true);
    expect(result.text).toContain(wrong);
    for (const name of offered) expect(result.text).toContain(name);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC5 TP-079: tcms_write_sorting, the surface spec\'s take and apply', () => {
  it('is listed as a write tool that removes nothing, with the two actions', async () => {
    const { tools } = await (await connect(routes())).listTools();
    const tool = tools.find((candidate) => candidate.name === 'tcms_write_sorting');

    expect(tool).toBeDefined();
    expect(tool?.annotations?.readOnlyHint).toBe(false);
    expect(tool?.annotations?.destructiveHint).toBe(false);
    expect((tool?.inputSchema.properties?.['action'] as { enum?: string[] } | undefined)?.enum)
      .toEqual(['take', 'apply']);
  });

  it('is not listed for a credential without issue:write', async () => {
    const stub = routes({ '/me/permissions': { status: 200, body: permissions(['project:read']) } });

    const { tools } = await (await connect(stub)).listTools();

    expect(tools.map((tool) => tool.name)).not.toContain('tcms_write_sorting');
  });

  it('take posts the limit to this project and answers the batch with its names', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_sorting', { action: 'take', limit: 5 });

    expect(result.failed, result.text).toBe(false);
    expect(stub.write('/sorting/take').path).toBe('/api/v1/projects/p-1/sorting/take');
    expect(bodyOf(stub, '/sorting/take')).toEqual({ limit: 5 });
    for (const name of ['ACME-124', 'rev-7', 'Payments', 'Refunds', 'Operator facing', 'Backend']) {
      expect(result.text).toContain(name);
    }
  });

  it('take with no limit leaves the server its default', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_write_sorting', { action: 'take' });

    expect(result.failed, result.text).toBe(false);
    expect([{}, { limit: 20 }]).toContainEqual(bodyOf(stub, '/sorting/take'));
  });

  it('apply passes names through unresolved and answers what was set, proposed and skipped', async () => {
    const stub = routes();
    const results = [{
      key: 'ACME-124',
      revision: 'rev-7',
      area: 'Exports',
      audience: 'Operator facing',
      stack: 'Mobile',
      summary: 'Refunds are no longer paid twice.',
    }];

    const result = await call(stub, 'tcms_write_sorting', { action: 'apply', results });

    expect(result.failed, result.text).toBe(false);
    expect(stub.write('/sorting/apply').path).toBe('/api/v1/projects/p-1/sorting/apply');
    expect(bodyOf(stub, '/sorting/apply')).toEqual({
      results: [{
        key: 'ACME-124',
        revision: 'rev-7',
        area: 'Exports',
        audience: 'Operator facing',
        stack: 'Mobile',
        summary: 'Refunds are no longer paid twice.',
      }],
    });
    for (const word of ['AUDIENCE', 'SUMMARY', 'Exports', 'unknown-value']) {
      expect(result.text).toContain(word);
    }
  });
});

describe('AC7 TP-080: no confirm action is offered', () => {
  it('no tool is named for confirming and no action of any tool confirms', async () => {
    const { tools } = await (await connect(routes())).listTools();
    const actions = tools.flatMap(
      (tool) => (tool.inputSchema.properties?.['action'] as { enum?: string[] } | undefined)?.enum ?? [],
    );

    expect(tools.map((tool) => tool.name).filter((name) => /confirm/i.test(name))).toEqual([]);
    expect(actions.filter((action) => /confirm/i.test(action))).toEqual([]);
  });

  it.each(['tcms_write_sorting', 'tcms_write_issue'])('%s refuses action confirm and writes nothing', async (name) => {
    const stub = routes();

    const result = await call(stub, name, { action: 'confirm', issue: 'ACME-124' });

    expect(result.failed).toBe(true);
    expect(writes(stub)).toHaveLength(0);
  });
});
