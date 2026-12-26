import * as DialogPrimitive from '@radix-ui/react-dialog';
import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import type { AssistModel } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { Banner } from '../../components/kit';
import { Button, Textarea } from '../../components/ui';
import { MODEL_VENDOR_LABELS } from '../../lib/labels';
import type { PageContext } from './gatewayClient';
import { useModelKey } from './keyStore';
import type { Exchange, useConversations } from './useConversations';

const PAGE_NOUNS = { issue: 'issue', case: 'test case', run: 'run', document: 'document' } as const;
const TOOL_STATES = { running: 'working', done: 'done', failed: 'refused' } as const;

export interface AssistantPanelProps {
  models: AssistModel[];
  projectId: string | undefined;
  projectName: string | undefined;
  page: PageContext | null;
  /** Where to come back to after adding a key. */
  from: string;
  conversations: ReturnType<typeof useConversations>;
  input: RefObject<HTMLTextAreaElement | null>;
  onLeave: () => void;
  close: ReactNode;
}

export function AssistantPanel({
  models,
  projectId,
  projectName,
  page,
  from,
  conversations,
  input,
  onLeave,
  close,
}: AssistantPanelProps) {
  const modelKey = useModelKey();
  const { exchanges, answering, send, stop, restart } = conversations;
  const [draft, setDraft] = useState('');
  const end = useRef<HTMLDivElement>(null);
  const announce = useAnnounce();

  // This file loads after the dialog has opened, the first time: move focus on to the field then,
  // unless the person has already put it somewhere else.
  useEffect(() => {
    const field = input.current;
    const held = document.activeElement;
    if (held === document.body || field?.closest('[role="dialog"]')?.contains(held)) field?.focus();
  }, [input]);

  const last = exchanges.at(-1);
  useEffect(() => {
    end.current?.scrollIntoView({ block: 'nearest' });
  }, [last?.answer, last?.tools.length, last?.state]);
  useEffect(() => {
    if (last?.state === 'done') announce('The assistant has answered');
  }, [last?.state, announce]);

  const model = models.find((candidate) => candidate.id === modelKey?.model)?.label ?? modelKey?.model;
  const canSend = modelKey !== null && !answering && draft.trim() !== '';

  const ask = (text: string, replacing?: string) => {
    if (modelKey) void send({ text, page, projectId, modelKey }, replacing);
  };
  const submit = () => {
    if (!canSend) return;
    ask(draft.trim());
    setDraft('');
    input.current?.focus();
  };

  const addKeyLink = (label: string) => (
    <RouterLink
      to="/account/ai"
      state={{ from }}
      onClick={onLeave}
      data-testid="Assistant.AddKeyLink"
      className="font-semibold text-steel underline underline-offset-4"
    >
      {label}
    </RouterLink>
  );

  return (
    <>
      <header className="flex items-start gap-2 border-b border-line px-4 py-2.5">
        <div className="min-w-0 flex-1">
          <DialogPrimitive.Title className="m-0 text-[15px] font-semibold text-ink">Assistant</DialogPrimitive.Title>
          <DialogPrimitive.Description className="m-0 truncate text-[12px] text-ink-3" data-testid="Assistant.Scope">
            {projectId ? (projectName ?? 'This project') : 'All your projects'}
            {page && ` · this ${PAGE_NOUNS[page.kind]}`}
            {model && ` · ${model}`}
          </DialogPrimitive.Description>
        </div>
        <Button
          variant="ghost"
          size="sm"
          onClick={restart}
          disabled={exchanges.length === 0}
          data-testid="Assistant.NewConversationButton"
        >
          New conversation
        </Button>
        {close}
      </header>

      <div
        role="log"
        aria-label="Conversation"
        aria-busy={answering}
        tabIndex={0}
        data-testid="Assistant.Transcript"
        className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-4 py-3"
      >
        {exchanges.length === 0 && modelKey && (
          <p className="m-0 text-[13px] text-ink-3">
            Ask about what is on screen, or anything in the product you can see.
          </p>
        )}
        {exchanges.map((exchange) => (
          <Turn
            key={exchange.id}
            exchange={exchange}
            addKeyLink={addKeyLink}
            onRetry={
              exchange === last && modelKey && !answering ? () => ask(exchange.question, exchange.id) : undefined
            }
          />
        ))}
        <div ref={end} />
      </div>

      <div className="border-t border-line px-4 py-3">
        {modelKey ? (
          <p className="m-0 mb-2 text-[11.5px] text-ink-4" data-testid="Assistant.VendorNotice">
            Answers go to {MODEL_VENDOR_LABELS[modelKey.provider]} under your own account.
          </p>
        ) : (
          <Banner tone="steel" className="mb-2" data-testid="Assistant.NoKey">
            <span>
              The assistant runs on your own model key, and you have none here yet. {addKeyLink('Add your key')}
            </span>
          </Banner>
        )}
        <form
          className="flex items-end gap-2"
          onSubmit={(event) => {
            event.preventDefault();
            submit();
          }}
        >
          <Textarea
            ref={input}
            rows={2}
            value={draft}
            onChange={(event) => setDraft(event.target.value)}
            onKeyDown={(event) => {
              if (event.key !== 'Enter' || event.shiftKey || event.nativeEvent.isComposing) return;
              event.preventDefault();
              submit();
            }}
            readOnly={modelKey === null}
            aria-label="Ask the assistant"
            data-testid="Assistant.Input"
            className="flex-1"
          />
          {answering ? (
            <Button type="button" onClick={stop} data-testid="Assistant.StopButton">
              Stop
            </Button>
          ) : (
            <Button variant="primary" type="submit" disabled={!canSend} data-testid="Assistant.SendButton">
              Send
            </Button>
          )}
        </form>
      </div>
    </>
  );
}

function Turn({
  exchange,
  addKeyLink,
  onRetry,
}: {
  exchange: Exchange;
  addKeyLink: (label: string) => ReactNode;
  onRetry: (() => void) | undefined;
}) {
  const { problem } = exchange;
  return (
    <div className="flex flex-col gap-2" data-testid="Assistant.Exchange">
      <p className="m-0 self-end rounded-lg bg-wash-2 px-3 py-2 text-[13px] whitespace-pre-wrap text-ink">
        <span className="sr-only">You asked: </span>
        {exchange.question}
      </p>
      {exchange.tools.length > 0 && (
        <ul className="m-0 flex list-none flex-col gap-1 p-0 text-[11.5px] text-ink-4">
          {exchange.tools.map((tool) => (
            <li key={tool.id} data-testid="Assistant.Tool">
              <span className="font-mono">{tool.name.replace(/^tcms_/, '').replaceAll('_', ' ')}</span> ·{' '}
              {TOOL_STATES[tool.state]}
            </li>
          ))}
        </ul>
      )}
      {/* An answer is model output: `MarkdownText` renders no HTML and requests no outside picture. */}
      {exchange.answer && <MarkdownText text={exchange.answer} attachments={[]} />}
      {exchange.state === 'answering' && !exchange.answer && (
        <p className="m-0 text-[12px] text-ink-4" data-testid="Assistant.Waiting">
          Thinking…
        </p>
      )}
      {exchange.state === 'stopped' && <p className="m-0 text-[11.5px] text-ink-4">Stopped.</p>}
      {exchange.state === 'cut-short' && (
        <p className="m-0 text-[11.5px] text-ink-4">The answer stopped before it was complete.</p>
      )}
      {problem && (
        <Banner tone="bad" data-testid="Assistant.Failure">
          <div role="alert">
            <p className="m-0 font-semibold text-ink">{problem.title}</p>
            <p className="m-0">{problem.body}</p>
            {problem.action === 'key' && <p className="m-0 mt-1">{addKeyLink('Change your key')}</p>}
            {problem.action === 'retry' && onRetry && (
              <Button size="sm" variant="danger" className="mt-2" onClick={onRetry} data-testid="Assistant.RetryButton">
                Try again
              </Button>
            )}
          </div>
        </Banner>
      )}
    </div>
  );
}
