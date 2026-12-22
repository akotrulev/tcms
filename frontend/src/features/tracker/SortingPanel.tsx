/**
 * Plan 040, S1: an issue's area and audience, the proposed area, **Confirm** and the wait.
 *
 * A write sends only the field the person changed: the server marks every field it is sent as
 * confirmed, so resending an untouched suggestion would confirm it.
 */
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import {
  useAcceptAreaProposal,
  useAssist,
  useClassification,
  useConfirmIssueSorting,
  useUpdateIssue,
} from '../../api/queries';
import type { Issue } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { refusalText } from '../../lib/refusalText';
import { SuggestedMark } from './SuggestedMark';

const DIMENSIONS = {
  area: { label: 'Area', field: 'areaId', mark: 'AREA', testId: 'Issue.AreaSelect' },
  audience: { label: 'Audience', field: 'audienceId', mark: 'AUDIENCE', testId: 'Issue.AudienceSelect' },
} as const;

export function SortingPanel({ issue }: { issue: Issue }) {
  const lists = useClassification(issue.projectId);

  return (
    <Panel title="Area and audience" testId="Issue.Sorting">
      <div className="flex flex-col gap-3">
        {issue.sortingPending && <SortingPending projectId={issue.projectId} />}
        <DimensionField issue={issue} dimension="area" />
        {issue.proposedArea && <ProposedArea issue={issue} name={issue.proposedArea} />}
        <DimensionField issue={issue} dimension="audience" />
        {lists.isError && (
          <Banner tone="warn" data-testid="Issue.Sorting.Failed">
            <span>The lists did not load, so there is nothing to choose from.</span>
            <Button size="sm" onClick={() => void lists.refetch()} data-testid="Issue.Sorting.RetryButton">
              Retry
            </Button>
          </Banner>
        )}
        {issue.suggested.length > 0 && <ConfirmButton issue={issue} />}
      </div>
    </Panel>
  );
}

function DimensionField({ issue, dimension }: { issue: Issue; dimension: keyof typeof DIMENSIONS }) {
  const { label, field, mark, testId } = DIMENSIONS[dimension];
  const lists = useClassification(issue.projectId);
  const update = useUpdateIssue(issue.key);
  const [refusal, setRefusal] = useState<string>();

  const current = issue[dimension];
  const values = lists.data?.find((list) => list.key === dimension)?.values ?? [];
  const value = update.isPending ? (update.variables[field] ?? '') : (current?.id ?? '');
  const id = `Issue-${dimension}`;

  return (
    <PermissionGate projectId={issue.projectId} permission="issue:write">
      {({ allowed, reason }) => (
        <Field
          label={label}
          htmlFor={id}
          error={refusal}
          help={issue.suggested.includes(mark) ? <SuggestedMark /> : undefined}
        >
          <NativeSelect
            id={id}
            value={value}
            disabled={!allowed || update.isPending || lists.isPending}
            title={allowed ? undefined : reason}
            data-testid={testId}
            onChange={(event) => {
              setRefusal(undefined);
              update.mutate(
                { [field]: event.target.value || null },
                { onError: (error) => setRefusal(refusalText(error)) },
              );
            }}
          >
            <option value="">— none —</option>
            {/* The issue's own value shows before the list arrives, or if it did not. */}
            {current && !values.some((entry) => entry.id === current.id) && (
              <option value={current.id}>{current.name}</option>
            )}
            {values.map((entry) => (
              <option key={entry.id} value={entry.id}>
                {entry.name}
              </option>
            ))}
          </NativeSelect>
        </Field>
      )}
    </PermissionGate>
  );
}

/** Anyone on the project may pick an existing area instead; adding the proposed one is a Manager's. */
function ProposedArea({ issue, name }: { issue: Issue; name: string }) {
  const gate = useCan(issue.projectId);
  const accept = useAcceptAreaProposal(issue.projectId);

  return (
    <div className="flex flex-wrap items-center gap-2 text-[12.5px] text-ink-2">
      <span data-testid="Issue.ProposedArea">{`Proposed new area: ${name}`}</span>
      {gate.can('project:settings') && (
        <Button
          size="sm"
          disabled={accept.isPending}
          aria-label={`Add the area ${name}`}
          onClick={() => accept.mutate({ name })}
          data-testid="Issue.AddProposedAreaButton"
        >
          Add
        </Button>
      )}
    </div>
  );
}

function ConfirmButton({ issue }: { issue: Issue }) {
  const confirm = useConfirmIssueSorting(issue.key);

  return (
    <PermissionGate projectId={issue.projectId} permission="issue:write">
      {({ allowed }) => (
        <Button
          size="sm"
          variant="primary"
          disabled={!allowed || confirm.isPending}
          onClick={() => confirm.mutate()}
          data-testid="Issue.ConfirmSortingButton"
        >
          Confirm
        </Button>
      )}
    </PermissionGate>
  );
}

/** Said only with AI on: with it off nothing sorts, so there is nothing to wait for. */
function SortingPending({ projectId }: { projectId: string }) {
  const assist = useAssist();
  if (!assist.data?.enabled) return null;

  return (
    <p className="m-0 text-[12.5px] text-ink-3" data-testid="Issue.SortingPending">
      {'Waiting to be sorted. '}
      <RouterLink to={`/projects/${projectId}/ai`} className="text-steel">
        AI work
      </RouterLink>
    </p>
  );
}
