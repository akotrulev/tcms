/**
 * S1 — the assistant: the top bar's **Ask** button and the side panel it opens (spec `## Experience`).
 * Mounted once in the bar, so a conversation outlives navigation. Shows only where AI is on.
 */
import * as DialogPrimitive from '@radix-ui/react-dialog';
import { Sparkles, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { useAssist, useProjects } from '../../api/queries';
import type { AssistModel } from '../../api/types';
import { Button } from '../../components/ui';
import { AssistantPanel } from './AssistantPanel';
import { pageContextOf, projectOf } from './pageContext';
import { useConversations } from './useConversations';

export function Assistant() {
  const assist = useAssist();
  if (assist.data?.enabled !== true) return null;
  return <AssistantSheet models={assist.data.models} />;
}

function AssistantSheet({ models }: { models: AssistModel[] }) {
  const location = useLocation();
  const [open, setOpen] = useState(false);
  const input = useRef<HTMLTextAreaElement>(null);
  /** Set when the panel closes because the person is being taken elsewhere. */
  const leaving = useRef(false);

  const projectId = projectOf(location.pathname);
  const projects = useProjects();
  const projectName = projects.data?.find((project) => project.id === projectId)?.name;
  const conversations = useConversations(projectId ?? '');

  // Back from adding a key: the panel was open when they left.
  const reopen = (location.state as { openAssistant?: boolean } | null)?.openAssistant === true;
  const [reopenedAt, setReopenedAt] = useState<string>();
  if (reopen && reopenedAt !== location.key) {
    setReopenedAt(location.key);
    setOpen(true);
  }

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (!(event.metaKey || event.ctrlKey) || event.key.toLowerCase() !== 'j') return;
      event.preventDefault();
      setOpen(true);
      input.current?.focus();
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, []);

  return (
    <DialogPrimitive.Root open={open} onOpenChange={setOpen} modal={false}>
      <DialogPrimitive.Trigger asChild>
        <Button
          variant="quiet"
          size="sm"
          className="max-md:px-0"
          data-testid="Assistant.OpenButton"
          aria-label="Ask the assistant"
        >
          <Sparkles className="size-4" />
          <span className="hidden md:inline">Ask</span>
        </Button>
      </DialogPrimitive.Trigger>
      <DialogPrimitive.Portal>
        {/* Not modal and no overlay: it sits beside what is being asked about. */}
        <DialogPrimitive.Content
          data-testid="Assistant.Panel"
          className={
            'fixed top-12 right-0 bottom-0 z-30 flex w-full max-w-[420px] flex-col ' +
            'border-l border-line bg-raised shadow-e3 focus-visible:outline-none'
          }
          onInteractOutside={(event) => event.preventDefault()}
          onOpenAutoFocus={(event) => {
            event.preventDefault();
            input.current?.focus();
          }}
          onCloseAutoFocus={(event) => {
            if (leaving.current) event.preventDefault();
            leaving.current = false;
          }}
        >
          <AssistantPanel
            models={models}
            projectId={projectId}
            projectName={projectName}
            page={pageContextOf(location.pathname)}
            from={`${location.pathname}${location.search}`}
            conversations={conversations}
            input={input}
            onLeave={() => {
              leaving.current = true;
              setOpen(false);
            }}
            close={
              <DialogPrimitive.Close asChild>
                <Button variant="ghost" size="sm" aria-label="Close the assistant" data-testid="Assistant.CloseButton">
                  <X className="size-4" />
                </Button>
              </DialogPrimitive.Close>
            }
          />
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}
