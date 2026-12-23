import { CircleCheck, CircleDashed, CircleX, Eye, ListChecks } from 'lucide-react';
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { CaseCounts, NeedLink, ReleaseIssue } from '../../api/types';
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
  looking,
  onShowCases,
}: {
  projectId: string;
  issue: ReleaseIssue;
  /** False on a release with no testing to show: one closed by import. */
  showResult: boolean;
  /** Absent on a closed release, which is read-only. */
  actions?: RowActions;
  move?: MoveControl;
  /** A search for cases for this issue is running. */
  looking: boolean;
  /** Opens the issue's cases, on a closed release too. */
  onShowCases: (opener: HTMLElement) => void;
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
        <CasesChip issueKey={issue.key} counts={issue.cases} onShow={onShowCases} />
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
      {looking && (
        <p role="status" className="m-0 mt-0.5 text-[12px] text-ink-3">
          Looking for test cases…
        </p>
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

/** Plan 047, S3: how the issue's linked cases did here and what waits for review. */
function CasesChip({
  issueKey,
  counts,
  onShow,
}: {
  issueKey: string;
  counts: CaseCounts;
  onShow: (opener: HTMLElement) => void;
}) {
  const words = casesWords(counts);
  if (words === '') return null;
  const { Icon, colour } = casesLook(counts);

  return (
    <button
      type="button"
      aria-label={`${words}: test cases of ${issueKey}`}
      onClick={(event) => onShow(event.currentTarget)}
      data-testid={`${TEST_ID}.CasesChip`}
      className="inline-flex min-h-6 cursor-pointer items-center gap-1 rounded-full border border-line bg-transparent px-2 text-[11.5px] text-ink-2 hover:bg-wash-2"
    >
      <Icon aria-hidden className="size-3" style={{ color: colour }} />
      {words}
    </button>
  );
}

function casesWords(counts: CaseCounts): string {
  const outcomes = [
    [counts.passed, 'passed'],
    [counts.failed, 'failed'],
    [counts.blockedOrSkipped, 'blocked or skipped'],
    [counts.notRun, 'not run'],
    [counts.stale, 'before the last change'],
  ]
    .filter(([count]) => Number(count) > 0)
    .map(([count, words]) => `${count} ${words}`)
    .join(', ');
  return [
    counts.linked > 0 && [plural(counts.linked, 'case'), outcomes].filter(Boolean).join(' · '),
    counts.toReview > 0 && `${counts.toReview} to review`,
  ]
    .filter(Boolean)
    .join(' · ');
}

function casesLook({ linked, passed, failed }: CaseCounts) {
  if (failed > 0) return { Icon: CircleX, colour: 'var(--color-failed)' };
  if (linked === 0) return { Icon: Eye, colour: 'var(--color-steel)' };
  if (passed === linked) return { Icon: CircleCheck, colour: 'var(--color-passed)' };
  return passed > 0
    ? { Icon: ListChecks, colour: 'var(--color-steel)' }
    : { Icon: CircleDashed, colour: 'var(--color-untested)' };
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
