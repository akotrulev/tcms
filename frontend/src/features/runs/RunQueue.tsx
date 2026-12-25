import type { UseQueryResult } from '@tanstack/react-query';
import {
  Ban,
  CircleCheck,
  CircleDashed,
  CircleDot,
  CircleMinus,
  CircleX,
  RefreshCw,
  type LucideIcon,
} from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';
import type { StatusKind, TestExecutionSummary, TestRunDetail } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { QuarantineChip } from '../../components/StatusChip';
import { Skeleton } from '../../components/ui';
import { cn } from '../../lib/cn';
import { formatDateTime, joinMeta } from '../../lib/format';
import { statusLabels } from '../../lib/labels';
import { statusVar } from '../../lib/statusColors';
import { executionSearch, returnScreen } from './returnAddress';
import { orderedQueue } from './queueOrder';
import { refuseOnPlainClick } from './refuseOnPlainClick';

const RESULT_ICON = {
  PASSED: CircleCheck,
  FAILED: CircleX,
  BLOCKED: Ban,
  SKIPPED: CircleMinus,
  RETEST: RefreshCw,
  UNTESTED: CircleDashed,
  WIP: CircleDot,
} as const satisfies Record<StatusKind, LucideIcon>;

/**
 * *This run* — the run's cases with their results, beside the case on the screen. Below 600px it
 * stays closed until the position line opens it.
 */
export function RunQueue({
  run,
  projectId,
  runId,
  currentExecutionId,
  modeParam,
  from,
  open,
  refuseLeave,
}: {
  run: UseQueryResult<TestRunDetail>;
  projectId: string;
  runId: string;
  currentExecutionId: string;
  modeParam: string | null;
  from: string | null;
  /** Whether the list is shown below 600px; wider screens always show it. */
  open: boolean;
  /** Answers true, and says why, when unsaved marks forbid leaving this case. */
  refuseLeave: () => boolean;
}) {
  const callerId = useCurrentUserId();
  const screen = from ? returnScreen(from) : null;
  const destination = from === null ? 'the run page' : (screen ?? 'where you started');
  const search = executionSearch(modeParam, from);

  return (
    <aside
      id="Runner.ThisRun"
      aria-label="This run"
      className={cn('flex min-w-0 flex-[1_1_280px] flex-col gap-3 max-sm:order-first', !open && 'max-sm:hidden')}
    >
      <h2 className="m-0 text-[14px] font-semibold text-ink">This run</h2>
      <DataRegion
        testId="Runner.Queue"
        state={{ ...run, refetch: () => void run.refetch() }}
        isEmpty={(data) => data.executions.length === 0}
        empty={{ title: 'No cases in this run' }}
        skeleton={
          <div className="flex flex-col gap-2">
            {[0, 1, 2].map((row) => (
              <Skeleton key={row} className="h-12 rounded-md" />
            ))}
          </div>
        }
      >
        {(data) => (
          <div className="flex flex-col gap-3" data-testid="Runner.Queue">
            <p className="m-0 font-mono text-[12px] text-ink-3">
              {joinMeta(
                data.configuration?.name,
                data.releaseVersion,
                data.buildNumber && `build ${data.buildNumber}`,
              )}
            </p>
            <ol className="m-0 max-h-[70vh] list-none overflow-y-auto rounded-xl border border-line bg-panel p-0">
              {orderedQueue(data.executions).map((execution) => (
                <QueueRow
                  key={execution.id}
                  execution={execution}
                  current={execution.id === currentExecutionId}
                  callerId={callerId}
                  to={`/projects/${projectId}/runs/${runId}/executions/${execution.id}${search}`}
                  refuseLeave={refuseLeave}
                />
              ))}
            </ol>
            <p className="m-0 text-[12px] text-ink-3">
              The run ends when every case has a result and takes you back to {destination}.
            </p>
          </div>
        )}
      </DataRegion>
    </aside>
  );
}

function QueueRow({
  execution,
  current,
  callerId,
  to,
  refuseLeave,
}: {
  execution: TestExecutionSummary;
  current: boolean;
  callerId: string | undefined;
  to: string;
  refuseLeave: () => boolean;
}) {
  const kind = execution.status?.kind;
  const shown: StatusKind = kind ?? (current ? 'WIP' : 'UNTESTED');
  const Icon = RESULT_ICON[shown];
  const by = execution.executedBy;
  const who = by ? (by.id === callerId ? 'you' : by.displayName) : 'CI';
  const result = kind
    ? `${statusLabels[kind]} ${formatDateTime(execution.executedAt)}, by ${who}`
    : current
      ? 'In progress'
      : 'Not run yet';

  return (
    <li className="border-b border-line last:border-b-0">
      <RouterLink
        to={to}
        onClick={(event) => refuseOnPlainClick(event, refuseLeave)}
        aria-current={current ? 'page' : undefined}
        data-testid="Runner.Queue.Row"
        className={cn(
          'flex items-start gap-2.5 px-3 py-2.5 no-underline hover:bg-wash-1',
          current && 'bg-[color-mix(in_oklab,var(--color-steel)_10%,transparent)]',
        )}
      >
        <Icon
          aria-hidden
          className="mt-0.5 size-4 shrink-0"
          style={{ color: shown === 'WIP' ? 'var(--color-steel)' : statusVar[shown] }}
        />
        <span className="min-w-0 flex-1">
          <span className={cn('block text-[13px] leading-[1.4] text-ink', current ? 'font-semibold' : 'font-medium')}>
            <Identifier variant="muted" className="mr-1.5">
              {execution.caseKey}
            </Identifier>
            {execution.caseTitle}
          </span>
          <span className="block text-[12px] text-ink-3">{result}</span>
          {execution.quarantined && <QuarantineChip testId="Runner.Queue.Row.Quarantined" />}
        </span>
      </RouterLink>
    </li>
  );
}
