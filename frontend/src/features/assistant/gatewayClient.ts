/**
 * The assistant gateway's HTTP, as much of it as the panel and the key page use (spec `## API surface`,
 * "The gateway's own routes"). The stream's frames are pinned by the gateway's own fixture,
 * `packages/gateway/test/fixtures/chat-frames.json`.
 *
 * The key leaves the browser here and only here, as `x-model-key`. A failure carries the gateway's
 * `code` and never its text, so no error can hold what was sent.
 */
import { ApiError, TIMEOUTS, TimeoutError, gatewayFetch } from '../../api/client';
import type { ModelKey } from './keyStore';

export interface PageContext {
  kind: 'issue' | 'case' | 'run' | 'document';
  params: Record<string, string>;
}

export type ChatEvent =
  | { type: 'text-delta'; text: string }
  | { type: 'tool-call'; call: { id: string; name: string } }
  | { type: 'tool-result'; toolCallId: string; name: string; isError: boolean }
  | { type: 'finish'; reason: string }
  | { type: 'error'; code: string }
  | { type: 'usage' };

const failure = (status: number, code: string, retryAfter: string | null = null) =>
  new ApiError(status, code, null, null, retryAfter, null, null, null, null, code);

async function refusal(response: Response): Promise<ApiError> {
  const body = (await response.json().catch(() => null)) as { code?: unknown } | null;
  const code = typeof body?.code === 'string' ? body.code : 'unavailable';
  return failure(response.status, code, response.headers.get('retry-after'));
}

/** A deadline that starts again each time something arrives. */
function idleDeadline(ms: number, external?: AbortSignal) {
  const controller = new AbortController();
  let timer: ReturnType<typeof setTimeout> | undefined;
  const touch = () => {
    clearTimeout(timer);
    timer = setTimeout(() => controller.abort(new DOMException('Timed out', 'TimeoutError')), ms);
  };
  touch();
  return {
    signal: external ? AbortSignal.any([external, controller.signal]) : controller.signal,
    touch,
    done: () => clearTimeout(timer),
  };
}

const asFailure = (error: unknown, ms: number) =>
  error instanceof DOMException && error.name === 'TimeoutError' ? new TimeoutError(ms) : error;

const keyHeaders = ({ key, model }: Pick<ModelKey, 'key' | 'model'>) => ({
  'x-model-key': key,
  'x-model-id': model,
});

/** Resolves when the vendor took the key with that model. */
export async function testModelKey(modelKey: Pick<ModelKey, 'key' | 'model'>): Promise<void> {
  const deadline = idleDeadline(TIMEOUTS.keyTest);
  try {
    const response = await gatewayFetch('/api/chat/key-test', {
      method: 'POST',
      headers: keyHeaders(modelKey),
      signal: deadline.signal,
    });
    if (!response.ok) throw await refusal(response);
    const body = (await response.json().catch(() => null)) as { ok?: unknown } | null;
    if (body?.ok !== true) throw failure(502, 'unavailable');
  } catch (error) {
    throw asFailure(error, TIMEOUTS.keyTest);
  } finally {
    deadline.done();
  }
}

export interface ChatTurn {
  text: string;
  threadId: string;
  page: PageContext | null;
  projectId: string | undefined;
  modelKey: ModelKey;
  signal: AbortSignal;
  onEvent: (event: ChatEvent) => void;
}

/**
 * Sends one turn and hands over each frame as it arrives. Resolves on the answer's `finish`; a refusal,
 * an `error` frame, silence, or a stream that ends without saying so, rejects.
 */
export async function streamChat(turn: ChatTurn): Promise<void> {
  const deadline = idleDeadline(TIMEOUTS.chatIdle, turn.signal);
  const { signal } = deadline;
  try {
    const response = await gatewayFetch('/api/chat', {
      method: 'POST',
      headers: {
        'content-type': 'application/json',
        ...keyHeaders(turn.modelKey),
        ...(turn.projectId ? { 'x-tcms-project': turn.projectId } : {}),
      },
      body: JSON.stringify({
        text: turn.text,
        threadId: turn.threadId,
        ...(turn.page ? { page: turn.page } : {}),
      }),
      signal,
    });
    if (!response.ok) throw await refusal(response);
    if (!response.body || !response.headers.get('content-type')?.startsWith('text/event-stream')) {
      throw failure(502, 'unavailable');
    }

    const reader = response.body.getReader();
    const stop = () => void reader.cancel().catch(() => undefined);
    signal.addEventListener('abort', stop, { once: true });
    const decoder = new TextDecoder();
    let buffered = '';
    let finished = false;
    try {
      for (;;) {
        const { done, value } = await reader.read();
        signal.throwIfAborted();
        if (done) break;
        deadline.touch();
        buffered += decoder.decode(value, { stream: true });
        const frames = buffered.split('\n\n');
        buffered = frames.pop() ?? '';
        for (const frame of frames) {
          if (!frame.startsWith('data:')) continue;
          const event = JSON.parse(frame.slice('data:'.length)) as ChatEvent;
          if (event.type === 'error') throw failure(502, event.code);
          if (event.type === 'finish') finished = true;
          turn.onEvent(event);
        }
      }
    } finally {
      signal.removeEventListener('abort', stop);
      stop();
    }
    if (!finished) throw failure(502, 'unavailable');
  } catch (error) {
    throw asFailure(signal.aborted ? signal.reason : error, TIMEOUTS.chatIdle);
  } finally {
    deadline.done();
  }
}
