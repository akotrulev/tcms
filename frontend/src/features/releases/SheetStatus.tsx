/**
 * Plan 044, S1 — one part's sheet on the release page: where its writing stands, What to check, Copy
 * prompt and Write. A closed release offers What to check only; with AI off, no state and no Write.
 */
import { Link as RouterLink } from 'react-router-dom';
import { useAiJobAction } from '../../api/queries';
import type { AiJob } from '../../api/types';
import { Button } from '../../components/ui';
import { AI_JOB_WAITING_LABELS } from '../../lib/labels';
import { CopyPromptButton } from './CopyPromptButton';
import { packPath, partKey, sheetState, type PartAddress, type SheetState } from './packView';

const TEST_ID = 'ReleaseContents';

export function AreaSheet({
  projectId,
  releaseId,
  areaId,
  part,
  label,
  written,
  total,
  closed,
  ai,
  jobs,
  asking,
  onWrite,
}: PartAddress & {
  projectId: string;
  releaseId: string;
  /** The area's name, with its part where it has several. */
  label: string;
  written: number;
  total: number;
  closed: boolean;
  ai: boolean;
  /** The release's writing jobs, newest first; undefined while they are unread. */
  jobs: readonly AiJob[] | undefined;
  /** True while a request to write is on its way. */
  asking: boolean;
  onWrite: (address: PartAddress) => void;
}) {
  const partJobs = jobs?.filter((job) => job.subjectKey === partKey({ areaId, part })) ?? [];
  const state = sheetState(partJobs, written, total);
  /* It stays while its own job runs, so the press keeps the focus. */
  const writable = state.state !== 'failed' && (written < total || state.state === 'waiting');
  const busy = asking || state.state === 'writing';

  return (
    <div className="flex flex-wrap items-center gap-x-2 gap-y-1.5 px-3.5 pb-1.5">
      {!closed && ai && <SheetStatus projectId={projectId} label={label} state={state} />}
      <Button size="sm" asChild>
        <RouterLink
          to={packPath(projectId, releaseId, { areaId, part })}
          aria-label={`What to check: ${label}`}
          data-testid={`${TEST_ID}.OpenSheetButton`}
        >
          What to check
        </RouterLink>
      </Button>
      {!closed && (
        <CopyPromptButton
          releaseId={releaseId}
          areaId={areaId}
          part={part}
          testId={`${TEST_ID}.CopyPromptButton`}
          label={`Copy prompt: ${label}`}
        />
      )}
      {!closed && ai && writable && (
        <Button
          size="sm"
          aria-label={`Write what to check: ${label}`}
          aria-disabled={busy}
          onClick={() => !busy && onWrite({ areaId, part })}
          data-testid={`${TEST_ID}.WriteSheetButton`}
        >
          Write
        </Button>
      )}
    </div>
  );
}

export function SheetStatus({
  projectId,
  label,
  state,
}: {
  projectId: string;
  label: string;
  state: SheetState;
}) {
  const action = useAiJobAction(projectId);

  return (
    <span className="mr-1 flex flex-wrap items-center gap-2 text-[11.5px] text-ink-3">
      <span role="status" data-testid={`${TEST_ID}.SheetStatus`}>
        {stateText(state)}
      </span>
      {state.state === 'failed' && (
        <Button
          size="sm"
          aria-label={`Retry writing ${label}`}
          disabled={action.isPending}
          onClick={() => action.mutate({ jobId: state.jobId, action: 'retry' })}
          data-testid={`${TEST_ID}.RetrySheetButton`}
        >
          Retry
        </Button>
      )}
    </span>
  );
}

function stateText(state: SheetState): string {
  switch (state.state) {
    case 'writing':
      return 'Writing…';
    case 'waiting':
      return state.reason ? `Waiting: ${AI_JOB_WAITING_LABELS[state.reason]}` : 'Waiting';
    case 'failed':
      return 'Failed';
    case 'written':
      return `Written ${state.written} of ${state.total}`;
    case 'unwritten':
      return 'Not written';
  }
}
