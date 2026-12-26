/**
 * S1 — the assistant: the top bar's **Ask** button and the side panel it opens (spec `## Experience`).
 * Mounted once in the bar, so a conversation outlives navigation. Shows only where AI is on.
 */
import * as DialogPrimitive from '@radix-ui/react-dialog';
import { Sparkles, X } from 'lucide-react';
import { Suspense, lazy, useEffect, useRef, useState, type ReactNode } from 'react';
import { useLocation } from 'react-router-dom';
import { useAssist, useProjects } from '../../api/queries';
import type { AssistModel } from '../../api/types';
import { RegionErrorBoundary } from '../../components/ErrorBoundaries';
import { Button, Skeleton } from '../../components/ui';
import { pageContextOf, projectOf } from './pageContext';
import { useConversations } from './useConversations';

const loadPanel = () => import('./AssistantPanel');
const AssistantPanel = lazy(() => loadPanel().then((m) => ({ default: m.AssistantPanel })));
/** A preload that fails says nothing: opening the panel asks again and shows the failure. */
const preloadPanel = () => void loadPanel().catch(() => {});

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

  const close = (
    <DialogPrimitive.Close asChild>
      <Button variant="ghost" size="sm" aria-label="Close the assistant" data-testid="Assistant.CloseButton">
        <X className="size-4" />
      </Button>
    </DialogPrimitive.Close>
  );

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
          onPointerEnter={preloadPanel}
          onFocus={preloadPanel}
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
            // Until the panel's code arrives there is no field, so the dialog itself holds focus.
            (input.current ?? (event.target as HTMLElement)).focus();
          }}
          onCloseAutoFocus={(event) => {
            if (leaving.current) event.preventDefault();
            leaving.current = false;
          }}
        >
          <RegionErrorBoundary
            testId="Assistant.Content"
            label="the assistant"
            frame={(failure) => (
              <PanelFrame status="Not loaded" close={close}>
                <div className="px-4">{failure}</div>
              </PanelFrame>
            )}
          >
            <Suspense fallback={<PanelLoading close={close} />}>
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
                close={close}
              />
            </Suspense>
          </RegionErrorBoundary>
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}

/** The panel's header while the panel itself is not here, so the dialog keeps its name and its way out. */
function PanelFrame({ status, close, children }: { status: string; close: ReactNode; children: ReactNode }) {
  return (
    <>
      <header className="flex items-start gap-2 border-b border-line px-4 py-2.5">
        <div className="min-w-0 flex-1">
          <DialogPrimitive.Title className="m-0 text-[15px] font-semibold text-ink">Assistant</DialogPrimitive.Title>
          <DialogPrimitive.Description className="m-0 truncate text-[12px] text-ink-3">
            {status}
          </DialogPrimitive.Description>
        </div>
        {close}
      </header>
      {children}
    </>
  );
}

function PanelLoading({ close }: { close: ReactNode }) {
  return (
    <PanelFrame status="Loading…" close={close}>
      <div className="min-h-0 flex-1" data-testid="Assistant.Loading" aria-busy="true" />
      <div className="border-t border-line px-4 py-3">
        <Skeleton className="mb-2 h-4 w-2/3" />
        <Skeleton className="h-[54px] rounded-lg" />
      </div>
    </PanelFrame>
  );
}
