/**
 * Plan 045, S5 — one test of a runbook: its line in the list and, opened, its text, what it carries,
 * **Edit**, **Retire** or **Restore**, and its history.
 */
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useUpdateRunbookTest } from '../../api/queries';
import type { RunbookTest, Stack } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { Badge } from '../../components/kit';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { runOutcomeLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { useFocusOnClose } from '../releases/useFocusOnClose';
import { History } from './History';
import { inputOfTest } from './runbookDraft';
import { TestEditor } from './TestEditor';

const TEST_ID = 'Runbook';

export function TestItem({
  projectId,
  areaId,
  test,
  stacks,
  open,
  onToggle,
  onRetired,
}: {
  projectId: string;
  areaId: string | null;
  test: RunbookTest;
  stacks: readonly Stack[];
  open: boolean;
  onToggle: () => void;
  /** The row may leave the list, taking the focus with it. */
  onRetired: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const editButton = useFocusOnClose(editing);
  const stack = stacks.find((held) => held.id === test.stackId);

  return (
    <li className="border-t border-line py-2 first:border-t-0">
      <div className="flex flex-wrap items-center gap-2">
        <h3 className="m-0 min-w-0 text-[13px] font-semibold text-ink">
          <button
            type="button"
            className="min-h-6 cursor-pointer border-0 bg-transparent p-0 text-left text-ink"
            aria-expanded={open}
            onClick={onToggle}
            data-testid={`${TEST_ID}.TestButton`}
          >
            <span className="mr-2 font-mono text-[12px] font-normal text-ink-3">{test.key}</span>
            <span>{test.title}</span>
          </button>
        </h3>
        {test.everyRun && <Badge tone="plain">Every run</Badge>}
        {stack && <Badge tone="plain">{stack.name}</Badge>}
        {test.retired && <Badge tone="plain">Retired</Badge>}
        {test.changedSinceYourRun && <Badge tone="steel">Changed since your run</Badge>}
        <span className="ml-auto text-[11.5px] text-ink-3">
          {test.lastResult ? `Last result: ${runOutcomeLabels[test.lastResult]}` : 'Never run'}
        </span>
      </div>
      {open && (
        <div className="mt-2 pl-3">
          {editing ? (
            <TestEditor
              projectId={projectId}
              areaId={areaId}
              test={test}
              stacks={stacks}
              onClose={() => setEditing(false)}
            />
          ) : (
            <TestDetail
              projectId={projectId}
              areaId={areaId}
              test={test}
              editButton={editButton}
              onEdit={() => setEditing(true)}
              onRetired={onRetired}
            />
          )}
        </div>
      )}
    </li>
  );
}

function TestDetail({
  projectId,
  areaId,
  test,
  editButton,
  onEdit,
  onRetired,
}: {
  projectId: string;
  areaId: string | null;
  test: RunbookTest;
  editButton: React.Ref<HTMLButtonElement>;
  onEdit: () => void;
  onRetired: () => void;
}) {
  const update = useUpdateRunbookTest(projectId, areaId);
  /* Apart from `update`: the history says its own refusal. */
  const restore = useUpdateRunbookTest(projectId, areaId);

  const toggleRetired = () =>
    update.mutate(
      { testId: test.id, input: inputOfTest(test, { retired: !test.retired }) },
      {
        onSuccess: (saved) => {
          toast(saved.retired ? `${saved.key} retired` : `${saved.key} restored`, {
            variant: 'success',
          });
          if (saved.retired) onRetired();
        },
      },
    );

  return (
    <div className="flex flex-col gap-2 text-[12.5px] text-ink-2">
      <MarkdownText text={test.body} attachments={[]} />
      {test.carries.length === 0 ? (
        <p className="m-0 text-ink-3">Carries no issue.</p>
      ) : (
        <ul aria-label={`Carried by ${test.key}`} className="m-0 list-none p-0">
          {test.carries.map((carried) => (
            <li key={`${carried.issueKey}:${carried.checkId ?? ''}`}>
              <RouterLink
                to={`/issues/${encodeURIComponent(carried.issueKey)}`}
                data-testid={`${TEST_ID}.IssueLink`}
                className="mr-2 font-mono text-[12px] text-steel no-underline hover:underline"
              >
                {carried.issueKey}
              </RouterLink>
              {carried.checkText ?? 'the issue as a whole'}
            </li>
          ))}
        </ul>
      )}
      {test.caseKeys.length > 0 && (
        <p className="m-0 flex flex-wrap items-center gap-x-2">
          <span className="text-ink-3">Test cases:</span>
          {test.caseKeys.map((key) => (
            <RouterLink
              key={key}
              to={`/projects/${projectId}/cases?q=${encodeURIComponent(key)}`}
              data-testid={`${TEST_ID}.CaseLink`}
              className="font-mono text-[12px] text-steel no-underline hover:underline"
            >
              {key}
            </RouterLink>
          ))}
        </p>
      )}
      <p className="m-0 text-[11.5px] text-ink-3">
        {`Written by ${test.writtenBy.displayName}${test.byAssistant ? '’s assistant' : ''}, ${formatDateTime(test.writtenAt)}`}
      </p>
      <div className="flex flex-wrap items-center gap-2">
        <Button
          ref={editButton}
          size="sm"
          aria-label={`Edit ${test.key}`}
          disabled={update.isPending}
          onClick={onEdit}
          data-testid={`${TEST_ID}.EditTestButton`}
        >
          Edit
        </Button>
        <Button
          size="sm"
          variant="quiet"
          aria-label={`${test.retired ? 'Restore' : 'Retire'} ${test.key}`}
          disabled={update.isPending}
          aria-busy={update.isPending}
          onClick={toggleRetired}
          data-testid={`${TEST_ID}.RetireButton`}
        >
          {test.retired ? 'Restore' : 'Retire'}
        </Button>
      </div>
      {update.isError && (
        <p role="alert" className="m-0 text-[color:var(--color-failed)]">
          {refusalText(update.error)}
        </p>
      )}
      <History
        projectId={projectId}
        areaId={areaId}
        testId={test.id}
        of={test.key}
        currentRevisionId={test.revisionId}
        onRestore={(revision) =>
          restore.mutateAsync({
            testId: test.id,
            input: inputOfTest(test, {
              title: revision.title ?? test.title,
              body: revision.body,
              carries: revision.carries,
            }),
          })
        }
        locator={`${TEST_ID}.History`}
      />
    </div>
  );
}
