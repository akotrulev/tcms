/** AI jobs (plan 039 T3, test plan §10.10). */
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';

import type { TcmsGateway } from './gateway.js';
import { POLL_MS, REPORT_RETRY_MS } from './jobs/runner.js';
import { freePort, KEY, MODEL, PUBLIC, startRig, type Rig } from './test/rig.js';
import { ANA, PROJECT_A, PROJECT_B, SECRET, type ClaimedJob } from './test/stubTcms.js';
import { startTracing } from './tracing.js';

const DEADLINE_MS = 10 * 60_000;

let rig: Rig;
let gateways: TcmsGateway[] = [];
let ids = 0;

beforeAll(async () => {
  rig = await startRig();
});
afterAll(() => rig.close());
beforeEach(() => {
  for (const key of Object.keys(rig.script)) delete rig.script[key as keyof typeof rig.script];
  Object.assign(rig.api.jobs, { queue: [], claimStatus: [], claims: 0, reports: [], reportStatus: [] });
  rig.api.seen.length = 0;
  rig.logs.length = 0;
  rig.spans.reset();
});
afterEach(async () => {
  await Promise.all(gateways.map((gateway) => gateway.jobs.stop()));
  gateways = [];
});

const gatewayFor = (overrides: Parameters<Rig['again']>[0] = {}) => {
  const gateway = rig.again(overrides);
  gateways.push(gateway);
  return gateway;
};

const id = () => `0198c000-0000-7000-9000-${String(++ids).padStart(12, '0')}`;

function job(overrides: Partial<ClaimedJob> = {}): ClaimedJob {
  return {
    leaseId: id(),
    jobId: id(),
    projectId: PROJECT_A,
    kind: 'agent.check',
    instructions: 'Call tcms_whoami and name the project.',
    input: { projectId: PROJECT_A },
    tools: ['tcms_whoami'],
    maxSteps: 30,
    maxTokens: 200_000,
    deadline: new Date(rig.clock.now() + DEADLINE_MS).toISOString(),
    provider: 'anthropic',
    model: MODEL,
    apiKey: KEY,
    ...overrides,
  };
}

const until = (check: () => void) => vi.waitFor(check, { timeout: 10_000, interval: 5 });
const reported = async (count = 1) => {
  await until(() => expect(rig.api.jobs.reports.length).toBeGreaterThanOrEqual(count));
  return rig.api.jobs.reports.map((report) => report.body);
};

/** Queues the job, starts the server agent's loop and answers its report. */
async function serverRun(overrides: Partial<ClaimedJob> = {}, gateway = gatewayFor()) {
  rig.api.jobs.queue.push(job(overrides));
  gateway.jobs.start();
  const [first] = await reported();
  return first!;
}

function runRequest(jobId: string, options: { headers?: Record<string, string | null>; body?: unknown; signal?: AbortSignal } = {}) {
  const headers = new Headers({
    'content-type': 'application/json',
    origin: PUBLIC,
    authorization: 'Bearer sess-ana',
    'x-model-key': KEY,
    'x-model-id': MODEL,
  });
  for (const [name, value] of Object.entries(options.headers ?? {})) {
    if (value === null) headers.delete(name);
    else headers.set(name, value);
  }
  return new Request(`${PUBLIC}/api/assist/jobs/${jobId}/run`, {
    method: 'POST',
    headers,
    body: JSON.stringify(options.body ?? { projectId: PROJECT_A }),
    ...(options.signal ? { signal: options.signal } : {}),
  });
}

const held = () => {
  let release = () => {};
  const hold = new Promise<void>((resolve) => (release = resolve));
  return { hold, release };
};
const offered = (body: Record<string, unknown> | undefined) => ((body?.['tools'] ?? []) as { name: string }[]).map((t) => t.name).sort();

describe('the poll loop', () => {
  it('TP-149 AC14 waits 5 seconds after an empty claim, not less', async () => {
    gatewayFor().jobs.start();
    await until(() => expect(rig.clock.pending()).toEqual([POLL_MS]));
    rig.clock.advance(4_999);
    expect(rig.api.jobs.claims).toBe(1);
    rig.clock.advance(1);
    await until(() => expect(rig.api.jobs.claims).toBe(2));
  });

  it('TP-149 AC14 runs two at most, and claims a third when a slot is free', async () => {
    const first = held();
    rig.script.hold = first.hold;
    rig.api.jobs.queue.push(job(), job(), job());
    const before = rig.vendor.bodies.length;
    gatewayFor().jobs.start();
    await until(() => expect(rig.vendor.bodies.length).toBe(before + 2));
    rig.clock.advance(POLL_MS * 4);
    expect(rig.api.jobs.claims).toBe(2);
    delete rig.script.hold;
    first.release();
    await reported(3);
    expect(rig.api.jobs.claims).toBeGreaterThanOrEqual(3);
  });

  it('TP-149 AC14 keeps asking when the claim fails, as while AI is off', async () => {
    rig.api.jobs.claimStatus.push(404);
    gatewayFor().jobs.start();
    await until(() => expect(rig.clock.pending()).toEqual([POLL_MS]));
    rig.clock.advance(POLL_MS);
    await until(() => expect(rig.api.jobs.claims).toBe(2));
    expect(rig.logs.join('')).toContain('gateway.job.claim_failed');
  });
});

describe('a server agent’s job', () => {
  it('TP-150 AC10 AC11 AC20 runs on the claim’s key with only the job’s tools, and reports the tokens', async () => {
    rig.script.ignoreTools = true;
    rig.script.usage = { in: 120, out: 45 };
    const leaseId = id();
    const report = await serverRun({ leaseId });
    expect(rig.api.jobs.reports[0]?.leaseId).toBe(leaseId);
    expect(report).toEqual({ outcome: 'DONE', summary: 'ok', model: MODEL, inputTokens: 120, outputTokens: 45 });
    expect(offered(rig.vendor.bodies.at(-1))).toEqual(['tcms_whoami']);
    expect(rig.vendor.requests.at(-1)?.hadCredential).toBe(true);
  });

  it('TP-151 AC10 agent.check asks who it is and names the project', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.answer = 'This is Acme.';
    const report = await serverRun();
    expect(report).toMatchObject({ outcome: 'DONE', summary: 'This is Acme.' });
    expect(JSON.stringify(rig.vendor.bodies.at(-1))).toContain('Acme');
    expect(rig.api.seen.find((r) => r.path === '/me')?.bearer).toMatch(/^assist-credential-/);
  });

  it('TP-150 AC10 refuses a model that is not listed and a key of another vendor, calling neither', async () => {
    const before = rig.vendor.requests.length;
    rig.api.jobs.queue.push(job({ model: 'claude-other' }), job({ apiKey: 'sk-proj-another-vendor-000000' }));
    gatewayFor().jobs.start();
    const reports = await reported(2);
    expect(reports.map((r) => [r['outcome'], r['errorCode']]).sort()).toEqual([
      ['FAILED', 'byo_model_not_allowed'],
      ['KEY_REFUSED', 'byo_key_rejected'],
    ]);
    expect(rig.vendor.requests.length).toBe(before);
  });
});

describe('outcomes', () => {
  it.each([
    [401, 'KEY_REFUSED', 'byo_key_rejected'],
    [402, 'KEY_REFUSED', 'byo_quota_exhausted'],
    [429, 'RETRY', 'byo_rate_limited'],
    [500, 'RETRY', 'byo_provider_error'],
  ])('TP-154 AC17 AC18 a vendor’s %i is %s with %s', async (status, outcome, errorCode) => {
    rig.script.failWith = status;
    expect(await serverRun()).toEqual({ outcome, errorCode, model: MODEL, inputTokens: 0, outputTokens: 0 });
  });

  it('TP-155 AC16 30 steps pass', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.calls = 29;
    const before = rig.vendor.bodies.length;
    expect(await serverRun()).toMatchObject({ outcome: 'DONE' });
    expect(rig.vendor.bodies.length - before).toBe(30);
  });

  it('TP-155 AC16 a run that needs a 31st step is stopped', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.calls = 100;
    const before = rig.vendor.bodies.length;
    expect(await serverRun()).toMatchObject({ outcome: 'FAILED', errorCode: 'run-limit' });
    expect(rig.vendor.bodies.length - before).toBe(30);
  });

  it.each([
    [199_999, 'DONE', undefined],
    [200_000, 'FAILED', 'run-limit'],
  ])('TP-155 AC16 %i tokens in and 1 out is %s', async (input, outcome, errorCode) => {
    rig.script.ignoreTools = true;
    rig.script.usage = { in: input, out: 1 };
    const report = await serverRun();
    expect([report['outcome'], report['errorCode']]).toEqual([outcome, errorCode]);
    expect(report['inputTokens']).toBe(input);
  });

  it('TP-155 AC16 spending the tokens with a tool call still open is stopped', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.usage = { in: 200_000, out: 1 };
    expect(await serverRun()).toMatchObject({ outcome: 'FAILED', errorCode: 'run-limit' });
  });

  it('TP-156 AC16 aborts a vendor call that hangs past the deadline, at 10 minutes and not before', async () => {
    rig.script.hold = held().hold;
    const cancelled = rig.vendor.cancelled;
    const before = rig.vendor.bodies.length;
    rig.api.jobs.queue.push(job());
    gatewayFor({ concurrency: 1 }).jobs.start();
    await until(() => expect(rig.vendor.bodies.length).toBe(before + 1));
    rig.clock.advance(DEADLINE_MS - 1);
    expect(rig.api.jobs.reports).toEqual([]);
    expect(rig.vendor.cancelled).toBe(cancelled);
    rig.clock.advance(1);
    expect((await reported())[0]).toMatchObject({ outcome: 'FAILED', errorCode: 'run-timeout' });
    await until(() => expect(rig.vendor.cancelled).toBe(cancelled + 1));
  });

  it('TP-156 AC16 a claim already past its deadline calls no vendor', async () => {
    const before = rig.vendor.requests.length;
    const report = await serverRun({ deadline: new Date(rig.clock.now()).toISOString() });
    expect(report).toMatchObject({ outcome: 'FAILED', errorCode: 'run-timeout' });
    expect(rig.vendor.requests.length).toBe(before);
  });

  it('TP-155 AC18 a model that keeps calling a tool wrongly fails the job, with no retry', async () => {
    rig.script.call = { name: 'tcms_write_suite', args: { action: 'nope' } };
    rig.script.calls = 10;
    const report = await serverRun({ tools: ['tcms_write_suite'] });
    expect(report).toMatchObject({ outcome: 'FAILED', errorCode: 'invalid_input' });
  });

  it('TP-150 AC20 an answer with no text is reported without a summary', async () => {
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.answer = '';
    expect(await serverRun()).not.toHaveProperty('summary');
  });

  it('TP-157 AC14 a restarted gateway runs nothing until the job is handed out again', async () => {
    rig.script.hold = held().hold;
    const before = rig.vendor.bodies.length;
    const first = gatewayFor();
    rig.api.jobs.queue.push(job());
    first.jobs.start();
    await until(() => expect(rig.vendor.bodies.length).toBe(before + 1));
    await first.jobs.stop();
    expect(rig.api.jobs.reports).toEqual([]);

    delete rig.script.hold;
    rig.script.ignoreTools = true;
    const second = gatewayFor();
    second.jobs.start();
    await until(() => expect(rig.clock.pending()).toContain(POLL_MS));
    expect(rig.vendor.bodies.length).toBe(before + 1);
    rig.api.jobs.queue.push(job());
    rig.clock.advance(POLL_MS);
    expect((await reported())[0]).toMatchObject({ outcome: 'DONE' });
  });

  it('TP-158 AC19 drops a cancelled job’s report, keeps what was changed and carries on', async () => {
    rig.script.call = { name: 'tcms_write_suite', args: { action: 'create', name: 'Smoke' } };
    rig.api.jobs.reportStatus.push(409);
    const gateway = gatewayFor();
    await serverRun({ tools: ['tcms_write_suite'] }, gateway);
    await until(() => expect(rig.logs.join('')).toContain('gateway.job.report_dropped'));
    expect(rig.logs.join('')).toContain('"status":409');
    expect(rig.api.jobs.reports).toHaveLength(1);
    expect(rig.api.seen.some((r) => r.method === 'POST' && r.path === `/projects/${PROJECT_A}/suites`)).toBe(true);
    rig.api.jobs.queue.push(job({ tools: ['tcms_write_suite'] }));
    rig.clock.advance(POLL_MS);
    await reported(2);
  });

  it('TP-159 AC18 an MCP server that cannot be reached is a retry, with the vendor never called', async () => {
    const before = rig.vendor.requests.length;
    const report = await serverRun({}, gatewayFor({ mcpUrl: `http://127.0.0.1:${await freePort()}/mcp` }));
    expect(report).toEqual({ outcome: 'RETRY', errorCode: 'tools-unavailable', model: MODEL, inputTokens: 0, outputTokens: 0 });
    expect(rig.vendor.requests.length).toBe(before);
  });

  it('TP-159 AC18 an MCP server lost mid-run ends the run as a retry', async () => {
    // In front of the real host: everything passes but a tool call.
    const front = createServer((req, res) => {
      void (async () => {
        const chunks: Buffer[] = [];
        for await (const chunk of req) chunks.push(chunk as Buffer);
        const body = Buffer.concat(chunks).toString('utf8');
        if (body.includes('tools/call')) return void res.writeHead(503).end();
        const headers = Object.fromEntries(
          Object.entries(req.headers).filter(([name]) => !['host', 'connection', 'content-length'].includes(name)),
        ) as Record<string, string>;
        const answer = await fetch(rig.config.mcpUrl, {
          method: req.method ?? 'POST',
          headers,
          ...(body ? { body } : {}),
        });
        res.writeHead(answer.status, Object.fromEntries(answer.headers)).end(Buffer.from(await answer.arrayBuffer()));
      })();
    });
    await new Promise<void>((resolve) => front.listen(0, '127.0.0.1', resolve));
    rig.script.call = { name: 'tcms_whoami', args: {} };
    try {
      const mcpUrl = `http://127.0.0.1:${(front.address() as AddressInfo).port}/mcp`;
      const before = rig.vendor.bodies.length;
      const report = await serverRun({}, gatewayFor({ mcpUrl }));
      expect(report).toMatchObject({ outcome: 'RETRY', errorCode: 'tools-unavailable' });
      expect(rig.vendor.bodies.length).toBe(before + 1);
    } finally {
      front.closeAllConnections();
      front.close();
    }
  });

  it('TP-159 AC18 tries a failed report three times, then drops it', async () => {
    rig.script.ignoreTools = true;
    rig.api.jobs.reportStatus.push(503, 503, 503);
    await serverRun();
    for (const [index, wait] of REPORT_RETRY_MS.entries()) {
      await until(() => expect(rig.clock.pending()).toContain(wait));
      rig.clock.advance(wait);
      await reported(index + 2);
    }
    await until(() => expect(rig.logs.join('')).toContain('gateway.job.report_dropped'));
    expect(rig.api.jobs.reports).toHaveLength(3);
  });

  it('TP-159 AC18 gives up a report’s wait when the gateway stops, and drops an expired lease at once', async () => {
    rig.script.ignoreTools = true;
    rig.api.jobs.reportStatus.push(503);
    const gateway = gatewayFor();
    await serverRun({}, gateway);
    await until(() => expect(rig.clock.pending()).toContain(REPORT_RETRY_MS[0]));
    await gateway.jobs.stop();
    expect(rig.api.jobs.reports).toHaveLength(1);

    rig.api.jobs.reportStatus.push(404);
    await serverRunAgain();
    await until(() => expect(rig.logs.join('')).toContain('"status":404'));
  });

  async function serverRunAgain() {
    rig.api.jobs.queue.push(job());
    gatewayFor().jobs.start();
    await reported(2);
  }
});

describe('a person runs a waiting job', () => {
  it('TP-152 AC13 answers 202 before the model, and runs on although the request is gone', async () => {
    const vendor = held();
    rig.script.hold = vendor.hold;
    rig.script.ignoreTools = true;
    const waiting = job();
    rig.api.jobs.queue.push(waiting);
    const abort = new AbortController();
    const response = await gatewayFor().fetch(runRequest(waiting.jobId, { signal: abort.signal }));
    expect(response.status).toBe(202);
    expect(rig.api.jobs.reports).toEqual([]);
    abort.abort();
    vendor.release();
    expect((await reported())[0]).toMatchObject({ outcome: 'DONE', model: MODEL });
    expect(rig.api.jobs.reports[0]?.leaseId).toBe(waiting.leaseId);
    const claim = rig.api.seen.find((r) => r.path.endsWith('/claim'));
    expect(claim).toMatchObject({ path: `/projects/${PROJECT_A}/ai-jobs/${waiting.jobId}/claim`, bearer: 'sess-ana' });
  });

  it.each([
    ['no key', { 'x-model-key': null }, 422, 'byo_key_rejected'],
    ['a key of another vendor', { 'x-model-key': 'sk-proj-another-vendor-000000' }, 422, 'byo_key_rejected'],
    ['another vendor’s key for this model', { 'x-model-id': 'gpt-6.2-sol' }, 422, 'byo_key_rejected'],
    ['an empty key', { 'x-model-key': ' ' }, 422, 'byo_key_rejected'],
    ['a model that is not listed', { 'x-model-id': 'claude-other' }, 403, 'byo_model_not_allowed'],
    ['another origin', { origin: 'http://evil.test' }, 403, 'forbidden_origin'],
    ['no session', { authorization: null }, 401, 'unauthorized'],
  ])('TP-153 AC13 AC14 refuses %s before claiming', async (_, headers, status, code) => {
    const waiting = job();
    rig.api.jobs.queue.push(waiting);
    const response = await gatewayFor().fetch(runRequest(waiting.jobId, { headers }));
    expect([response.status, ((await response.json()) as { code: string }).code]).toEqual([status, code]);
    expect(rig.api.seen).toEqual([]);
  });

  it.each([
    [401, 401, 'unauthorized'],
    [403, 403, 'forbidden'],
    [404, 404, 'not_found'],
    [409, 409, 'job-not-claimable'],
    [500, 503, 'unavailable'],
  ])('TP-153 AC13 AC14 answers a claim’s %i with %i %s and runs nothing', async (api, status, code) => {
    const before = rig.vendor.requests.length;
    rig.api.jobs.claimStatus.push(api);
    const response = await gatewayFor().fetch(runRequest(id()));
    expect([response.status, ((await response.json()) as { code: string }).code]).toEqual([status, code]);
    expect(rig.vendor.requests.length).toBe(before);
  });

  it('TP-153 AC13 takes a job id and a project id', async () => {
    const gateway = gatewayFor();
    expect((await gateway.fetch(runRequest('nope'))).status).toBe(400);
    expect((await gateway.fetch(runRequest(id(), { body: { projectId: 'x' } }))).status).toBe(400);
    expect((await gateway.fetch(runRequest(id(), { body: 'text' }))).status).toBe(400);
  });
});

describe('what a run may do', () => {
  const remove = { name: 'tcms_write_suite', args: { action: 'delete', suite: 'TS-1' } };

  it.each(['SERVER_AGENT', 'PERSON'])('TP-161 AC6 a delete is refused to %s', async (payer) => {
    rig.script.call = remove;
    const queued = job({ tools: ['tcms_write_suite'] });
    rig.api.jobs.queue.push(queued);
    const gateway = gatewayFor();
    if (payer === 'PERSON') expect((await gateway.fetch(runRequest(queued.jobId))).status).toBe(202);
    else gateway.jobs.start();
    await reported();
    expect(JSON.stringify(rig.vendor.bodies.at(-1))).toContain('Nothing was deleted');
    expect(rig.api.seen.filter((r) => r.method === 'DELETE')).toEqual([]);
  });

  it('TP-162 AC7 AC11 holds only its own credential, bound to its project', async () => {
    rig.script.call = { name: 'tcms_write_suite', args: { action: 'create', name: 'Smoke' } };
    await serverRun({ tools: ['tcms_write_suite'] });
    const calls = rig.api.seen.filter((r) => !r.path.startsWith('/assist/gateway/'));
    expect(new Set(calls.map((r) => r.bearer)).size).toBe(1);
    expect(calls.every((r) => !r.path.includes(PROJECT_B))).toBe(true);
    const elsewhere = await fetch(`${rig.api.origin}/api/v1/projects/${PROJECT_B}/suites`, {
      headers: { authorization: `Bearer ${calls[0]!.bearer}` },
    });
    expect(elsewhere.status).toBe(404);
  });
});

describe('what is kept', () => {
  it('TP-160 AC1 AC9 no failure path lets the key into a log, a span or a report', async () => {
    const seen: unknown[] = [];
    const run = async (script: typeof rig.script, payer = 'SERVER_AGENT') => {
      Object.assign(rig.script, script);
      rig.api.jobs.reports = [];
      const queued = job();
      rig.api.jobs.queue.push(queued);
      const gateway = gatewayFor();
      const before = rig.vendor.bodies.length;
      if (payer === 'PERSON') await gateway.fetch(runRequest(queued.jobId));
      else gateway.jobs.start();
      if (script.hold) {
        await until(() => expect(rig.vendor.bodies.length).toBe(before + 1));
        rig.clock.advance(DEADLINE_MS);
      }
      seen.push(...(await reported()));
      await gateway.jobs.stop();
      for (const key of Object.keys(rig.script)) delete rig.script[key as keyof typeof rig.script];
    };
    await run({ failWith: 401, echoKey: true });
    await run({ failWith: 500, echoKey: true }, 'PERSON');
    await run({ hold: held().hold });
    await run({ call: { name: 'tcms_whoami', args: {} }, answer: `your key is ${KEY}` });
    // The process stopping mid-run.
    rig.script.hold = held().hold;
    rig.api.jobs.queue.push(job());
    const stopped = gatewayFor();
    const before = rig.vendor.bodies.length;
    stopped.jobs.start();
    await until(() => expect(rig.vendor.bodies.length).toBe(before + 1));
    await stopped.jobs.stop();

    const kept = JSON.stringify([
      seen,
      rig.logs,
      rig.telemetry.spans(),
      rig.telemetry.metrics(),
      rig.spans.getFinishedSpans().map((span) => [span.name, span.attributes, span.events, span.status]),
    ]);
    expect(seen).toHaveLength(4);
    expect(kept).toContain('[redacted]');
    for (const marker of [KEY, 'MARKERKEY', SECRET, 'assist-credential', 'sess-ana', ANA + ':']) {
      expect(kept, marker).not.toContain(marker);
    }
  });

  it('TP-163 AC9 AC25 one span a run, with the outcome and who paid and nothing else', async () => {
    rig.script.ignoreTools = true;
    const agent = gatewayFor();
    await serverRun({}, agent);
    // Its loop asks again as soon as a run ends, and would claim the person's job below.
    await agent.jobs.stop();
    const waiting = job();
    rig.api.jobs.queue.push(waiting);
    rig.script.failWith = 429;
    await gatewayFor().fetch(runRequest(waiting.jobId));
    await reported(2);
    expect(rig.spans.getFinishedSpans().map((span) => [span.name, span.attributes])).toEqual([
      ['gateway.job.run', { payer: 'SERVER_AGENT', outcome: 'DONE' }],
      ['gateway.job.run', { payer: 'PERSON', outcome: 'RETRY' }],
    ]);
  });

  it('TP-163 AC25 sends spans to the collector only when one is named', async () => {
    const paths: string[] = [];
    const collector = createServer((req, res) => {
      paths.push(req.url ?? '');
      req.resume().on('end', () => res.writeHead(200).end());
    });
    await new Promise<void>((resolve) => collector.listen(0, '127.0.0.1', resolve));
    const { trace } = await import('@opentelemetry/api');
    try {
      await startTracing({})();
      const stop = startTracing({
        OTEL_EXPORTER_OTLP_ENDPOINT: `http://127.0.0.1:${(collector.address() as AddressInfo).port}/`,
      });
      trace.getTracer('tcms-gateway').startSpan('gateway.job.run').end();
      await stop();
      expect(paths).toEqual(['/v1/traces']);
    } finally {
      collector.close();
    }
  });
});
