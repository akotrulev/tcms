/**
 * The branches of the two refinement tools (plan 048 T1) beside the acceptance tests, which hold the
 * paths through: refused input, the two ways of storing nothing, the server's refusals and who is
 * shown which tool.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import { refinementOutcome, refinementOutcomeItem } from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { isListed } from './tool.js';
import { TOOLS } from './tools.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const PATH = '/issues/ACME-124/refinement';
const PROPOSAL = 'a8000000-0000-4000-8000-000000000001';

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes(extra));
}

const tool = (name: string) => TOOLS.find((candidate) => candidate.name === name)!;

async function run(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  return withApi(stub, () => tool(name).run({ ...session, callId: 'mcp-7' }, input));
}

/** Through the server, where a refusal becomes the text and the code a model reads. */
async function call(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  const content = result.content as { type: string; text?: string }[];
  const structured = result.structuredContent as { error?: { code: string } } | undefined;
  return { failed: result.isError === true, text: content[0]?.text ?? '', code: structured?.error?.code };
}

const sentToRefinement = (stub: Api) => stub.sent.filter((request) => request.path.includes('/refinement'));

function refusal(status: number, type: string, detail: string): Answer {
  return { status, body: { type, title: 'Refused', status, detail } };
}

describe('tcms_read_refinement', () => {
  it.each([
    [{ view: 'proposal' }, /'issue' is required/],
    [{ issue: 'ACME-124' }, /'view' is required/],
    [{ issue: 'ACME-124', view: 'comments' }, /'view' must be one of: proposal, material/],
    [{ issue: 124, view: 'proposal' }, /'issue' must be a string/],
  ])('refuses %j before any request', async (input, says) => {
    const stub = routes();

    await expect(run(stub, 'tcms_read_refinement', input)).rejects.toThrow(says);
    expect(sentToRefinement(stub)).toHaveLength(0);
  });

  it('says nothing about permissions for an issue it cannot see', async () => {
    const stub = routes({ [`GET ${PATH}`]: refusal(404, 'not-found', 'Not found.') });

    const result = await call(stub, 'tcms_read_refinement', { issue: 'ACME-124', view: 'proposal' });

    expect(result.code).toBe('not_found');
    expect(result.text).not.toContain('project:read');
  });
});

describe('tcms_write_refinement', () => {
  const propose = { action: 'propose', issue: 'ACME-124' };

  it.each([
    [{ issue: 'ACME-124' }, /'action' is required/],
    [{ action: 'accept', issue: 'ACME-124' }, /Unknown action 'accept'/],
    [{ action: 'propose' }, /'issue' is required/],
    [{ ...propose, summary: 4 }, /'summary' must be a string/],
    [{ ...propose, questions: 'How long?' }, /'questions' must be an array of strings/],
    [{ ...propose, criteria: [1] }, /'criteria' must be an array of strings/],
    [{ ...propose, issues: { title: 'One' } }, /'issues' must be an array/],
    [{ ...propose, issues: ['One'] }, /'issues' must be an array/],
    [{ ...propose, issues: [null] }, /'issues' must be an array/],
  ])('refuses %j before any request', async (input, says) => {
    const stub = routes();

    await expect(run(stub, 'tcms_write_refinement', input)).rejects.toThrow(says);
    expect(sentToRefinement(stub)).toHaveLength(0);
  });

  it('sends an empty filing, leaving out what was null, and says it held nothing', async () => {
    const stub = routes({ [`POST ${PATH}`]: { status: 200, body: refinementOutcome() } });

    const answer = await run(stub, 'tcms_write_refinement', { ...propose, summary: null, issues: null });

    expect(JSON.parse(stub.write(PATH).body ?? 'null')).toEqual({});
    expect(answer).toMatchObject({ notice: 'Nothing was stored: the filing held no item and no question.' });
  });

  it('says every item was skipped when none was stored', async () => {
    const stub = routes({
      [`POST ${PATH}`]: {
        status: 200,
        body: refinementOutcome({ items: [refinementOutcomeItem({ added: false, skipped: 'TOO_MANY' })] }),
      },
    });

    const answer = await run(stub, 'tcms_write_refinement', { ...propose, criteria: ['One more'] });

    expect(answer).toMatchObject({
      notice: 'Nothing was stored: every item was skipped, for the reason each one gives.',
    });
  });

  it('adds no notice to a round that stored only questions', async () => {
    const served = refinementOutcome({ proposalId: PROPOSAL, round: 1 });
    const stub = routes({ [`POST ${PATH}`]: { status: 200, body: served } });

    const answer = await run(stub, 'tcms_write_refinement', { ...propose, questions: ['How long?'] });

    expect(answer).toEqual(served);
  });

  it.each(['not-refinable', 'issue-done', 'release-frozen'])(
    'hands the server\'s reason on for a 422 %s',
    async (type) => {
      const stub = routes({ [`POST ${PATH}`]: refusal(422, type, 'This issue cannot be refined now.') });

      const result = await call(stub, 'tcms_write_refinement', { ...propose, criteria: ['One'] });

      expect(result.code).toBe('invalid_input');
      expect(result.text).toContain('This issue cannot be refined now.');
    },
  );

  it('names issue:write when the server refuses the filing', async () => {
    const stub = routes({ [`POST ${PATH}`]: refusal(403, 'forbidden', 'You do not have permission.') });

    const result = await call(stub, 'tcms_write_refinement', { ...propose, criteria: ['One'] });

    expect(result.code).toBe('forbidden');
    expect(result.text).toContain('issue:write');
  });
});

describe('who is shown the refinement tools', () => {
  it.each([
    ['tcms_read_refinement', 'project:read'],
    ['tcms_write_refinement', 'issue:write'],
  ])('lists %s only to a holder of %s', (name, key) => {
    expect(isListed(tool(name), new Set([key]))).toBe(true);
    expect(isListed(tool(name), new Set(['time:log']))).toBe(false);
  });
});
