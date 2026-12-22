/** Configuration, start, the model list, what is stored, and the Postgres stores (plan 039 T2). */
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import pg from 'pg';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';

import { createTcmsApi } from './api.js';
import { ConfigError, readConfig } from './config.js';
import { createCredentials } from './credentials.js';
import { sessionBearer } from './identity.js';
import { fetchModels, jsonLogger, start } from './start.js';
import { postgresBackend } from './stores.js';
import { chat, connect, freePort, KEY, memoryBackend, startRig, type Rig } from './test/rig.js';
import { ANA, PROJECT_A, SECRET, startStubTcms, type StubTcms } from './test/stubTcms.js';

const ENV = {
  TCMS_GATEWAY_PUBLIC_URL: 'https://tcms.example.com',
  TCMS_GATEWAY_API_URL: 'http://api:8080',
  TCMS_GATEWAY_MCP_URL: 'http://mcp:8081/mcp',
  TCMS_GATEWAY_SECRET: SECRET,
  TCMS_GATEWAY_DATABASE_URL: 'postgres://tcms_gateway:pw@db/tcms',
  TCMS_GATEWAY_SEALER_KEY: Buffer.alloc(32, 7).toString('base64'),
  TCMS_GATEWAY_ENVIRONMENT: 'production',
};

describe('TP-135 configuration (plan §2)', () => {
  it('TP-135 takes the defaults for port and concurrency', () => {
    expect(readConfig(ENV)).toMatchObject({ port: 8787, concurrency: 2, host: '127.0.0.1' });
    expect(readConfig(ENV).vendorUrl).toBeUndefined();
    const set = readConfig({ ...ENV, TCMS_GATEWAY_PORT: '9000', TCMS_GATEWAY_CONCURRENCY: '4', TCMS_GATEWAY_HOST: '0.0.0.0' });
    expect(set).toMatchObject({ port: 9000, concurrency: 4, host: '0.0.0.0' });
  });

  it.each(Object.keys(ENV))('TP-135 stops naming %s when it is missing or empty', (name) => {
    for (const value of [undefined, '']) {
      expect(() => readConfig({ ...ENV, [name]: value })).toThrow(new RegExp(name));
    }
  });

  it.each([
    ['TCMS_GATEWAY_PUBLIC_URL', 'https://tcms.example.com/app'],
    ['TCMS_GATEWAY_API_URL', 'ftp://api'],
    ['TCMS_GATEWAY_MCP_URL', 'not a url'],
    ['TCMS_GATEWAY_SEALER_KEY', 'c2hvcnQ='],
    ['TCMS_GATEWAY_ENVIRONMENT', 'staging'],
    ['TCMS_GATEWAY_PORT', '70000'],
    ['TCMS_GATEWAY_CONCURRENCY', 'two'],
  ])('TP-135 refuses a %s of %s', (name, value) => {
    expect(() => readConfig({ ...ENV, [name]: value })).toThrow(ConfigError);
  });

  it('TP-135 refuses a stub vendor in production and takes one elsewhere', () => {
    const vendor = { ...ENV, TCMS_GATEWAY_VENDOR_URL: 'http://127.0.0.1:9999' };
    expect(() => readConfig(vendor)).toThrow(/TCMS_GATEWAY_VENDOR_URL/);
    expect(readConfig({ ...vendor, TCMS_GATEWAY_ENVIRONMENT: 'development' }).vendorUrl).toBe('http://127.0.0.1:9999');
  });

  it('TP-135 the process exits 1 and names the variable', async () => {
    const child = spawn(process.execPath, [fileURLToPath(new URL('../dist/main.js', import.meta.url))], {
      env: { ...ENV, TCMS_GATEWAY_SECRET: '' },
    });
    let stderr = '';
    child.stderr.on('data', (chunk: Buffer) => (stderr += chunk.toString()));
    const code = await new Promise((resolve) => child.once('exit', resolve));
    expect(code).toBe(1);
    expect(stderr).toContain('TCMS_GATEWAY_SECRET is not set.');
    expect(stderr).not.toContain(ENV.TCMS_GATEWAY_DATABASE_URL);
  });
});

describe('start', () => {
  let api: StubTcms;
  beforeAll(async () => {
    api = await startStubTcms(() => Date.now(), () => []);
  });
  afterAll(() => api.close());

  it('TP-136 AC1 asks for the models until the API answers, then listens', async () => {
    api.modelsStatus.push(404, 503);
    const lines: string[] = [];
    const port = await freePort();
    const served = await start(
      { ...ENV, TCMS_GATEWAY_API_URL: api.origin, TCMS_GATEWAY_PORT: String(port), TCMS_GATEWAY_ENVIRONMENT: 'test' },
      { logger: jsonLogger((line) => lines.push(line)), backend: async () => memoryBackend({ now: Date.now, nowIso: () => new Date().toISOString() }), retryMs: 5 },
    );
    try {
      expect(api.seen.filter((r) => r.path === '/assist/gateway/models')).toHaveLength(3);
      expect((await fetch(`http://127.0.0.1:${port}/healthz`)).status).toBe(200);
      expect(lines.join('')).toContain('"status":404');
      expect(lines.join('')).not.toContain(SECRET);
    } finally {
      await served.close();
    }
  });

  it('TP-136 AC1 keeps asking while the list is empty or unreachable', async () => {
    let calls = 0;
    const flaky = {
      ...createTcmsApi('http://127.0.0.1:1'),
      models: async () => {
        calls += 1;
        if (calls === 1) throw new TypeError('unreachable');
        return calls === 2 ? [] : [{ provider: 'anthropic' as const, id: 'm', label: 'M' }];
      },
    };
    const lines: string[] = [];
    await expect(fetchModels(flaky, SECRET, jsonLogger((line) => lines.push(line)), 1)).resolves.toHaveLength(1);
    expect(lines).toHaveLength(2);
  });

  it('TP-123 AC2 reuses a session’s credential until a minute before it expires', async () => {
    let now = Date.now();
    const credentials = createCredentials(createTcmsApi(api.origin), () => now);
    const first = await credentials('sess-ana', PROJECT_A);
    now += 13 * 60_000;
    expect(await credentials('sess-ana', PROJECT_A)).toBe(first);
    now += 61_000;
    expect(await credentials('sess-ana', PROJECT_A)).not.toBe(first);
    await expect(credentials('sess-nobody', undefined)).rejects.toMatchObject({ status: 401 });
    await expect(credentials('sess-nobody', undefined)).rejects.toMatchObject({ status: 401 });
  });

  it('TP-139 AC23 takes only a session bearer as a session', () => {
    const of = (authorization: string) => sessionBearer(new Request('http://x', { headers: { authorization } }));
    expect(of('Bearer abc.def.ghi')).toBe('abc.def.ghi');
    expect(of('Bearer tcms_abc')).toBeNull();
    expect(of('Basic abc')).toBeNull();
    expect(of(`Bearer ${Buffer.from('{"typ":"at+assist"}').toString('base64url')}.x.y`)).toBeNull();
  });
});

describe('what is kept (AC25)', () => {
  let rig: Rig;
  beforeAll(async () => {
    rig = await startRig();
  });
  afterAll(() => rig.close());

  it('TP-133 AC25 AC1 keeps no key, question or answer in a log, span, record or counter', async () => {
    const counted: string[] = [];
    const counters = rig.backend.counters;
    rig.backend.counters = {
      increment: (key, ...rest) => {
        counted.push(key);
        return counters.increment(key, ...rest);
      },
    } as typeof counters;
    rig.script.call = { name: 'tcms_whoami', args: {} };
    rig.script.answer = 'MARKER-ANSWER';
    const gateway = rig.again();
    const turn = await chat(rig, { gateway, project: PROJECT_A, threadId: 't', text: 'MARKER-QUESTION' });
    expect(JSON.stringify(turn.frames)).toContain('MARKER-ANSWER');
    rig.script.failWith = 401;
    await chat(rig, { gateway, project: PROJECT_A, text: 'MARKER-QUESTION' });
    delete rig.script.failWith;

    const usage = await rig.backend.ledger.list({ tenantId: null, principalId: `${ANA}:${PROJECT_A}` }, {});
    const rows = usage.ok ? usage.value : [];
    expect(rows.length).toBeGreaterThan(0);
    const kept = JSON.stringify([rig.logs, rig.telemetry.spans(), rig.telemetry.metrics(), rows, counted]);
    for (const marker of [KEY, 'MARKERKEY', 'MARKER-QUESTION', 'MARKER-ANSWER', 'sess-ana', 'assist-credential']) {
      expect(kept, marker).not.toContain(marker);
    }
    expect(rig.telemetry.spans().length).toBeGreaterThan(0);

    const before = rig.vendor.bodies.length;
    await chat(rig, { gateway: rig.again(), project: PROJECT_A, threadId: 't', text: 'after a restart' });
    expect(JSON.stringify(rig.vendor.bodies.slice(before))).not.toContain('MARKER-QUESTION');
  });

  it('TP-134 AC25 records who, which model and how many tokens, and no content', async () => {
    const usage = await rig.backend.ledger.list({ tenantId: null, principalId: `${ANA}:${PROJECT_A}` }, {});
    const columns = new Set((usage.ok ? usage.value : []).flatMap((row) => Object.keys(row)));
    expect([...columns].sort()).toEqual(
      ['costMicros', 'costSource', 'currency', 'id', 'model', 'payer', 'plugId', 'principalId', 'purpose', 'runId', 'threadId', 'tokens', 'ts'].sort(),
    );
  });
});

/**
 * Against a real Postgres, when `TCMS_GATEWAY_TEST_ADMIN_URL` names a superuser of a throwaway one:
 * the schema and grant `V24` makes, and a role that holds nothing else.
 */
describe.skipIf(!process.env['TCMS_GATEWAY_TEST_ADMIN_URL'])('Postgres stores', () => {
  const admin = process.env['TCMS_GATEWAY_TEST_ADMIN_URL'] ?? '';
  const role = 'tcms_gateway';
  let url = '';
  let client: pg.Client;

  beforeAll(async () => {
    client = new pg.Client({ connectionString: admin });
    await client.connect();
    await client.query(`DROP SCHEMA IF EXISTS gateway CASCADE; DROP ROLE IF EXISTS ${role}`);
    await client.query(`CREATE ROLE ${role} LOGIN PASSWORD 'gw'; CREATE SCHEMA gateway; GRANT USAGE, CREATE ON SCHEMA gateway TO ${role}`);
    const parsed = new URL(admin);
    parsed.username = role;
    parsed.password = 'gw';
    url = parsed.href;
  });
  afterAll(() => client.end());

  it('TP-133 TP-134 TP-147 AC25 AC23 connects, chats and restarts with only sealed and coded rows', async () => {
    const rig = await startRig();
    const backend = await postgresBackend(url, rig.clock);
    try {
      Object.assign(rig.backend, backend);
      const gateway = rig.again();
      rig.script.answer = 'MARKER-ANSWER';
      await chat(rig, { gateway, project: PROJECT_A, text: 'MARKER-QUESTION' });
      const granted = await connect({ ...rig, gateway }, { project: PROJECT_A, userId: ANA });

      const tables = await client.query<{ t: string }>(
        `SELECT table_name AS t FROM information_schema.tables WHERE table_schema = 'gateway' ORDER BY 1`,
      );
      const names = tables.rows.map((r) => r.t);
      expect(names).not.toContain('conversation_messages');
      expect(names).toEqual(expect.arrayContaining(['counters', 'grants', 'tokens', 'usage_ledger']));
      let dump = '';
      for (const name of names) {
        dump += JSON.stringify((await client.query(`SELECT * FROM gateway."${name}"`)).rows);
      }
      for (const marker of [KEY, 'MARKER-QUESTION', 'MARKER-ANSWER', 'sess-ana', granted.assistantToken, granted.access_token]) {
        expect(dump, marker).not.toContain(marker);
      }
      // A second start applies nothing and still reads the grant.
      const second = await postgresBackend(url, rig.clock);
      const grants = await second.oauth.grants.listForPrincipal(ANA);
      expect(grants).toHaveLength(1);
      await second.close();
    } finally {
      await backend.close();
      await rig.close();
    }
  });

  it('TP-135 stops when the database refuses the migrations', async () => {
    await expect(postgresBackend(admin.replace(/\/[^/]*$/, '/no_such_database'), { now: Date.now, nowIso: () => '' })).rejects.toThrow();
  });
});
