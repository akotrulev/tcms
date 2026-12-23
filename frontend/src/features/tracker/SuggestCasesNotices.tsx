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
import type { GatewayProblem } from '../../lib/describeError';
import { AI_JOB_WAITING_LABELS } from '../../lib/labels';
import { useReturnFocus } from '../settings/useReturnFocus';
import type { SuggestionRun } from './useSuggestCases';

const TEST_ID = 'Story.LinkedCases';

/** The job's line above the review list. `reviewing` hides a finished run's summary. */
export function SuggestionRunLine({
  projectId,
  run,
  reviewing,
  onReread,
}: {
  projectId: string;
  run: SuggestionRun | null;
  reviewing: boolean;
  onReread: () => void;
}) {
  if (!run) return null;

  if (run.state === 'looking') {
    return (
      <p role="status" className="m-0 mb-2 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Looking`}>
        Looking for test cases…
      </p>
    );
  }
  if (run.state === 'waiting') {
    return (
      <p className="m-0 mb-2 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Waiting`}>
        Suggestions are waiting: {run.reason ? AI_JOB_WAITING_LABELS[run.reason] : 'not started yet'}.{' '}
        <RouterLink to="/account/ai">Your AI key</RouterLink>
      </p>
    );
  }
  if (run.state === 'failed') {
    return (
      <Banner tone="bad" className="mb-2" data-testid={`${TEST_ID}.RunFailed`}>
        <span role="alert">
          Looking for test cases failed. <RouterLink to={`/projects/${projectId}/ai`}>See AI work</RouterLink>
        </span>
      </Banner>
    );
  }
  if (run.state === 'unread') {
    return (
      <p className="m-0 mb-2 flex items-center gap-2 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.RunUnread`}>
        Whether a search is running could not be read.
        <Button size="sm" variant="quiet" onClick={onReread}>
          Try again
        </Button>
      </p>
    );
  }
  if (reviewing || !run.summary) return null;
  return (
    <p className="m-0 mb-2 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.RunSummary`}>
      Last search: {run.summary}
    </p>
  );
}

/** Why a job could not be run on the person's key, and the prompt for one when there is none. */
export function SuggestKeyNotices({
  needsKey,
  onClose,
  problem,
}: {
  needsKey: boolean;
  onClose: () => void;
  problem: GatewayProblem | undefined;
}) {
  return (
    <>
      {problem && (
        <Banner tone="bad" className="mb-2" data-testid={`${TEST_ID}.RunOnKeyFailed`}>
          <span role="alert">
            <strong>{problem.title}.</strong> {problem.body}{' '}
            {problem.action === 'key' && <RouterLink to="/account/ai">Check your key</RouterLink>}
          </span>
        </Banner>
      )}
      {needsKey && <KeyPrompt onClose={onClose} />}
    </>
  );
}

/** Mounted only while open, so the focus it hands back is the control that opened it. */
function KeyPrompt({ onClose }: { onClose: () => void }) {
  const returnFocus = useReturnFocus();

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-md" data-testid={`${TEST_ID}.KeyPrompt`} onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>You need your own model key</DialogTitle>
          <DialogDescription>
            Suggestions run on your key, and you have none in this browser. The request waits until
            somebody runs it.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="quiet" onClick={onClose} data-testid={`${TEST_ID}.KeyPrompt.Close`}>
            Not now
          </Button>
          <Button variant="primary" asChild>
            <RouterLink to="/account/ai" data-testid={`${TEST_ID}.AddKeyLink`}>
              Add your key
            </RouterLink>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
