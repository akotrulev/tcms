import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { NeedLink, ReleaseIssue } from '../../api/types';
import { BehindMark } from '../../components/BehindMark';
import { Badge } from '../../components/kit';
import {
  Button,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '../../components/ui';
import { plural } from '../../lib/format';
import { needWhere } from '../../lib/labels';
import { SuggestedMark } from '../tracker/SuggestedMark';
import { TypeIcon } from '../tracker/TypeIcon';
import { RowResult, RowTestingButtons, type RowActions } from './ReleaseRowTesting';
import { RunMarks } from './RunMarks';
import { IssueFindings } from './IssueFindings';
import { isMustTest } from './testingSummary';

const TEST_ID = 'ReleaseContents';

export interface MoveControl {
  /** The parts the issue's area has, its own included. */
  parts: readonly number[];
  disabled: boolean;
  moving: boolean;
  /** The row has just arrived in its new part: its trigger takes the focus the menu lost. */
  focus: boolean;
  onFocused: () => void;
  onMove: (part: number) => void;
}

/**
 * One issue of a cut or closed release. Its key is the first one in the row: its tasks name other
 * keys, so they come last, behind a button.
 */
export function ReleaseContentsRow({
  projectId,
  issue,
  showResult,
  actions,
  move,
}: {
  projectId: string;
  issue: ReleaseIssue;
  /** False on a release with no testing to show: one closed by import. */
  showResult: boolean;
  /** Absent on a closed release, which is read-only. */
  actions?: RowActions;
  move?: MoveControl;
}) {
  const [tasksShown, setTasksShown] = useState(false);

  return (
    <li className="border-t border-line px-3.5 py-1.5" data-testid={`${TEST_ID}.IssueRow`}>
      <div className="flex flex-wrap items-center gap-2">
        <TypeIcon type={issue.type} />
        <RouterLink
          to={`/issues/${encodeURIComponent(issue.key)}`}
          data-testid={`${TEST_ID}.IssueLink`}
          className="font-mono text-[12px] text-steel no-underline hover:underline"
        >
          {issue.key}
        </RouterLink>
        <span className="min-w-0 text-[13px] text-ink">{issue.title}</span>
        {isMustTest(issue) && !(actions && issue.mustTest) && (
          <Badge tone="plain">{issue.mustTest ? 'Must test' : 'Must test: a task'}</Badge>
        )}
        {issue.suggested.length > 0 && <SuggestedMark />}
        {issue.proposedArea !== null && (
          <Badge tone="plain">{`Proposed area: ${issue.proposedArea}`}</Badge>
        )}
        <span className="ml-auto text-[11.5px] text-ink-3">
          <span className="sr-only">Assignee: </span>
          {issue.assignee?.displayName ?? 'Unassigned'}
        </span>
        {actions && <RowTestingButtons issue={issue} actions={actions} />}
        {move && <MoveToPartMenu issue={issue} move={move} />}
      </div>
      {issue.summary !== null && (
        <p className="m-0 mt-0.5 text-[12px] text-ink-3">{issue.summary}</p>
      )}
      {showResult && <RowResult issue={issue} saving={actions?.saving ?? false} />}
      {issue.run && <RunMarks mark={issue.run} saving={actions?.saving ?? false} />}
      <NeedMarks needs={issue.needs} />
      <IssueFindings projectId={projectId} findings={issue.findings} />
      {issue.tasks.length > 0 && (
        <div className="mt-0.5">
          <button
            type="button"
            aria-expanded={tasksShown}
            onClick={() => setTasksShown((shown) => !shown)}
            data-testid={`${TEST_ID}.TasksToggle`}
            className="min-h-6 cursor-pointer border-0 bg-transparent p-0 text-[11.5px] text-steel underline-offset-4 hover:underline"
          >
            {plural(issue.tasks.length, 'task')}
          </button>
          {tasksShown && (
            <ul className="m-0 list-none pl-4">
              {issue.tasks.map((task) => (
                <li key={task.key} className="flex flex-wrap items-center gap-2 py-0.5">
                  <TypeIcon type={task.type} />
                  <RouterLink
                    to={`/issues/${encodeURIComponent(task.key)}`}
                    data-testid={`${TEST_ID}.TaskLink`}
                    className="font-mono text-[12px] text-steel no-underline hover:underline"
                  >
                    {task.key}
                  </RouterLink>
                  <span className="min-w-0 text-[12px] text-ink-2">{task.title}</span>
                  {task.mustTest && <Badge tone="plain">Must test</Badge>}
                  <NeedMarks needs={task.needs} />
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </li>
  );
}

/** Plan 042, S4: what a row, a task line or a sheet entry needs, and where each of those stands. */
export function NeedMarks({
  needs,
  testId = TEST_ID,
}: {
  needs: readonly NeedLink[];
  /** The page the marks are on. */
  testId?: string;
}) {
  return needs.map((need) => (
    <p
      key={need.key}
      data-testid={`${testId}.NeedMark`}
      className="m-0 mt-0.5 flex w-full flex-wrap items-center gap-x-1.5 text-[12px] text-ink-2"
    >
      <span>
        {'Needs '}
        <RouterLink
          to={`/issues/${encodeURIComponent(need.key)}`}
          data-testid={`${testId}.NeedLink`}
          className="font-mono text-steel no-underline hover:underline"
        >
          {need.key}
        </RouterLink>
      </span>
      <span className="text-ink-3">{needWhere(need)}</span>
      {need.behind && <BehindMark />}
      {need.failed && <span className="text-[color:var(--color-failed)]">failed testing</span>}
    </p>
  ));
}

function MoveToPartMenu({ issue, move }: { issue: ReleaseIssue; move: MoveControl }) {
  const takeFocus = (trigger: HTMLButtonElement | null) => {
    if (!trigger) return;
    trigger.focus();
    move.onFocused();
  };

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          ref={move.focus ? takeFocus : undefined}
          size="sm"
          variant="quiet"
          disabled={move.disabled || move.moving}
          aria-label={`Move to part: ${issue.key}`}
          data-testid={`${TEST_ID}.MoveToPartMenu`}
        >
          {move.moving ? 'Moving…' : 'Move to part'}
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {move.parts
          .filter((part) => part !== issue.part)
          .map((part) => (
            <DropdownMenuItem
              key={part}
              onSelect={() => move.onMove(part)}
              data-testid={`${TEST_ID}.MoveToPartItem`}
            >
              {`Part ${part}`}
            </DropdownMenuItem>
          ))}
        <DropdownMenuItem
          onSelect={() => move.onMove(Math.max(issue.part, ...move.parts) + 1)}
          data-testid={`${TEST_ID}.NewPartItem`}
        >
          New part
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
