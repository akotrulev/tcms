/** Chat on the person's own key (plan 039 T2, test plan §10.9). */
import { readFileSync, writeFileSync } from 'node:fs';
import { afterAll, beforeAll, beforeEach, describe, expect, it } from 'vitest';

import { CHAT_TURNS_PER_MINUTE } from './gateway.js';
import TOOLS from './tools.generated.json' with { type: 'json' };
import { chat, chatRequest, mcpTools, startRig, type ChatOptions, type Frame, type Rig } from './test/rig.js';
import { ANA, PROJECT_A, PROJECT_B, SECRET } from './test/stubTcms.js';

const FIXTURE = new URL('../test/fixtures/chat-frames.json', import.meta.url);

let rig: Rig;
beforeAll(async () => {
  rig = await startRig();
});
afterAll(() => rig.close());
// A new minute for the limits, and nothing left over from the case before.
beforeEach(() => {
  rig.clock.advance(60_000);
  delete rig.script.call;
  delete rig.script.failWith;
  delete rig.script.ignoreTools;
  delete rig.script.answer;
  rig.api.seen.length = 0;
});

const since = <T>(list: readonly T[], from: number): T[] => list.slice(from);
const writes = () => rig.api.seen.filter((r) => r.method !== 'GET' && r.path !== '/assist/sessions');
const resultOf = (frames: Frame[]) => frames.find((f) => f.type === 'tool-result') as Frame & { isError: boolean };

/** The same turn's frames with the one value that is the clock's. */
const stable = (frames: Frame[]) =>
  JSON.parse(JSON.stringify(frames, (key, value: unknown) => (key === 'as_of' ? '2026-01-01T00:00:00.000Z' : value))) as Frame[];

const sessionsAsked = () => rig.api.seen.filter((r) => r.path === '/assist/sessions');

describe('a chat turn', () => {
  it('TP-121 AC2 AC4 streams the frames of the shared fixture, as the person, through the MCP host', async () => {
    rig.script.answer = 'Done.';
    rig.script.call = { name: 'tcms_write_suite', args: { action: 'create', name: 'Smoke' } };
    const turn = await chat(rig, { project: PROJECT_A, threadId: 'thread-1' });
    rig.script.call = { name: 'tcms_write_suite', args: { action: 'delete', suite: 'TS-1' } };
    const refused = await chat(rig, { project: PROJECT_A, threadId: 'thread-2' });
    const noKey = await chat(rig, { key: null });
    const badModel = await chat(rig, { model: 'claude-other' });

    const recorded = {
      request: {
        headers: ['authorization', 'x-model-key', 'x-model-id', 'x-tcms-project'],
        body: { text: 'What is here?', threadId: 'thread-1', page: { kind: 'case', params: { caseId: 'TC-1' } } },
      },
      frames: stable(turn.frames),
      refusedDelete: stable(refused.frames),
      refusals: [
        { status: noKey.status, code: noKey.body?.code },
        { status: badModel.status, code: badModel.body?.code },
      ],
    };
    if (process.env['UPDATE_FIXTURES']) writeFileSync(FIXTURE, `${JSON.stringify(recorded, null, 2)}\n`);
    expect(recorded).toEqual(JSON.parse(readFileSync(FIXTURE, 'utf8')));
    expect(turn.headers.get('content-type')).toContain('text/event-stream');

    const paths = rig.api.seen.map((r) => `${r.method} ${r.path}`);
    expect(paths[0]).toBe('GET /me');
    expect(paths.indexOf('POST /assist/sessions')).toBeGreaterThan(0);
    const toolCall = rig.api.seen.find((r) => r.path === `/projects/${PROJECT_A}/suites`);
    expect(toolCall?.method).toBe('POST');
    expect(rig.api.bearers.get(toolCall!.bearer)).toMatchObject({ kind: 'credential', userId: ANA, projectId: PROJECT_A });
    expect(toolCall?.bearer).not.toBe('sess-ana');
    expect(toolCall?.bearer).not.toBe(SECRET);
  });

  it('TP-122 AC3 AC1 calls neither the API nor a vendor without the person’s own key', async () => {
    const before = rig.vendor.requests.length;
    const none = await chat(rig, { key: null });
    const otherVendor = await chat(rig, { key: 'sk-proj-openai-shaped-000000' });
    const unknownShape = await chat(rig, { key: 'not-a-key-at-all' });
    expect([none.status, none.body?.code]).toEqual([422, 'byo_key_rejected']);
    expect([otherVendor.status, otherVendor.body?.code]).toEqual([422, 'byo_key_rejected']);
    expect(unknownShape.status).toBe(422);
    expect(rig.api.seen).toEqual([]);
    expect(rig.vendor.requests.length).toBe(before);
  });

  it('TP-123 AC2 AC7 names the principal by project, each with its own credential', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    const a = await chat(rig, { project: PROJECT_A });
    const b = await chat(rig, { project: PROJECT_B });
    const outside = await chat(rig, {});
    const bound = sessionsAsked().length;
    const projects = [...rig.api.bearers.values()].filter((h) => h.kind === 'credential').map((h) => h.projectId);
    expect(projects).toEqual(expect.arrayContaining([PROJECT_A, PROJECT_B, undefined]));
    expect(bound).toBeLessThanOrEqual(3);
    const keyOf = (frames: Frame[]) => (resultOf(frames) as unknown as { output: { data: { data: { project: { key: string } | null } } } }).output.data.data.project?.key;
    expect([keyOf(a.frames), keyOf(b.frames), keyOf(outside.frames)]).toEqual(['ACME', 'PAY', undefined]);

    const usage = await rig.backend.ledger.list({ tenantId: null, principalId: `${ANA}:${PROJECT_A}` }, {});
    expect(usage.ok && usage.value.length).toBeGreaterThan(0);
    const unscoped = await rig.backend.ledger.list({ tenantId: null, principalId: ANA }, {});
    expect(unscoped.ok && unscoped.value.length).toBeGreaterThan(0);
  });

  it('TP-124 AC7 does not answer a thread of one project from another', async () => {
    await chat(rig, { project: PROJECT_A, threadId: 'shared', text: 'MARKER-FROM-A' });
    const before = rig.vendor.bodies.length;
    await chat(rig, { project: PROJECT_B, threadId: 'shared', text: 'from B' });
    expect(JSON.stringify(since(rig.vendor.bodies, before))).not.toContain('MARKER-FROM-A');
    await chat(rig, { project: PROJECT_A, threadId: 'shared', text: 'again in A' });
    expect(JSON.stringify(rig.vendor.bodies.at(-1))).toContain('MARKER-FROM-A');
  });

  it.each(['issue', 'case', 'run', 'document'])('TP-125 AC2 tells the model which %s is on screen', async (kind) => {
    const before = rig.vendor.bodies.length;
    await chat(rig, { project: PROJECT_A, page: { kind, params: { id: `ID-${kind}` } } });
    const sent = JSON.stringify(since(rig.vendor.bodies, before));
    expect(sent).toContain('<page>');
    expect(sent).toContain(`ID-${kind}`);
    expect(sent).toContain(`\\"kind\\":\\"${kind}\\"`);
  });

  it('TP-125 AC2 drops a page it does not know', async () => {
    const before = rig.vendor.bodies.length;
    const turn = await chat(rig, { project: PROJECT_A, page: { kind: 'billing', params: { id: 'ID-billing' } } });
    expect(turn.status).toBe(200);
    expect(JSON.stringify(since(rig.vendor.bodies, before))).not.toContain('ID-billing');
  });

  it('TP-126 AC4 AC7 passes on the API’s 404 for a project the person cannot read', async () => {
    const turn = await chat(rig, { session: 'sess-bo', project: PROJECT_A });
    expect([turn.status, turn.body?.code]).toEqual([404, 'not_found']);
    expect(rig.api.seen.filter((r) => r.path.startsWith('/projects/'))).toEqual([]);
    const own = await chat(rig, { session: 'sess-bo', project: PROJECT_B });
    expect(own.status).toBe(200);
    expect(await chat(rig, { project: 'not-a-uuid' })).toMatchObject({ status: 400 });
  });
});

describe('no AI deletes (AC6)', () => {
  it('TP-127 AC6 answers the model with the refusal and sends the API no delete', async () => {
    rig.script.call = { name: 'tcms_write_case', args: { action: 'delete', case: 'TC-1' } };
    const before = rig.vendor.bodies.length;
    const turn = await chat(rig, { project: PROJECT_A });
    expect(resultOf(turn.frames).isError).toBe(true);
    expect(JSON.stringify(since(rig.vendor.bodies, before).at(-1))).toContain('cannot ask for confirmation');
    expect(turn.frames.at(-1)).toMatchObject({ type: 'finish', reason: 'completed' });
    expect(writes()).toEqual([]);
  });

  it.each(TOOLS.filter((tool) => tool.deletes).map((tool) => tool.name))(
    'TP-128 AC6 refuses the delete arm of %s',
    async (name) => {
      const tool = (await mcpTools()).find((candidate) => candidate.name === name)!;
      const arms = tool.arms!.filter((arm) => arm.kind === 'delete');
      expect(arms.length).toBeGreaterThan(0);
      for (const arm of arms) {
        rig.clock.advance(60_000);
        const args = Object.fromEntries(
          (tool.inputSchema.required ?? []).map((field) => [field, field === 'action' ? arm.action : 'TS-1']),
        );
        rig.script.call = { name, args };
        const before = rig.vendor.bodies.length;
        const turn = await chat(rig, { project: PROJECT_A });
        expect(resultOf(turn.frames).isError, `${name} ${arm.action}`).toBe(true);
        expect(JSON.stringify(since(rig.vendor.bodies, before).at(-1))).toContain('cannot ask for confirmation');
      }
      expect(writes()).toEqual([]);
    },
  );
});

describe('vendor, limits and outages', () => {
  it.each([
    [401, 422, 'byo_key_rejected'],
    [402, 402, 'byo_quota_exhausted'],
    [429, 429, 'byo_rate_limited'],
    [500, 502, 'byo_provider_error'],
  ])('TP-130 AC1 AC2 vendor %i reaches the client as its own code, once', async (failWith, status, code) => {
    rig.script.failWith = failWith;
    const before = rig.vendor.requests.length;
    const turn = await chat(rig, { project: PROJECT_A });
    expect([turn.status, turn.body?.code]).toEqual([status, code]);
    expect(rig.vendor.requests.length - before).toBe(1);
  });

  it('TP-131 AC2 answers the 20th turn of a minute, refuses the 21st and counts apart', async () => {
    rig.script.ignoreTools = true;
    for (let turn = 1; turn <= CHAT_TURNS_PER_MINUTE; turn++) {
      expect((await chat(rig, { project: PROJECT_A })).status, `turn ${turn}`).toBe(200);
    }
    const over = await chat(rig, { project: PROJECT_A });
    expect([over.status, over.body?.code, over.headers.get('retry-after')]).toEqual([429, 'rate_limited', '60']);
    expect((await chat(rig, { project: PROJECT_B })).status).toBe(200);
    expect((await chat(rig, { session: 'sess-bo', project: PROJECT_B })).status).toBe(200);
    rig.clock.advance(60_000);
    expect((await chat(rig, { project: PROJECT_A })).status).toBe(200);
  });

  it('TP-132 AC2 AC24 says the tools could not be reached rather than answering without them', async () => {
    const gateway = rig.again({ mcpUrl: 'http://127.0.0.1:1/mcp' });
    const before = rig.vendor.requests.length;
    const turn = await chat(rig, { gateway, project: PROJECT_A });
    expect([turn.status, turn.body?.code]).toEqual([503, 'tools_unavailable']);
    expect(rig.vendor.requests.length).toBe(before);
  });

  it('TP-132 AC2 answers 503 when the counter store is down', async () => {
    const counters = rig.backend.counters;
    rig.backend.counters = { increment: () => Promise.reject(new Error('down')) } as unknown as typeof counters;
    try {
      expect(await chat(rig, { project: PROJECT_A })).toMatchObject({ status: 503 });
    } finally {
      rig.backend.counters = counters;
    }
  });

  it('TP-148 AC1 refuses another origin and no session, and answers health without credentials', async () => {
    const foreign = await chat(rig, { origin: 'https://evil.example' });
    expect([foreign.status, foreign.body?.code]).toEqual([403, 'forbidden_origin']);
    expect(rig.api.seen).toEqual([]);
    const anonymous = await chat(rig, { session: null });
    expect(anonymous.status).toBe(401);
    expect(rig.api.seen).toEqual([]);
    expect((await chat(rig, { session: 'sess-nobody' })).status).toBe(401);
    const health = await rig.gateway.fetch(new Request('http://tcms.test/healthz'));
    expect([health.status, await health.json()]).toEqual([200, { status: 'ok' }]);
  });

  it('TP-148 AC1 tests a key on the key-test route, and never one of another vendor', async () => {
    const test = async (options: ChatOptions) => rig.gateway.fetch(chatRequest({ path: '/api/chat/key-test', ...options }));
    const passed = await test({});
    expect(passed.status).toBe(200);
    const before = rig.vendor.requests.length;
    expect((await test({ key: 'sk-proj-openai-shaped-000000' })).status).toBe(422);
    expect((await test({ key: null })).status).toBe(422);
    expect(rig.vendor.requests.length).toBe(before);
    expect((await test({ model: 'claude-other' })).status).toBe(403);
  });
});
