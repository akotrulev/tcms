/**
 * Acceptance tests for story refinement proposals over MCP — AC22's MCP half and AC5's tool half of
 * `docs/specs/2026-12-20-story-refinement-design.md` (and `## API surface`, "Consumers", "Shared
 * schemas"), rows TP-063 to TP-066 of `docs/test-plans/048-story-refinement-proposals.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals. The tools take `issue` (the key) with `view`, or with
 * `action: propose` and the members of `RefinementInput`. An answer is matched by what it holds, not
 * by how it is wrapped.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  issueType,
  refinement,
  refinementAllowedType,
  refinementItem,
  refinementMaterial,
  refinementMaterialChild,
  refinementMaterialComment,
  refinementMaterialPage,
  refinementMaterialParent,
  refinementOutcome,
  refinementOutcomeItem,
  refinementRound,
  stackRef,
  userRef,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const PATH = '/issues/ACME-124/refinement';
const PROPOSAL = 'a8000000-0000-4000-8000-000000000001';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes(extra));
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
  const content = result.content as { type: string; text?: string }[];
  return { failed: result.isError === true, text: content[0]?.text ?? '' };
}

/** Calls a tool that must succeed, and answers what it said. */
async function answerOf(stub: Api, name: string, input: Record<string, unknown>) {
  const result = await call(stub, name, input);
  expect(result.failed, result.text).toBe(false);
  return { text: result.text, values: valuesOf(JSON.parse(result.text)) };
}

/** Every value of a tool's answer, however deep. */
function valuesOf(value: unknown): unknown[] {
  const below = value !== null && typeof value === 'object' ? Object.values(value).flatMap(valuesOf) : [];
  return [value, ...below];
}

/** The answer's first object holding `member`. */
function holding(values: unknown[], member: string): unknown {
  const found = values.find((value) => value !== null && typeof value === 'object' && member in value);
  expect(found, `nothing in the answer holds '${member}'`).toBeDefined();
  return found;
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function readsOf(stub: Api, suffix: string) {
  return stub.sent.filter((request) => request.method === 'GET' && request.path.endsWith(suffix));
}

/** The tool's `inputSchema.properties.<name>.enum`, or nothing. */
function enumOf(tool: { inputSchema: { properties?: object | undefined } } | undefined, name: string): string[] {
  return (tool?.inputSchema.properties as Record<string, { enum?: string[] }> | undefined)?.[name]?.enum ?? [];
}

const NOTHING_STORED = /nothing (was |has been |is )?(stored|filed|saved)/i;

describe('tcms_read_refinement (story refinement design)', () => {
  it('AC22 TP-063: view proposal returns what waits and what was decided', async () => {
    const served = refinement({
      latest: refinementRound({
        proposalId: PROPOSAL,
        round: 2,
        summary: 'Sessions end on every device.',
        questions: ['How long does a session last?'],
        createdBy: MARA,
        byAssistant: true,
      }),
      waiting: [
        refinementItem({ id: 'a8000000-0000-4000-8000-000000000011', title: 'The session list shows every device' }),
        refinementItem({
          id: 'a8000000-0000-4000-8000-000000000012',
          kind: 'ISSUE',
          title: 'Revoke one session from the API',
          type: issueType({ id: 'a8000000-0000-4000-8000-0000000000a1', name: 'Sub-task', level: 'TASK' }),
          stack: stackRef({ name: 'Backend' }),
          criteria: ['A revoked session answers 401'],
        }),
      ],
      acceptedCount: 41,
      rejectedCount: 37,
      rejected: ['Sign in with a fingerprint'],
    });
    const stub = routes({ [`GET ${PATH}`]: { status: 200, body: served } });

    const answer = await answerOf(stub, 'tcms_read_refinement', { issue: 'ACME-124', view: 'proposal' });

    expect(holding(answer.values, 'acceptedCount')).toMatchObject({
      refinable: true,
      acceptedCount: 41,
      rejectedCount: 37,
      rejected: ['Sign in with a fingerprint'],
    });
    for (const value of [
      'Sessions end on every device.',
      'How long does a session last?',
      'The session list shows every device',
      'Revoke one session from the API',
      'Sub-task',
      'Backend',
      'A revoked session answers 401',
    ]) {
      expect(answer.values).toContain(value);
    }
    expect(readsOf(stub, PATH)).toHaveLength(1);
    expect(writes(stub)).toHaveLength(0);
  });

  it('AC22 AC13 TP-064: view material returns the material', async () => {
    const served = refinementMaterial({
      description: 'A shopper stays signed in between visits.',
      criteria: ['A session lasts thirty days'],
      comments: [
        refinementMaterialComment({ author: MARA, at: '2026-12-21T10:00:00Z', body: 'Sign-out ends every session.' }),
      ],
      parent: refinementMaterialParent({ title: 'Accounts', description: 'Everything about signing in.' }),
      children: [refinementMaterialChild({ stackName: 'Frontend', status: 'In progress' })],
      allowedTypes: [refinementAllowedType()],
      stacks: ['Backend', 'Frontend'],
      pages: [refinementMaterialPage({ id: 'a8000000-0000-4000-8000-0000000000c1', title: 'Sessions' })],
      accepted: ['A sign-out button is on every page'],
      rejected: ['Sign in with a fingerprint'],
      waiting: ['Revoke one session from the API'],
    });
    const stub = routes({ [`GET ${PATH}/material`]: { status: 200, body: served } });

    const answer = await answerOf(stub, 'tcms_read_refinement', { issue: 'ACME-124', view: 'material' });

    expect(holding(answer.values, 'allowedTypes')).toMatchObject(served);
    expect(readsOf(stub, `${PATH}/material`)).toHaveLength(1);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('tcms_write_refinement (story refinement design)', () => {
  const filing = {
    summary: 'Sessions end on every device.',
    questions: ['How long does a session last?'],
    criteria: ['The session list shows every device', 'A session lasts thirty days'],
    issues: [
      {
        ref: 'api',
        typeName: 'Sub-task',
        title: 'Revoke one session from the API',
        description: 'One endpoint per session.',
        stackName: 'Backend',
        criteria: ['A revoked session answers 401'],
      },
      {
        typeName: 'Sub-task',
        title: 'Show the session list',
        stackName: 'Frontend',
        needs: ['api', 'ACME-125'],
      },
      { typeName: 'Sub-task', title: 'Write the migration' },
    ],
  };

  it('AC5 TP-065: propose sends the filing as given and returns each item\'s outcome and skip reason', async () => {
    const items = [
      refinementOutcomeItem({ title: 'The session list shows every device' }),
      refinementOutcomeItem({ title: 'A session lasts thirty days', added: false, skipped: 'EXISTS' }),
      refinementOutcomeItem({ kind: 'ISSUE', title: 'Revoke one session from the API' }),
      refinementOutcomeItem({ kind: 'ISSUE', title: 'Show the session list', added: false, skipped: 'REJECTED_BEFORE' }),
      refinementOutcomeItem({ kind: 'ISSUE', title: 'Write the migration', added: false, skipped: 'STACK_REQUIRED' }),
    ];
    const stub = routes({
      [`POST ${PATH}`]: { status: 200, body: refinementOutcome({ proposalId: PROPOSAL, round: 2, items }) },
    });

    const answer = await answerOf(stub, 'tcms_write_refinement', { action: 'propose', issue: 'ACME-124', ...filing });

    expect(writes(stub)).toHaveLength(1);
    expect(stub.write(PATH).method).toBe('POST');
    expect(JSON.parse(stub.write(PATH).body ?? 'null')).toEqual(filing);
    expect(holding(answer.values, 'proposalId')).toMatchObject({ proposalId: PROPOSAL, round: 2 });
    for (const item of items) {
      expect(answer.values).toContainEqual(
        expect.objectContaining({
          kind: item.kind,
          title: item.title,
          added: item.added,
          ...(item.added ? {} : { skipped: item.skipped }),
        }),
      );
    }
    expect(answer.text).not.toMatch(NOTHING_STORED);
  });

  it('AC5 TP-065: propose says when nothing was stored', async () => {
    const stub = routes({
      [`POST ${PATH}`]: {
        status: 200,
        body: refinementOutcome({
          items: [refinementOutcomeItem({ title: 'A session lasts thirty days', added: false, skipped: 'EXISTS' })],
        }),
      },
    });

    const answer = await answerOf(stub, 'tcms_write_refinement', {
      action: 'propose',
      issue: 'ACME-124',
      criteria: ['A session lasts thirty days'],
    });

    expect(JSON.parse(stub.write(PATH).body ?? 'null')).toEqual({ criteria: ['A session lasts thirty days'] });
    expect(answer.values).toContainEqual(expect.objectContaining({ added: false, skipped: 'EXISTS' }));
    expect(answer.text).toMatch(NOTHING_STORED);
  });

  it('AC5 TP-065: its description says to file a proposal, not to create the issues', async () => {
    const { tools } = await (await connect(routes())).listTools();
    const description = tools.find((tool) => tool.name === 'tcms_write_refinement')?.description ?? '';

    expect(description).toMatch(/propos/i);
    expect(description).toMatch(/(\bnot\b|\bnever\b|rather than|instead of)[^.]{0,80}\bcreat/i);
  });
});

describe('the refinement tools decide nothing (story refinement design)', () => {
  it('AC5 AC6 TP-066: no tool accepts, rejects or asks for a proposal', async () => {
    const { tools } = await (await connect(routes())).listTools();

    expect(tools.map((tool) => tool.name).filter((name) => /refine/i.test(name)).sort())
      .toEqual(['tcms_read_refinement', 'tcms_write_refinement']);
    expect(enumOf(tools.find((tool) => tool.name === 'tcms_read_refinement'), 'view'))
      .toEqual(['proposal', 'material']);
    expect(enumOf(tools.find((tool) => tool.name === 'tcms_write_refinement'), 'action')).toEqual(['propose']);
    expect(tools.flatMap((tool) => enumOf(tool, 'action')).filter((action) => /refine/i.test(action))).toEqual([]);

    for (const action of ['accept', 'reject', 'request']) {
      const stub = routes();

      const result = await call(stub, 'tcms_write_refinement', { action, issue: 'ACME-124' });

      expect(result.failed, `${action}: ${result.text}`).toBe(true);
      expect(writes(stub), action).toHaveLength(0);
    }
  });
});
