/**
 * Acceptance tests for issue needs over MCP — AC2, AC15 and the surface spec
 * (`docs/specs/2026-12-20-issues-that-ship-together-design.md`, `## API surface`, "Consumers";
 * `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`), rows TP-046 to TP-048 of
 * `docs/test-plans/042-issues-that-ship-together.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected values are literals.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { ElicitRequestSchema } from '@modelcontextprotocol/sdk/types.js';
import { describe, expect, it } from 'vitest';

import { issue, needLink } from '../../client/src/test/fixtures.js';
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

const API_END = needLink({
  key: 'ACME-125',
  title: 'Remember the session',
  stack: { id: 'a5000000-0000-4000-8000-000000000001', name: 'Backend' },
  version: '2.5',
});
const PUSH_END = needLink({
  key: 'ACME-130',
  title: 'Show the signed-in name',
  stack: { id: 'a5000000-0000-4000-8000-000000000003', name: 'Mobile' },
  version: '1.4',
  behind: true,
});

const NEED = { action: 'need', issue: 'ACME-124', needs: 'ACME-125' };
const UNNEED = { action: 'unneed', issue: 'ACME-124', needs: 'ACME-125' };

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /issues/ACME-124': { status: 200, body: issue({ needs: [API_END], neededBy: [PUSH_END] }) },
    'PUT /issues/ACME-124/needs/ACME-125': { status: 200, body: issue({ needs: [API_END] }) },
    'DELETE /issues/ACME-124/needs/ACME-125': { status: 200, body: issue() },
    ...extra,
  }));
}

/** A host that cannot ask a person anything: it declares no elicitation. */
async function connect(stub: Api): Promise<Client> {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  return client;
}

/** A host that can ask, whose person says yes. `asked` collects the questions. */
async function connectAsking(stub: Api, asked: string[]): Promise<Client> {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: { elicitation: {} } });
  client.setRequestHandler(ElicitRequestSchema, (request) => {
    asked.push(request.params.message);
    return { action: 'accept' as const, content: { confirm: true } };
  });
  await Promise.all([
    buildServer(session).connect(serverSide as Parameters<ReturnType<typeof buildServer>['connect']>[0]),
    client.connect(clientSide as Parameters<typeof client.connect>[0]),
  ]);
  return client;
}

async function call(client: Client, stub: Api, name: string, input: Record<string, unknown>) {
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  return {
    failed: result.isError === true,
    text: JSON.stringify(result.content),
    data: (result.structuredContent as { data?: Record<string, unknown> } | undefined)?.data,
  };
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function sent(stub: Api) {
  return writes(stub).map((request) => [request.method, request.path]);
}

describe('AC2 TP-046: tcms_write_issue need and unneed', () => {
  it('adds without asking, removes after a yes, and removes nothing from a host that cannot ask', async () => {
    const asked: string[] = [];
    const stub = routes();
    const client = await connectAsking(stub, asked);

    const added = await call(client, stub, 'tcms_write_issue', NEED);

    expect(added.failed, added.text).toBe(false);
    expect(asked).toEqual([]);
    expect(sent(stub)).toEqual([['PUT', '/api/v1/issues/ACME-124/needs/ACME-125']]);

    const removed = await call(client, stub, 'tcms_write_issue', UNNEED);

    expect(removed.failed, removed.text).toBe(false);
    expect(asked).toHaveLength(1);
    expect(sent(stub)).toEqual([
      ['PUT', '/api/v1/issues/ACME-124/needs/ACME-125'],
      ['DELETE', '/api/v1/issues/ACME-124/needs/ACME-125'],
    ]);

    const mute = routes();
    const refused = await call(await connect(mute), mute, 'tcms_write_issue', UNNEED);

    expect(refused.failed, refused.text).toBe(true);
    expect(refused.text).toContain('cannot ask for confirmation');
    expect(writes(mute)).toHaveLength(0);
  });
});

describe('AC2 TP-047: tcms_read_issue shows both lists', () => {
  it('answers what the issue needs and what needs it, with where each stands', async () => {
    const stub = routes();

    const result = await call(await connect(stub), stub, 'tcms_read_issue', { issue: 'ACME-124' });

    expect(result.failed, result.text).toBe(false);
    expect(result.data).toMatchObject({
      needs: [{ key: 'ACME-125', title: 'Remember the session', stage: 'OPEN', version: '2.5', behind: false }],
      neededBy: [{ key: 'ACME-130', title: 'Show the signed-in name', stage: 'OPEN', version: '1.4', behind: true }],
    });
    expect(result.text).toContain('Backend');
    expect(result.text).toContain('Mobile');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-048: MCP offers no cut action', () => {
  it('lists need and unneed and no cut, even to a token holding release:cut', async () => {
    const stub = routes({
      '/me/permissions': { status: 200, body: permissions([...AGENT_KEYS, 'release:cut']) },
    });
    const client = await connect(stub);
    const { tools } = await client.listTools();
    const actionsOf = (tool: (typeof tools)[number]): string[] =>
      (tool.inputSchema.properties?.['action'] as { enum?: string[] } | undefined)?.enum ?? [];

    const issueWrites = tools.find((tool) => tool.name === 'tcms_write_issue');
    expect(issueWrites && actionsOf(issueWrites)).toEqual(expect.arrayContaining(['need', 'unneed']));
    // A whole word: "execute" holds the letters too.
    expect(tools.map((tool) => tool.name).filter((name) => /(^|_)cut(_|$)/.test(name))).toEqual([]);
    expect(tools.flatMap(actionsOf).filter((action) => /(^|-)cut(-|$)/.test(action))).toEqual([]);
    // Nor an argument that would make another action cut.
    const offered = tools.flatMap((tool) => Object.keys(tool.inputSchema.properties ?? {}));
    expect(offered.filter((name) => /^(also|acknowledgedNeeds|acceptUnmet)$/.test(name))).toEqual([]);

    const result = await call(client, stub, 'tcms_write_release', { action: 'cut', stack: 'Frontend' });

    expect(result.failed, result.text).toBe(true);
    expect(writes(stub)).toHaveLength(0);
  });
});
