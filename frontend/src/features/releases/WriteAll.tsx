/**
 * Plan 044, S1 — **Write all on my key**, while any writing job waits, with what can go wrong with it:
 * no key, a gateway refusal, a job list that could not be read.
 */
import { useLayoutEffect, useRef, type RefObject } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { Banner } from '../../components/kit';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import type { WritePacks } from './useWritePacks';

const TEST_ID = 'ReleaseContents';

export function WriteAll({
  writing,
  fallback,
}: {
  writing: WritePacks;
  /** Takes the focus when the button that had it is gone: nothing waits any more. */
  fallback: RefObject<HTMLElement | null>;
}) {
  const { jobs, problem } = writing;
  const waiting = jobs.data?.some((job) => job.state === 'WAITING') === true;
  const opener = useRef<HTMLElement | null>(null);

  return (
    <>
      {jobs.isError && (
        <Banner tone="warn" data-testid={`${TEST_ID}.WritingUnknown`}>
          <span>Whether sheets are being written could not be read.</span>
          <Button size="sm" onClick={() => void jobs.refetch()} data-testid={`${TEST_ID}.WritingRetry`}>
            Try again
          </Button>
        </Banner>
      )}
      {problem && (
        <Banner tone="bad" data-testid={`${TEST_ID}.WriteFailed`}>
          <span role="alert">
            <strong>{problem.title}.</strong> {problem.body}{' '}
            {problem.action === 'key' && <RouterLink to="/account/ai">Check your key</RouterLink>}
          </span>
        </Banner>
      )}
      {waiting && (
        <WriteAllButton
          asking={writing.asking}
          fallback={fallback}
          onPress={(button) => {
            opener.current = button;
            writing.write();
          }}
        />
      )}
      <Dialog open={writing.needsKey} onOpenChange={(open) => !open && writing.closeKeyPrompt()}>
        <DialogContent
          className="max-w-md"
          data-testid={`${TEST_ID}.KeyPrompt`}
          onCloseAutoFocus={(event) => {
            event.preventDefault();
            (opener.current?.isConnected ? opener.current : fallback.current)?.focus();
          }}
        >
          <DialogHeader>
            <DialogTitle>You need your own model key</DialogTitle>
            <DialogDescription>
              Writing here runs on your key, and you have none in this browser. The sheets wait until
              somebody runs them.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button
              variant="quiet"
              onClick={writing.closeKeyPrompt}
              data-testid={`${TEST_ID}.KeyPrompt.Close`}
            >
              Close
            </Button>
            <Button variant="primary" asChild>
              <RouterLink to="/account/ai" data-testid={`${TEST_ID}.AddKeyLink`}>
                Add your key
              </RouterLink>
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

function WriteAllButton({
  asking,
  fallback,
  onPress,
}: {
  asking: boolean;
  fallback: RefObject<HTMLElement | null>;
  onPress: (button: HTMLElement) => void;
}) {
  const button = useRef<HTMLButtonElement>(null);

  /* A layout effect's cleanup runs while the button is still in the page. */
  useLayoutEffect(() => {
    const node = button.current;
    const heir = fallback.current;
    return () => {
      if (document.activeElement === node) heir?.focus();
    };
  }, [fallback]);

  return (
    <Button
      ref={button}
      variant="primary"
      size="sm"
      className="self-end"
      aria-disabled={asking}
      aria-busy={asking}
      onClick={(event) => !asking && onPress(event.currentTarget)}
      data-testid={`${TEST_ID}.WriteAllButton`}
    >
      Write all on my key
    </Button>
  );
}
