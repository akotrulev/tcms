/**
 * The gateway's double for the assistant's tests: a `fetch` that records every request it is given,
 * answering with the frames the gateway's own tests pin.
 */
import fixture from '../../../../packages/gateway/test/fixtures/chat-frames.json?raw';

export const FIXTURE = JSON.parse(fixture) as {
  request: { headers: string[]; body: Record<string, unknown> };
  frames: Record<string, unknown>[];
  refusedDelete: Record<string, unknown>[];
  refusals: { status: number; code: string }[];
};

export interface SentRequest {
  url: string;
  method: string;
  headers: Record<string, string>;
  body: string;
  signal: AbortSignal | null | undefined;
}

const encode = (frame: unknown) => new TextEncoder().encode(`data: ${JSON.stringify(frame)}\n\n`);
const SSE = { 'content-type': 'text/event-stream; charset=utf-8' };

export function sseResponse(frames: unknown[]): Response {
  const stream = new ReadableStream({
    start(controller) {
      frames.forEach((frame) => controller.enqueue(encode(frame)));
      controller.close();
    },
  });
  return new Response(stream, { status: 200, headers: SSE });
}

/** A stream the test feeds by hand. */
export function openStream() {
  let feed!: ReadableStreamDefaultController<Uint8Array>;
  let cancelled = false;
  const stream = new ReadableStream<Uint8Array>({
    start(controller) {
      feed = controller;
    },
    cancel() {
      cancelled = true;
    },
  });
  return {
    response: new Response(stream, { status: 200, headers: SSE }),
    push: (frame: unknown) => feed.enqueue(encode(frame)),
    close: () => feed.close(),
    cancelled: () => cancelled,
  };
}

export function problemResponse(status: number, code: string, headers: Record<string, string> = {}): Response {
  return new Response(JSON.stringify({ type: 'about:blank', title: code, status, code }), {
    status,
    headers: { 'content-type': 'application/problem+json', ...headers },
  });
}

export const jsonResponse = (body: unknown) =>
  new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } });

export function recording(input: RequestInfo | URL, init: RequestInit | undefined): SentRequest {
  return {
    url: String(input),
    method: init?.method ?? 'GET',
    headers: Object.fromEntries(
      Object.entries((init?.headers ?? {}) as Record<string, string>).map(([k, v]) => [k.toLowerCase(), v]),
    ),
    body: typeof init?.body === 'string' ? init.body : '',
    signal: init?.signal,
  };
}
