/** Plan 046, S4 — the new bug's title, priority, stack and area, shown and editable. */
import type { Finding, Priority } from '../../api/types';
import { Button } from '../../components/ui';
import { Input } from '../../components/ui/input';
import { NativeSelect } from '../../components/ui/native-select';
import { priorityLabels } from '../../lib/labels';
import { Field } from './FindingReportForm';
import type { NewBug } from './useNewBug';

const TEST_ID = 'VerifyFinding';

export function NewBugFields({
  bug,
  finding,
  errors,
}: {
  bug: NewBug;
  finding: Finding;
  /** The server's field errors, by member name. */
  errors: Record<string, string[]> | null;
}) {
  const { values, edit, stacks, lists, foundIn } = bug;
  const offered = (stacks.data ?? []).filter(
    (stack) => stack.archivedAt === null || stack.id === values.stackId,
  );
  const areas = lists.data?.find((list) => list.key === 'area')?.values ?? [];

  return (
    <div className="flex flex-col gap-3">
      <Field label="Title" error={errors?.title}>
        {(control) => (
          <Input
            {...control}
            data-testid={`${TEST_ID}.TitleInput`}
            maxLength={200}
            value={values.title}
            onChange={(event) => edit('title', event.target.value)}
          />
        )}
      </Field>
      <div className="grid gap-3 sm:grid-cols-3">
        <Field label="Priority" error={errors?.priority}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={`${TEST_ID}.PrioritySelect`}
              value={values.priority}
              onChange={(event) => edit('priority', event.target.value as Priority)}
            >
              {Object.entries(priorityLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </NativeSelect>
          )}
        </Field>
        <Field label="Stack" error={errors?.stackId}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={`${TEST_ID}.StackSelect`}
              value={values.stackId}
              onChange={(event) => edit('stackId', event.target.value)}
            >
              <option value="">Not sure</option>
              {offered.map((stack) => (
                <option key={stack.id} value={stack.id}>
                  {stack.name}
                </option>
              ))}
              {values.stackId && !offered.some((stack) => stack.id === values.stackId) && (
                <option value={values.stackId}>Unknown stack</option>
              )}
            </NativeSelect>
          )}
        </Field>
        <Field label="Area" error={errors?.areaId}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={`${TEST_ID}.AreaSelect`}
              value={values.areaId}
              onChange={(event) => edit('areaId', event.target.value)}
            >
              <option value="">No area</option>
              {areas.map((area) => (
                <option key={area.id} value={area.id}>
                  {area.name}
                </option>
              ))}
              {values.areaId && !areas.some((area) => area.id === values.areaId) && (
                <option value={values.areaId}>{finding.areaName ?? 'Unknown area'}</option>
              )}
            </NativeSelect>
          )}
        </Field>
      </div>
      {stacks.isError && (
        <Unread what="The stacks could not be read." onRetry={() => void stacks.refetch()} />
      )}
      {lists.isError && (
        <Unread what="The areas could not be read." onRetry={() => void lists.refetch()} />
      )}
      {foundIn?.isError && (
        <Unread
          what={`${finding.foundInKey} could not be read, so its stack is not offered.`}
          onRetry={() => void foundIn.refetch()}
        />
      )}
    </div>
  );
}

function Unread({ what, onRetry }: { what: string; onRetry: () => void }) {
  return (
    <p role="alert" className="m-0 flex flex-wrap items-center gap-2 text-[12px] text-ink-2">
      {what}
      <Button size="sm" onClick={onRetry} data-testid={`${TEST_ID}.RetryButton`}>
        Try again
      </Button>
    </p>
  );
}
