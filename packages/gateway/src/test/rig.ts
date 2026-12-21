/**
 * The gateway as deployed, on loopback: the real `packages/mcp` HTTP host as a child process, the
 * stub API and the stub vendor. Build `packages/` first; the child runs its `dist/`.
 */
import { spawn, type ChildProcess } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';
import { createServer } from 'node:net';
import { fileURLToPath } from 'node:url';

import type { Clock, LogFields, Logger } from '@akotrulev/core';
import type { Gateway } from '@akotrulev/gateway';
import { InMemorySpanExporter, SimpleSpanProcessor, TracerProvider } from '@opentelemetry/sdk-trace';
import { createInMemoryCounterStore } from '@akotrulev/governance';
import { createInMemoryUsageLedger } from '@akotrulev/ledger';
import { createMemoryOAuthStores } from '@akotrulev/oauth';
import { createTelemetry, type MemoryTelemetry } from '@akotrulev/telemetry';

import type { TcmsGatewayConfig } from '../config.js';
import { createTcmsGateway, type TcmsGateway } from '../gateway.js';
import type { Timers } from '../jobs/timers.js';
import type { GatewayBackend } from '../stores.js';
import { startStub, type Stub, type StubOptions } from '../stub.js';
import { SECRET, startStubTcms, type StubTcms } from './stubTcms.js';

export const PUBLIC = 'http://tcms.test';
export const KEY = 'sk-ant-api03-MARKERKEY-0000000000';
export const MODEL = 'claude-sonnet-5-5';
export const MCP_DIST = new URL('../../../mcp/dist/', import.meta.url);

export const MODELS = [
  { provider: 'anthropic', id: MODEL, label: 'Claude Sonnet 5.5' },
  { provider: 'openai', id: 'gpt-6.2-sol', label: 'GPT' },
] as const;

export interface FakeClock extends Clock, Timers {
  /** Moves the clock and fires every wait that has come due. */
  advance(ms: number): void;
  /** The waits still open, as the time left on each. */
  pending(): number[];
}

export function fakeClock(): FakeClock {
  // On a minute boundary, so a rate window starts where the test does.
  let at = Math.floor(Date.now() / 60_000) * 60_000;
  const waits = new Set<{ due: number; fn: () => void }>();
  return {
    now: () => at,
    nowIso: () => new Date(at).toISOString(),
    after: (ms, fn) => {
      const wait = { due: at + ms, fn };
      waits.add(wait);
      return () => waits.delete(wait);
    },
    advance: (ms) => {
      at += ms;
      for (const wait of [...waits].filter((w) => w.due <= at).sort((a, b) => a.due - b.due)) {
        if (waits.delete(wait)) wait.fn();
      }
    },
    pending: () => [...waits].map((w) => w.due - at),
  };
}

export function memoryBackend(clock: Clock): GatewayBackend {
  return {
    oauth: createMemoryOAuthStores({ clock }),
    ledger: createInMemoryUsageLedger(),
    counters: createInMemoryCounterStore(),
    close: () => Promise.resolve(),
  };
}

export async function freePort(): Promise<number> {
  const server = createServer();
  await new Promise<void>((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = (server.address() as { port: number }).port;
  await new Promise((resolve) => server.close(resolve));
  return port;
}

async function startMcp(apiUrl: string): Promise<{ url: string; child: ChildProcess }> {
  const port = await freePort();
  const child = spawn(process.execPath, [fileURLToPath(new URL('main.js', MCP_DIST)), '--http', '--port', String(port)], {
    env: { PATH: process.env['PATH'], TCMS_URL: apiUrl },
    stdio: ['ignore', 'ignore', 'pipe'],
  });
  await new Promise<void>((resolve, reject) => {
    child.stderr?.on('data', (chunk: Buffer) => {
      if (chunk.toString().includes('listening')) resolve();
    });
    child.once('exit', (code) => reject(new Error(`the MCP host exited with ${code}; build packages/ first`)));
  });
  return { url: `http://127.0.0.1:${port}/mcp`, child };
}

/** Every tool of the MCP server with its definition, read from its build. */
export async function mcpTools(): Promise<
  { name: string; gate: { permissions: string[] }; arms?: { action: string; kind: string }[]; inputSchema: Schema }[]
> {
  const module = (await import(new URL('tools.js', MCP_DIST).href)) as { TOOLS: never };
  return module.TOOLS;
}

export interface Schema {
  required?: string[];
  properties: Record<string, { type?: string; enum?: string[] }>;
}

export interface Rig {
  gateway: TcmsGateway;
  /** The gateway's own spans. */
  spans: InMemorySpanExporter;
  config: TcmsGatewayConfig;
  clock: FakeClock;
  api: StubTcms;
  vendor: Stub;
  script: StubOptions;
  backend: GatewayBackend;
  logs: string[];
  telemetry: MemoryTelemetry;
  /** A second gateway over the same stores, as after a restart. */
  again(overrides?: Partial<TcmsGatewayConfig>): TcmsGateway;
  close(): Promise<void>;
}

export async function startRig(makeBackend: (clock: Clock) => GatewayBackend = memoryBackend): Promise<Rig> {
  const clock = fakeClock();
  const tools = await mcpTools();
  const permissions = [...new Set(tools.flatMap((tool) => tool.gate.permissions))];
  const api = await startStubTcms(() => clock.now(), () => permissions);
  const script: StubOptions = {};
  const vendor = await startStub(script);
  const mcp = await startMcp(api.origin);
  const logs: string[] = [];
  const record = (fields: LogFields, message?: string) => logs.push(JSON.stringify([fields, message]));
  const logger: Logger = { debug: record, info: record, warn: record, error: record };
  const telemetry = createTelemetry({ exporter: 'memory' });
  const backend = makeBackend(clock);
  const spans = new InMemorySpanExporter();
  const tracer = new TracerProvider({ spanProcessors: [new SimpleSpanProcessor({ exporter: spans })] }).getTracer('test');
  const config: TcmsGatewayConfig = {
    publicUrl: PUBLIC,
    apiUrl: api.origin,
    mcpUrl: mcp.url,
    secret: SECRET,
    databaseUrl: 'postgres://unused',
    sealerKey: randomBytes(32),
    environment: 'test',
    port: 8787,
    host: '127.0.0.1',
    concurrency: 2,
    vendorUrl: vendor.origin,
  };
  const again = (overrides: Partial<TcmsGatewayConfig> = {}) =>
    createTcmsGateway({ config: { ...config, ...overrides }, backend, models: MODELS, clock, timers: clock, logger, telemetry, tracer });
  return {
    gateway: again(),
    spans,
    config,
    clock,
    api,
    vendor,
    script,
    backend,
    logs,
    telemetry,
    again,
    close: async () => {
      mcp.child.kill();
      await Promise.all([api.close(), vendor.close()]);
    },
  };
}

export interface ChatOptions {
  text?: string;
  session?: string | null;
  project?: string;
  key?: string | null;
  model?: string;
  threadId?: string;
  page?: { kind: string; params: Record<string, string> };
  origin?: string;
  path?: string;
  gateway?: Gateway;
}

export function chatRequest(options: ChatOptions = {}): Request {
  const headers: Record<string, string> = { 'content-type': 'application/json', origin: options.origin ?? PUBLIC };
  const session = options.session === undefined ? 'sess-ana' : options.session;
  if (session) headers['authorization'] = `Bearer ${session}`;
  const key = options.key === undefined ? KEY : options.key;
  if (key) headers['x-model-key'] = key;
  headers['x-model-id'] = options.model ?? MODEL;
  if (options.project) headers['x-tcms-project'] = options.project;
  return new Request(`${PUBLIC}${options.path ?? '/api/chat'}`, {
    method: 'POST',
    headers,
    body: JSON.stringify({
      text: options.text ?? 'What is here?',
      ...(options.threadId ? { threadId: options.threadId } : {}),
      ...(options.page ? { page: options.page } : {}),
    }),
  });
}

export type Frame = { type: string } & Record<string, unknown>;

export async function chat(rig: Rig, options: ChatOptions = {}) {
  const response = await (options.gateway ?? rig.gateway).fetch(chatRequest(options));
  const text = await response.text();
  const streamed = response.headers.get('content-type')?.startsWith('text/event-stream') ?? false;
  return {
    status: response.status,
    headers: response.headers,
    frames: streamed
      ? text.split('\n\n').filter(Boolean).map((frame) => JSON.parse(frame.replace(/^data: /, '')) as Frame)
      : [],
    body: streamed ? undefined : (JSON.parse(text) as { code?: string }),
  };
}

// ---- the outside assistant ----

export const REDIRECT = 'http://127.0.0.1:33418/callback';

export async function register(rig: Rig, redirectUris: string[] = [REDIRECT], clientName = 'Claude') {
  return rig.gateway.fetch(
    new Request(`${PUBLIC}/register`, {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ client_name: clientName, redirect_uris: redirectUris, token_endpoint_auth_method: 'none' }),
    }),
  );
}

export const pkce = () => {
  const verifier = randomBytes(32).toString('base64url');
  return { verifier, challenge: createHash('sha256').update(verifier).digest('base64url') };
};

export function authorize(rig: Rig, params: Record<string, string>) {
  return rig.gateway.fetch(new Request(`${PUBLIC}/authorize?${new URLSearchParams(params)}`));
}

export function consent(rig: Rig, path: string, session: string | null, body?: unknown) {
  return rig.gateway.fetch(
    new Request(`${PUBLIC}${path}`, {
      method: body === undefined ? 'GET' : 'POST',
      headers: {
        origin: PUBLIC,
        'content-type': 'application/json',
        ...(session ? { authorization: `Bearer ${session}` } : {}),
      },
      ...(body === undefined ? {} : { body: JSON.stringify(body) }),
    }),
  );
}

export function tokenRequest(rig: Rig, form: Record<string, string>) {
  return rig.gateway.fetch(
    new Request(`${PUBLIC}/token`, {
      method: 'POST',
      headers: { 'content-type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams(form).toString(),
    }),
  );
}

/** What the consent page does: the person's assistant token, minted on the API (here: put there). */
export function mintToken(rig: Rig, projectId: string, userId: string, name = `tcms_${randomBytes(12).toString('hex')}`) {
  rig.api.bearers.set(name, { kind: 'token', userId, projectId, expiresAt: rig.clock.now() + 90 * 86_400_000 });
  return name;
}

export async function pendingRequest(rig: Rig, scope = 'read write', clientName = 'Claude') {
  const client = (await (await register(rig, [REDIRECT], clientName)).json()) as { client_id: string };
  const { verifier, challenge } = pkce();
  const redirected = await authorize(rig, {
    response_type: 'code',
    client_id: client.client_id,
    redirect_uri: REDIRECT,
    code_challenge: challenge,
    code_challenge_method: 'S256',
    scope,
    state: 'xyz',
  });
  const location = new URL(redirected.headers.get('location') ?? 'http://none');
  return { clientId: client.client_id, verifier, location, requestId: location.searchParams.get('request') ?? '' };
}

export async function connect(rig: Rig, options: { scopes?: string[]; project: string; userId: string; session?: string }) {
  const scopes = options.scopes ?? ['read', 'write'];
  const session = options.session ?? 'sess-ana';
  const pending = await pendingRequest(rig, scopes.join(' '));
  const token = mintToken(rig, options.project, options.userId);
  const approved = await consent(rig, `/api/authorizations/${pending.requestId}/approve`, session, {
    scopes,
    identityProof: token,
  });
  if (approved.status !== 200) throw new Error(`approve answered ${approved.status}`);
  const back = new URL(((await approved.json()) as { redirectTo: string }).redirectTo);
  const exchanged = await tokenRequest(rig, {
    grant_type: 'authorization_code',
    client_id: pending.clientId,
    code: back.searchParams.get('code') ?? '',
    code_verifier: pending.verifier,
    redirect_uri: REDIRECT,
  });
  const pair = (await exchanged.json()) as { access_token: string; refresh_token: string };
  return { ...pair, clientId: pending.clientId, assistantToken: token, back };
}

export interface RpcAnswer {
  status: number;
  result?: { isError?: boolean; content?: { text: string }[]; tools?: { name: string }[]; structuredContent?: unknown } | undefined;
  text: string;
}

export async function mcp(rig: Rig, access: string, method: string, params: unknown = {}): Promise<RpcAnswer> {
  const response = await rig.gateway.fetch(
    new Request(`${PUBLIC}/mcp`, {
      method: 'POST',
      headers: {
        authorization: `Bearer ${access}`,
        'content-type': 'application/json',
        accept: 'application/json, text/event-stream',
        'mcp-protocol-version': '2025-06-18',
      },
      body: JSON.stringify({ jsonrpc: '2.0', id: 1, method, params }),
    }),
  );
  const text = await response.text();
  const json = text.startsWith('event:') ? (/^data: (.*)$/m.exec(text)?.[1] ?? '{}') : text || '{}';
  return { status: response.status, result: (JSON.parse(json) as { result?: RpcAnswer['result'] }).result, text };
}
