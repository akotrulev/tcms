import { createServer } from 'node:http';
import type { IncomingMessage, Server } from 'node:http';
import type { AddressInfo } from 'node:net';

/**
 * The loopback model vendor of `live-check --dry-run` and of the tests. It speaks the two wire
 * shapes Anvil's plugs use (Anthropic Messages and OpenAI-style chat completions, both streamed),
 * answers "ok" to a key test, calls the one tool it is offered, then answers with the tool's code.
 * It is the only thing a dry run talks to: `loopbackFetch` rewrites every origin to it.
 */
export interface Stub {
  readonly origin: string;
  /** One entry per request received, newest last; never the key. */
  readonly requests: readonly { path: string; hadCredential: boolean }[];
  /** The parsed body of each request, same order: what a test reads the model's context from. */
  readonly bodies: readonly Record<string, unknown>[];
  /** Held requests the caller gave up on. */
  readonly cancelled: number;
  close(): Promise<void>;
}

export interface StubOptions {
  /** Answer every request with this HTTP status and no body (a refused key). */
  failWith?: number;
  /** Never call the offered tool: answer in text at once (a model that ignores its tools). */
  ignoreTools?: boolean;
  /** Call this tool with these arguments instead of the first one offered. Read per request. */
  call?: { name: string; args: Record<string, unknown> } | undefined;
  /** The final answer's text, in place of the tool's code. */
  answer?: string;
  /** How many tool calls come before the final answer (default 1). */
  calls?: number;
  /** Answer only once this settles. */
  hold?: Promise<unknown> | undefined;
  /** With `failWith`: the refusal's body carries the key back, as a careless vendor's might. */
  echoKey?: boolean;
  /** Anthropic only: the tokens each answer says it used. Read per request. */
  usage?: { in: number; out: number } | undefined;
}

const CODE = /LC-[0-9A-Z]+/;

const readBody = async (req: IncomingMessage): Promise<Record<string, unknown>> => {
  const chunks: Buffer[] = [];
  for await (const chunk of req) chunks.push(chunk as Buffer);
  try {
    const parsed: unknown = JSON.parse(Buffer.concat(chunks).toString('utf8'));
    return typeof parsed === 'object' && parsed !== null ? (parsed as Record<string, unknown>) : {};
  } catch {
    return {};
  }
};

const frame = (event: string | undefined, data: unknown): string =>
  `${event ? `event: ${event}\n` : ''}data: ${typeof data === 'string' ? data : JSON.stringify(data)}\n\n`;

const list = (v: unknown): unknown[] => (Array.isArray(v) ? v : []);
const rec = (v: unknown): Record<string, unknown> =>
  typeof v === 'object' && v !== null ? (v as Record<string, unknown>) : {};

function anthropic(body: Record<string, unknown>, options: StubOptions): string {
  const { ignoreTools = false, call, answer, usage, calls = 1 } = options;
  const tools = list(body['tools']);
  const messages = list(body['messages']).map(rec);
  const results = messages.flatMap((m) => list(m['content']).map(rec)).filter((b) => b['type'] === 'tool_result');
  const start = frame('message_start', { type: 'message_start', message: { usage: { input_tokens: usage?.in ?? 12, output_tokens: 1 } } });
  const stop = (reason: string, out: number) =>
    frame('message_delta', { type: 'message_delta', delta: { stop_reason: reason }, usage: { output_tokens: usage?.out ?? out } }) +
    frame('message_stop', { type: 'message_stop' });
  const text = (t: string) =>
    start +
    frame('content_block_start', { type: 'content_block_start', index: 0, content_block: { type: 'text', text: '' } }) +
    frame('content_block_delta', { type: 'content_block_delta', index: 0, delta: { type: 'text_delta', text: t } }) +
    frame('content_block_stop', { type: 'content_block_stop', index: 0 }) +
    stop('end_turn', 4);
  if (results.length >= calls) return text(answer ?? `The code is ${JSON.stringify(results[0]?.['content']).match(CODE)?.[0] ?? 'unknown'}.`);
  const name = call?.name ?? rec(tools[0])['name'];
  if (tools.length === 0 || ignoreTools || typeof name !== 'string') return text('ok');
  return (
    start +
    frame('content_block_start', { type: 'content_block_start', index: 0, content_block: { type: 'tool_use', id: `toolu_stub${results.length || ''}`, name } }) +
    frame('content_block_delta', { type: 'content_block_delta', index: 0, delta: { type: 'input_json_delta', partial_json: JSON.stringify(call?.args ?? {}) } }) +
    frame('content_block_stop', { type: 'content_block_stop', index: 0 }) +
    stop('tool_use', 6)
  );
}

function openai(body: Record<string, unknown>, ignoreTools: boolean, call?: StubOptions['call'], answer?: string): string {
  const tools = list(body['tools']);
  const messages = list(body['messages']).map(rec);
  const result = messages.find((m) => m['role'] === 'tool');
  const usage = (p: number, c: number) => frame(undefined, { choices: [], usage: { prompt_tokens: p, completion_tokens: c } });
  const text = (t: string) =>
    frame(undefined, { choices: [{ delta: { content: t } }] }) +
    frame(undefined, { choices: [{ delta: {}, finish_reason: 'stop' }] }) +
    usage(12, 4) +
    frame(undefined, '[DONE]');
  if (result) return text(answer ?? `The code is ${JSON.stringify(result['content']).match(CODE)?.[0] ?? 'unknown'}.`);
  const name = call?.name ?? rec(rec(tools[0])['function'])['name'];
  if (tools.length === 0 || ignoreTools || typeof name !== 'string') return text('ok');
  return (
    frame(undefined, { choices: [{ delta: { tool_calls: [{ index: 0, id: 'call_stub', function: { name, arguments: JSON.stringify(call?.args ?? {}) } }] } }] }) +
    frame(undefined, { choices: [{ delta: {}, finish_reason: 'tool_calls' }] }) +
    usage(14, 6) +
    frame(undefined, '[DONE]')
  );
}

export async function startStub(options: StubOptions = {}): Promise<Stub> {
  let cancelled = 0;
  const requests: { path: string; hadCredential: boolean }[] = [];
  const bodies: Record<string, unknown>[] = [];
  const server: Server = createServer((req, res) => {
    void (async () => {
      const path = new URL(req.url ?? '/', 'http://stub').pathname;
      requests.push({ path, hadCredential: Boolean(req.headers['x-api-key'] ?? req.headers['authorization']) });
      const body = await readBody(req);
      bodies.push(body);
      if (options.failWith !== undefined) {
        res.writeHead(options.failWith).end(options.echoKey ? `refused ${String(req.headers['x-api-key'])}` : undefined);
        return;
      }
      if (options.hold) {
        const given = new Promise<'closed'>((resolve) => res.once('close', () => resolve('closed')));
        if ((await Promise.race([options.hold, given])) === 'closed') {
          cancelled += 1;
          return;
        }
      }
      const ignoreTools = options.ignoreTools ?? false;
      let payload: string;
      if (path.endsWith('/messages')) payload = anthropic(body, options);
      else if (path.endsWith('/chat/completions')) payload = openai(body, ignoreTools, options.call, options.answer);
      else {
        res.writeHead(404).end();
        return;
      }
      res.writeHead(200, { 'content-type': 'text/event-stream' }).end(payload);
    })();
  });
  await new Promise<void>((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address() as AddressInfo;
  return {
    origin: `http://127.0.0.1:${port}`,
    requests,
    bodies,
    get cancelled() {
      return cancelled;
    },
    close: () => {
      server.closeAllConnections();
      return new Promise<void>((resolve) => server.close(() => resolve()));
    },
  };
}

/** A `fetch` that sends every request to the stub, keeping its path. Nothing else is reachable through it. */
export function loopbackFetch(origin: string): typeof fetch {
  return (input, init) => {
    const raw = typeof input === 'string' ? input : input instanceof URL ? input.href : undefined;
    if (raw === undefined) throw new TypeError('loopbackFetch takes a URL or a string');
    const url = new URL(raw);
    return fetch(`${origin}${url.pathname}${url.search}`, init);
  };
}
