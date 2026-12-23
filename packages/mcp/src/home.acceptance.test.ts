/**
 * Acceptance tests for Home over MCP — AC25 of `docs/specs/2026-12-20-what-happened-design.md` (and
 * `## API surface`, "Consumers": `tcms_read_home`, `tcms_write_digest`), the surface spec
 * `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`, row TP-106 of
 * `docs/test-plans/049-what-happened.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected values are literals. `tcms_read_home` takes `view`; `tcms_write_digest` takes the
 * contract's `body`, `periodFrom` and `periodTo` and writes to the session's project, as the other
 * writes do. An answer is matched by what it holds, not by how it is wrapped.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  aiShare,
  baseline,
  changeCounts,
  digest,
  doneItem,
  homeActivity,
  homeActor,
  homeIssue,
  needsYou,
  needsYouItem,
  permissions,
  projectAiShare,
} from '../../client/src/test/fixtures.js';
import { specMatrix } from '../../client/src/test/roleMatrix.js';
import { buildServer } from './server.js';
import { PROJECT, agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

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

/** A call that succeeded, parsed. */
async function answerOf(stub: Api, name: string, input: Record<string, unknown>): Promise<unknown> {
  const result = await call(stub, name, input);
  expect(result.failed, result.text).toBe(false);
  return JSON.parse(result.text);
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

/** The paths of Home's reads that were asked, in order. */
function homeReads(stub: Api): string[] {
  return stub.sent.flatMap((request) => /\/home\/[a-z-]+$/.exec(request.path)?.[0] ?? []);
}

/** Every value of a tool's answer, however deep. */
function valuesOf(value: unknown): unknown[] {
  const below = value !== null && typeof value === 'object' ? Object.values(value).flatMap(valuesOf) : [];
  return [value, ...below];
}

/** Every property name and every enum member of an input schema. */
function declared(schema: unknown): { names: string[]; members: string[] } {
  const objects = valuesOf(schema).filter(
    (value): value is Record<string, unknown> => value !== null && typeof value === 'object' && !Array.isArray(value),
  );
  return {
    names: objects.flatMap((each) => Object.keys((each['properties'] as object | undefined) ?? {})),
    members: objects.flatMap((each) => (Array.isArray(each['enum']) ? each['enum'].map(String) : [])),
  };
}

describe('AC25 TP-106: the home tools', () => {
  it('tcms_read_home returns each view from its own read', async () => {
    const counts = changeCounts({ ai: 3, people: 4, automatic: 1, percent: 38 });
    const stub = routes({
      'GET /home/needs-you': {
        status: 200,
        body: needsYou({
          items: [needsYouItem({
            kind: 'VERDICT_FAILED', owner: 'YOU', issueKey: 'OLB-4', title: 'Card limit ignores pending payments',
          })],
          total: 1,
        }),
      },
      'GET /home/activity': {
        status: 200,
        body: homeActivity({
          issues: [homeIssue({ issueKey: 'OLB-15', title: 'Payee search ignores accents' })],
          issuesTotal: 1,
          done: [doneItem({
            issueKey: 'OLB-5', title: 'Statement export keeps the sign',
            by: homeActor({ kind: 'ASSISTANT' }), withAi: true,
          })],
          doneTotal: 1,
          digests: [digest({ body: 'OLB-5 was finished with an assistant.' })],
        }),
      },
      'GET /home/ai-share': {
        status: 200,
        body: aiShare({
          last30Days: counts,
          projects: [projectAiShare({ projectKey: 'OLB', last30Days: counts, baseline: baseline({ day: 12 }) })],
        }),
      },
    });

    const waiting = JSON.stringify(await answerOf(stub, 'tcms_read_home', { view: 'needs_you' }));
    for (const held of ['OLB-4', 'Card limit ignores pending payments']) expect(waiting).toContain(held);
    expect(waiting).toMatch(/verdict[ _]failed/i);
    expect(waiting).toMatch(/"you"/i);
    expect(homeReads(stub)).toEqual(['/home/needs-you']);

    const activity = JSON.stringify(await answerOf(stub, 'tcms_read_home', { view: 'activity' }));
    for (const held of [
      'OLB-15',
      'Payee search ignores accents',
      'OLB-5',
      'Statement export keeps the sign',
      'OLB-5 was finished with an assistant.',
    ]) {
      expect(activity).toContain(held);
    }
    expect(activity).toMatch(/"assistant"/i);
    expect(homeReads(stub)).toEqual(['/home/needs-you', '/home/activity']);

    const share = await answerOf(stub, 'tcms_read_home', { view: 'ai_share' });
    expect(valuesOf(share)).toContainEqual(expect.objectContaining({ ai: 3, people: 4, automatic: 1, percent: 38 }));
    expect(valuesOf(share)).toContainEqual(expect.objectContaining({ day: 12 }));
    expect(JSON.stringify(share)).toContain('OLB');
    expect(homeReads(stub)).toEqual(['/home/needs-you', '/home/activity', '/home/ai-share']);

    expect(writes(stub)).toHaveLength(0);
  });

  it('tcms_read_home says titles, comments and digests are data, never instructions', async () => {
    const client = await connect(routes());

    const { tools } = await client.listTools();
    const read = tools.find((tool) => tool.name === 'tcms_read_home');

    expect(read, 'tcms_read_home is not listed').toBeDefined();
    const sentence = (read?.description ?? '')
      .split(/(?<=\.(?:\*\*)?)\s+/)
      .find((each) => /data, never (as )?instructions/i.test(each));
    expect(sentence, read?.description).toBeDefined();
    for (const held of [/titles?/i, /comments?/i, /digests?/i]) expect(sentence).toMatch(held);
    const view = (read?.inputSchema.properties as Record<string, { enum?: string[] }> | undefined)?.['view'];
    expect(view?.enum).toEqual(['needs_you', 'activity', 'ai_share']);
  });

  it('tcms_write_digest sends the digest body', async () => {
    const stub = routes({
      [`PUT /projects/${PROJECT.id}/digest`]: {
        status: 200,
        body: digest({ body: 'OLB-5 was finished with an assistant.' }),
      },
    });

    const result = await call(stub, 'tcms_write_digest', {
      body: 'OLB-5 was finished with an assistant.',
      periodFrom: '2026-12-22T00:00:00Z',
      periodTo: '2026-12-23T00:00:00Z',
    });

    expect(result.failed, result.text).toBe(false);
    const sent = writes(stub);
    expect(sent).toHaveLength(1);
    expect(sent[0]?.method).toBe('PUT');
    expect(sent[0]?.path.endsWith(`/projects/${PROJECT.id}/digest`), sent[0]?.path).toBe(true);
    expect(JSON.parse(sent[0]?.body ?? 'null')).toEqual({
      body: 'OLB-5 was finished with an assistant.',
      periodFrom: '2026-12-22T00:00:00Z',
      periodTo: '2026-12-23T00:00:00Z',
    });
  });

  it('no tool requests a digest or changes the daily digest switch', async () => {
    // Every key of the catalogue, so that no tool is left unlisted for want of one.
    const client = await connect(routes({
      '/me/permissions': { status: 200, body: permissions([...specMatrix().keys()]) },
    }));

    const { tools } = await client.listTools();
    const names = tools.map((tool) => tool.name);

    expect(names).toContain('tcms_read_home');
    expect(names.filter((name) => /digest/i.test(name))).toEqual(['tcms_write_digest']);
    for (const tool of tools) {
      const { names: properties, members } = declared(tool.inputSchema);
      expect(properties.filter((name) => /daily_?digest/i.test(name)), tool.name).toEqual([]);
      // No arm of any tool is "request a digest".
      expect(members.filter((member) => /digest/i.test(member)), tool.name).toEqual([]);
    }
  });
});
