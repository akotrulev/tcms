/**
 * The conversations of this tab, one per project scope, in memory only (AC25): nothing of what is asked
 * or answered is written to storage or to the query cache.
 */
import { useCallback, useContext, useEffect, useRef, useState } from 'react';
import { ApiError, isAbort, newIntentKey } from '../../api/client';
import { SessionRecoveryContext } from '../../auth/sessionRecoveryContextValue';
import { describeGatewayError, type GatewayProblem } from '../../lib/describeError';
import { streamChat, type ChatEvent, type PageContext } from './gatewayClient';
import type { ModelKey } from './keyStore';

export interface ToolActivity {
  id: string;
  name: string;
  state: 'running' | 'done' | 'failed';
}

export interface Exchange {
  id: string;
  question: string;
  answer: string;
  tools: ToolActivity[];
  state: 'answering' | 'done' | 'stopped' | 'cut-short' | 'failed';
  problem?: GatewayProblem;
}

interface Conversation {
  threadId: string;
  exchanges: Exchange[];
}

const NONE: Exchange[] = [];

function applyEvent(exchange: Exchange, event: ChatEvent): Exchange {
  switch (event.type) {
    case 'text-delta':
      return { ...exchange, answer: exchange.answer + event.text };
    case 'tool-call':
      return { ...exchange, tools: [...exchange.tools, { ...event.call, state: 'running' }] };
    case 'tool-result':
      return {
        ...exchange,
        tools: exchange.tools.map((tool) =>
          tool.id === event.toolCallId ? { ...tool, state: event.isError ? 'failed' : 'done' } : tool,
        ),
      };
    case 'finish':
      return { ...exchange, state: event.reason === 'completed' ? 'done' : 'cut-short' };
    default:
      return exchange;
  }
}

export interface Question {
  text: string;
  page: PageContext | null;
  projectId: string | undefined;
  modelKey: ModelKey;
}

export function useConversations(scope: string) {
  const [conversations, setConversations] = useState<Record<string, Conversation>>({});
  const running = useRef(new Map<string, AbortController>());
  const recovery = useContext(SessionRecoveryContext);

  useEffect(() => {
    const controllers = running.current;
    return () => controllers.forEach((controller) => controller.abort());
  }, []);

  const current = conversations[scope];
  const exchanges = current?.exchanges ?? NONE;

  const update = useCallback((at: string, id: string, change: (exchange: Exchange) => Exchange) => {
    setConversations((all) => {
      const conversation = all[at];
      if (!conversation) return all;
      return {
        ...all,
        [at]: { ...conversation, exchanges: conversation.exchanges.map((e) => (e.id === id ? change(e) : e)) },
      };
    });
  }, []);

  /** `replacing` is a failed exchange being tried again. */
  const send = useCallback(
    async (question: Question, replacing?: string) => {
      if (running.current.has(scope)) return;
      const controller = new AbortController();
      running.current.set(scope, controller);
      const id = newIntentKey();
      const threadId = current?.threadId ?? newIntentKey();
      setConversations((all) => ({
        ...all,
        [scope]: {
          threadId,
          exchanges: [
            ...(all[scope]?.exchanges ?? []).filter((e) => e.id !== replacing),
            { id, question: question.text, answer: '', tools: [], state: 'answering' },
          ],
        },
      }));
      try {
        await streamChat({
          ...question,
          threadId,
          signal: controller.signal,
          onEvent: (event) => update(scope, id, (exchange) => applyEvent(exchange, event)),
        });
      } catch (error) {
        if (controller.signal.aborted || isAbort(error)) {
          update(scope, id, (exchange) => ({ ...exchange, state: 'stopped' }));
        } else {
          if (error instanceof ApiError && error.status === 401) recovery?.reportUnauthorized();
          update(scope, id, (exchange) => ({ ...exchange, state: 'failed', problem: describeGatewayError(error) }));
        }
      } finally {
        if (running.current.get(scope) === controller) running.current.delete(scope);
      }
    },
    [scope, current?.threadId, update, recovery],
  );

  const stop = useCallback(() => running.current.get(scope)?.abort(), [scope]);

  const restart = useCallback(() => {
    running.current.get(scope)?.abort();
    running.current.delete(scope);
    setConversations((all) => Object.fromEntries(Object.entries(all).filter(([key]) => key !== scope)));
  }, [scope]);

  return {
    exchanges,
    answering: exchanges.some((exchange) => exchange.state === 'answering'),
    send,
    stop,
    restart,
  };
}
