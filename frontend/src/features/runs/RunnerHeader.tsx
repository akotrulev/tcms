import type { UseQueryResult } from '@tanstack/react-query';
import { ArrowLeft, ChevronDown } from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';
import type { TestExecutionSummary, TestRunDetail } from '../../api/types';
import { ResultBar } from '../../components/kit';
import { Button, Skeleton } from '../../components/ui';
import { buttonVariants } from '../../components/ui/buttonVariants';
import { cn } from '../../lib/cn';
import { isRunClosed, statusLabels } from '../../lib/labels';
import { statusVar } from '../../lib/statusColors';
import { ElapsedSince } from './ElapsedSince';
import type { ExecutionMode } from './executionMode';
import { ModeSwitch } from './ModeSwitch';
import { orderedQueue } from './queueOrder';
import { returnScreen } from './returnAddress';

/** A mark per case stops being readable past this; a longer run draws its totals as one bar. */
const MOST_DOTS = 24;

/** The runner's one line of chrome: the way back, where this is in the run, and the layout. */
export function RunnerHeader({
  run,
  executionId,
  projectId,
  runId,
  from,
  queueOpen,
  onToggleQueue,
  mode,
  onModeChange,
}: {
  run: UseQueryResult<TestRunDetail>;
  executionId: string;
  projectId: string;
  runId: string;
  /** The accepted `?from=`, or null to go back to the run. */
  from: string | null;
  queueOpen: boolean;
  onToggleQueue: () => void;
  mode: ExecutionMode;
  onModeChange: (next: ExecutionMode) => void;
}) {
  const queue = orderedQueue(run.data?.executions ?? []);
  const position = queue.findIndex((execution) => execution.id === executionId);
  const screen = from ? returnScreen(from) : null;

  return (
    <header className="flex flex-wrap items-center gap-x-3.5 gap-y-2 py-3">
      <RouterLink
        to={from ?? `/projects/${projectId}/runs/${runId}`}
        data-testid="Runner.Back"
        aria-label={screen ? `Back to ${screen}` : undefined}
        className={cn(buttonVariants({ variant: 'quiet' }), 'no-underline max-sm:min-h-11')}
      >
        <ArrowLeft aria-hidden className="size-4" />
        {from === null ? 'Back to the run' : (screen ?? 'Back')}
      </RouterLink>

      <div className="min-w-0 flex-[1_1_200px]">
        {run.data ? (
          <p className="m-0 truncate text-[13px] text-ink-2" title={run.data.name}>
            {run.data.name}
          </p>
        ) : (
          run.isPending && <Skeleton className="h-4 w-48 rounded-sm" />
        )}
      </div>

      {position >= 0 && (
        <>
          <span className="font-mono text-[12px] whitespace-nowrap text-ink-2" data-testid="Runner.Position">
            Case {position + 1} of {queue.length}
          </span>
          <RunMarks queue={queue} currentExecutionId={executionId} />
        </>
      )}
      <Button
        variant="quiet"
        size="sm"
        className="min-h-11 sm:hidden"
        aria-expanded={queueOpen}
        aria-controls="Runner.ThisRun"
        onClick={onToggleQueue}
        data-testid="Runner.Queue.Toggle"
      >
        This run
        <ChevronDown aria-hidden className={cn('size-3.5', queueOpen && 'rotate-180')} />
      </Button>
      {run.data?.startedAt && !isRunClosed(run.data.status) && (
        <ElapsedSince startedAt={run.data.startedAt} />
      )}
      <ModeSwitch mode={mode} onChange={onModeChange} testId="Runner.ModeSwitch" />
    </header>
  );
}

function RunMarks({
  queue,
  currentExecutionId,
}: {
  queue: TestExecutionSummary[];
  currentExecutionId: string;
}) {
  if (queue.length > MOST_DOTS) {
    const tally = (kind: string) => queue.filter((execution) => execution.status?.kind === kind).length;
    return (
      <span className="w-32">
        <ResultBar
          className="h-1.5"
          passed={tally('PASSED')}
          failed={tally('FAILED')}
          blocked={tally('BLOCKED')}
          skipped={tally('SKIPPED')}
          untested={queue.filter((execution) => !execution.status).length}
        />
      </span>
    );
  }

  const described = queue.map((execution, index) => {
    const result = execution.status ? statusLabels[execution.status.kind].toLowerCase() : null;
    const state =
      execution.id === currentExecutionId
        ? result
          ? `${result}, open now`
          : 'in progress'
        : (result ?? 'not run');
    return `case ${index + 1} ${state}`;
  });
  const label = described.join(', ');

  return (
    <span role="img" aria-label={label.charAt(0).toUpperCase() + label.slice(1)} className="flex gap-1">
      {queue.map((execution) => (
        <span
          key={execution.id}
          className="h-1.5 w-7 rounded-full max-sm:w-4"
          style={{
            backgroundColor:
              execution.id === currentExecutionId
                ? 'var(--color-steel)'
                : execution.status
                  ? statusVar[execution.status.kind]
                  : 'var(--color-line-strong)',
          }}
        />
      ))}
    </span>
  );
}
