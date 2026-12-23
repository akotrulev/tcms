/**
 * The branches of the two Home tools (plan 049 T1, test plan TP-107) beside the acceptance tests,
 * which hold the paths through: which project is read, the period, the pages, refused input, the
 * server's refusals and who is shown which tool.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  aiShare,
  digest,
  doneItem,
  homeActivity,
  homeIssue,
  needsYou,
  needsYouItem,
  permissions,
  project,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { annotationsFor, isListed } from './tool.js';
import { TOOLS } from './tools.js';
import { PROJECT, agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const OPS = 'a4000000-0000-4000-8000-000000000049';
const TWO_PROJECTS: Answer = {
  status: 200,
  body: [PROJECT, project({ id: OPS, key: 'OPS', name: 'Operations' })],
};
const DIGEST = {
  body: 'OLB-5 was finished.',
  periodFrom: '2026-12-22T00:00:00Z',
  periodTo: '2026-12-23T00:00:00Z',
};

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /home/needs-you': { status: 200, body: needsYou() },
    'GET /home/activity': { status: 200, body: homeActivity() },
    'GET /home/ai-share': { status: 200, body: aiShare() },
    ...extra,
  }));
}

const tool = (name: string) => TOOLS.find((candidate) => candidate.name === name)!;

async function run(stub: Api, name: string, input: Record<string, unknown>, bound?: string) {
  const session = await sessionWith(stub, bound);
  return withApi(stub, () => tool(name).run(session, input));
}

/** Through the server, where a refusal becomes the text and the code a model reads. */
async function call(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  const content = result.content as { type: string; text?: string }[];
  const structured = result.structuredContent as {
    error?: { code: string; fields?: Record<string, string[]> };
  } | undefined;
  return { failed: result.isError === true, text: content[0]?.text ?? '', error: structured?.error };
}

const homeRequests = (stub: Api) =>
  stub.sent.filter((request) => /\/home\/|\/digest$/.test(request.path));

/** What the one Home read of a call was asked. */
function asked(stub: Api): Record<string, string> {
  const [read] = homeRequests(stub);
  return Object.fromEntries(new URLSearchParams(read?.search));
}

function refusal(status: number, type: string, detail: string, extra: object = {}): Answer {
  return { status, body: { type, title: 'Refused', status, detail, ...extra } };
}

describe('tcms_read_home', () => {
  it.each([
    [{}, /'view' is required/],
    [{ view: 'digests' }, /'view' must be one of: needs_you, activity, ai_share/],
    [{ view: 'activity', since: '2d' }, /'since' must be one of: 1d, 7d, 30d/],
    [{ view: 'needs_you', since: '7d' }, /'since' applies to view 'activity' only/],
    [{ view: 'ai_share', since: '7d' }, /'since' applies to view 'activity' only/],
    [{ view: 'activity', project: 4 }, /'project' must be a string/],
    [{ view: 'activity', projectId: OPS }, /No argument 'projectId' here/],
    [{ view: 'activity', size: '25' }, /'size' must be a number/],
  ])('refuses %j', async (input, says) => {
    const stub = routes();

    await expect(run(stub, 'tcms_read_home', input)).rejects.toThrow(says);
  });

  describe('which project', () => {
    it.each(['needs_you', 'activity', 'ai_share'])(
      'reads the session\'s own for view %s when none is named',
      async (view) => {
        const stub = routes();

        await run(stub, 'tcms_read_home', { view });

        expect(asked(stub)).toEqual({ projectId: PROJECT.id });
      },
    );

    it('reads every visible project when the session is bound to none', async () => {
      const stub = routes({ '/projects': TWO_PROJECTS });

      await run(stub, 'tcms_read_home', { view: 'needs_you' });

      expect(asked(stub)).toEqual({});
    });

    it.each(['OPS', 'ops', OPS])('reads the named project, given as %s', async (named) => {
      const stub = routes({ '/projects': TWO_PROJECTS });

      await run(stub, 'tcms_read_home', { view: 'activity', project: named });

      expect(asked(stub)).toEqual({ projectId: OPS });
    });

    it('lets a named project win over the one the session is bound to', async () => {
      const stub = routes({ '/projects': TWO_PROJECTS });

      await run(stub, 'tcms_read_home', { view: 'ai_share', project: 'OPS' }, PROJECT.key);

      expect(asked(stub)).toEqual({ projectId: OPS });
    });

    it('refuses a project the credential cannot see, and reads nothing', async () => {
      const stub = routes();

      const result = await call(stub, 'tcms_read_home', { view: 'needs_you', project: 'NOPE' });

      expect(result.failed).toBe(true);
      expect(result.text).toContain('No project \'NOPE\' is visible');
      expect(homeRequests(stub)).toHaveLength(0);
    });
  });

  it.each(['1d', '7d', '30d'])('sends since %s to activity', async (since) => {
    const stub = routes();

    await run(stub, 'tcms_read_home', { view: 'activity', since });

    expect(asked(stub)).toEqual({ projectId: PROJECT.id, since });
  });

  describe('pages', () => {
    const items = Array.from({ length: 30 }, (_, index) => needsYouItem({ issueKey: `OLB-${String(index + 1)}` }));
    const stubbed = (total: number) =>
      routes({ 'GET /home/needs-you': { status: 200, body: needsYou({ items, total }) } });

    it('serves 25 rows and says there are more', async () => {
      const result = await run(stubbed(30), 'tcms_read_home', { view: 'needs_you' });

      expect(result).toMatchObject({ page: 0, size: 25, total: 30, hasMore: true, truncated: true });
      expect((result as { items: unknown[] }).items).toHaveLength(25);
    });

    it('serves the rest on the next page', async () => {
      const result = await run(stubbed(30), 'tcms_read_home', { view: 'needs_you', page: 1 });

      expect(result).toMatchObject({ page: 1, hasMore: false, truncated: true });
      expect((result as { items: { issueKey: string }[] }).items.map((item) => item.issueKey))
        .toEqual(['OLB-26', 'OLB-27', 'OLB-28', 'OLB-29', 'OLB-30']);
    });

    it('is not truncated when one page holds everything', async () => {
      const result = await run(stubbed(30), 'tcms_read_home', { view: 'needs_you', size: 30 });

      expect(result).toMatchObject({ size: 30, hasMore: false, truncated: false });
    });

    it('says rows are missing when the server held some back, without promising a next page', async () => {
      const result = await run(stubbed(230), 'tcms_read_home', { view: 'needs_you', size: 200 });

      expect(result).toMatchObject({ total: 230, hasMore: false, truncated: true });
    });

    it('cuts issues and done of activity alike, and keeps the rest of the answer', async () => {
      const activity = homeActivity({
        issues: [homeIssue({ issueKey: 'OLB-1' }), homeIssue({ issueKey: 'OLB-2' })],
        issuesTotal: 2,
        done: [doneItem({ issueKey: 'OLB-3' })],
        doneTotal: 1,
        aiQueued: 4,
        digests: [digest()],
      });
      const stub = routes({ 'GET /home/activity': { status: 200, body: activity } });

      const result = await run(stub, 'tcms_read_home', { view: 'activity', size: 1 });

      expect(result).toMatchObject({
        from: activity.from,
        to: activity.to,
        aiQueued: 4,
        digests: activity.digests,
        issues: { items: [{ issueKey: 'OLB-1' }], total: 2, hasMore: true, truncated: true },
        done: { items: [{ issueKey: 'OLB-3' }], total: 1, hasMore: false, truncated: false },
      });
      expect(result).not.toHaveProperty('issuesTotal');
      expect(result).not.toHaveProperty('doneTotal');
    });
  });

  it('says nothing about permissions for a project the server answers 404 for', async () => {
    const stub = routes({ 'GET /home/activity': refusal(404, 'about:blank', 'Not found.') });

    const result = await call(stub, 'tcms_read_home', { view: 'activity' });

    expect(result.error?.code).toBe('not_found');
    expect(result.text).not.toContain('project:read');
  });

  it('is listed to a credential that holds no key, as a read', () => {
    expect(isListed(tool('tcms_read_home'), new Set())).toBe(true);
    expect(annotationsFor(tool('tcms_read_home'))).toMatchObject({ readOnlyHint: true, destructiveHint: false });
  });
});

describe('tcms_write_digest', () => {
  it.each([
    [{ periodFrom: DIGEST.periodFrom, periodTo: DIGEST.periodTo }, /'body' is required/],
    [{ body: DIGEST.body, periodTo: DIGEST.periodTo }, /'periodFrom' is required/],
    [{ body: DIGEST.body, periodFrom: DIGEST.periodFrom }, /'periodTo' is required/],
    [{ ...DIGEST, body: '' }, /'body' is required/],
    [{ ...DIGEST, body: 5 }, /'body' must be a string/],
    [{ ...DIGEST, project: 'OPS' }, /No argument 'project' here/],
  ])('refuses %j and writes nothing', async (input, says) => {
    const stub = routes();

    await expect(run(stub, 'tcms_write_digest', input)).rejects.toThrow(says);
    expect(homeRequests(stub)).toHaveLength(0);
  });

  it('writes nothing from a session bound to no project', async () => {
    const stub = routes({ '/projects': TWO_PROJECTS });

    await expect(run(stub, 'tcms_write_digest', DIGEST)).rejects.toThrow(/can see 2 projects/);
    expect(homeRequests(stub)).toHaveLength(0);
  });

  it('says only an AI credential writes a digest, and names no permission', async () => {
    const stub = routes({
      [`PUT /projects/${PROJECT.id}/digest`]: refusal(403, 'ai-credential-required', 'Not an AI credential.'),
    });

    const result = await call(stub, 'tcms_write_digest', DIGEST);

    expect(result.error?.code).toBe('forbidden');
    expect(result.text).toContain('only the in-app assistant or the server agent writes a digest');
    expect(result.text).not.toContain('project:contribute');
  });

  it('hands the caller what the server refused, field by field', async () => {
    const stub = routes({
      [`PUT /projects/${PROJECT.id}/digest`]: refusal(400, 'validation', 'Invalid request.', {
        errors: { periodTo: ['must not be after now'] },
      }),
    });

    const result = await call(stub, 'tcms_write_digest', DIGEST);

    expect(result.error?.code).toBe('invalid_input');
    expect(result.text).toContain('periodTo');
  });

  it('is listed only to a credential that can contribute, as a write that removes nothing', async () => {
    const write = tool('tcms_write_digest');

    expect(isListed(write, new Set(permissions(['project:contribute']).permissions.map((held) => held.key)))).toBe(true);
    expect(isListed(write, new Set(['project:read']))).toBe(false);
    expect(annotationsFor(write)).toMatchObject({ readOnlyHint: false, destructiveHint: false, idempotentHint: true });
  });
});
