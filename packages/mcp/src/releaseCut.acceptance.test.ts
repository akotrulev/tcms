/**
 * Acceptance tests for a cut release over MCP — AC15 and the surface spec
 * (`docs/specs/2026-12-20-cut-a-release-design.md`, `## API surface`, "Consumers";
 * `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`), rows TP-038 to TP-041 of
 * `docs/test-plans/041-cut-a-release.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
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
import { buildServer } from './server.js';
import {
  AGENT_KEYS,
  agentRoutes,
  api,
  permissions,
  sessionWith,
  withApi,
  type Answer,
  type Api,
} from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const SHOPPERS = 'a4000000-0000-4000-8000-000000000003';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';

const CUT_CONTENTS = releaseContents({
  status: 'CUT',
  cutAt: CUT_AT,
  cutBy: MARA,
  audiences: [{ id: SHOPPERS, name: 'Shoppers' }],
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO })],
  issues: [
    releaseIssue({
      key: 'ACME-101',
      title: 'Saved cards',
      areaId: CHECKOUT,
      audienceId: SHOPPERS,
      summary: 'Pay with a saved card.',
      tasks: [{ key: 'ACME-102', title: 'Store the card token', type: issueType({ id: 'it-3', name: 'Task' }) }],
    }),
  ],
});

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null }],
  }),
];

/** Backend with `2.4` cut and `2.5` open. */
function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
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
    'GET /members': { status: 200, body: [MARA, MILO] },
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

describe('AC15 TP-038: tcms_read_release returns the contents', () => {
  it('answers a cut release with its issues, audiences, areas, parts and owners', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_read_release', { stack: 'Backend', version: '2.4', contents: true });

    expect(result.failed, result.text).toBe(false);
    for (const said of [
      'ACME-101', 'ACME-102', 'Saved cards', 'Pay with a saved card.', 'Shoppers', 'Checkout',
      'Card flows', 'Milo Tester',
    ]) expect(result.text).toContain(said);
    expect(stub.sent.map((request) => request.path)).toContain('/api/v1/releases/rl-1/contents');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-039: tcms_write_release set-area', () => {
  it('sends the area by id, the part, the owner by id and the name', async () => {
    const stub = routes({
      'PUT /releases/rl-1/areas': {
        status: 200,
        body: releaseArea({ areaId: CHECKOUT, part: 1, name: 'Voucher flows', owner: MILO }),
      },
    });

    const result = await call(stub, 'tcms_write_release', {
      action: 'set-area',
      stack: 'Backend',
      release: '2.4',
      area: 'Checkout',
      part: 1,
      owner: 'Milo Tester',
      name: 'Voucher flows',
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/releases/rl-1/areas')).toEqual({
      areaId: CHECKOUT,
      part: 1,
      ownerId: 'b1000000-0000-4000-8000-000000000002',
      name: 'Voucher flows',
    });
    expect(stub.write('/releases/rl-1/areas').method).toBe('PUT');
    expect(writes(stub)).toHaveLength(1);
  });
});

describe('AC15 TP-040: tcms_write_release move-part', () => {
  it('sends the part for the issue named', async () => {
    const stub = routes({
      'PUT /releases/rl-1/issues/ACME-101/part': { status: 200, body: CUT_CONTENTS },
    });

    const result = await call(stub, 'tcms_write_release', {
      action: 'move-part',
      stack: 'Backend',
      release: '2.4',
      issue: 'ACME-101',
      part: 2,
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/releases/rl-1/issues/ACME-101/part')).toEqual({ part: 2 });
    expect(stub.write('/part').method).toBe('PUT');
    expect(writes(stub)).toHaveLength(1);
  });
});

describe('AC15 TP-041: MCP offers no cut action', () => {
  it('lists set-area and move-part and no cut, even to a token holding release:cut', async () => {
    const stub = routes({
      '/me/permissions': { status: 200, body: permissions([...AGENT_KEYS, 'release:cut']) },
    });
    const { tools } = await (await connect(stub)).listTools();
    const actionsOf = (tool: (typeof tools)[number]): string[] =>
      (tool.inputSchema.properties?.['action'] as { enum?: string[] } | undefined)?.enum ?? [];

    const releaseWrites = tools.find((tool) => tool.name === 'tcms_write_release');
    expect(releaseWrites && actionsOf(releaseWrites))
      .toEqual(expect.arrayContaining(['update', 'set-area', 'move-part']));
    // A whole word: "execute" holds the letters too.
    expect(tools.map((tool) => tool.name).filter((name) => /(^|_)cut(_|$)/.test(name))).toEqual([]);
    expect(tools.flatMap(actionsOf).filter((action) => /(^|-)cut(-|$)/.test(action))).toEqual([]);

    const result = await call(stub, 'tcms_write_release', { action: 'cut', stack: 'Backend' });

    expect(result.failed, result.text).toBe(true);
    expect(writes(stub)).toHaveLength(0);
  });
});
