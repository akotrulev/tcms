import { useState } from 'react';
import { useStacks, useUpdateIssue } from '../../api/queries';
import type { Issue, Stack, StackRef } from '../../api/types';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { NativeSelect } from '../../components/ui/native-select';
import { isFrozen } from './issueFrozen';
import { refusalText } from '../../lib/refusalText';
import { SuggestedMark } from './SuggestedMark';

/**
 * The one picker both issue forms use: **active** stacks plus "— none —".
 *
 * The issue's own stack stays in the list when it has since been archived, labelled as such, so the
 * control never shows "none" for an issue that has one; it is disabled, because the server refuses
 * setting an archived stack (`stack-archived`) and the picker offers nothing it would refuse.
 */
export function StackSelect({
  id,
  stacks,
  current,
  value,
  onChange,
  disabled,
  title,
  testId,
}: {
  id: string;
  stacks: readonly Stack[];
  current?: StackRef | null;
  value: string;
  onChange: (stackId: string) => void;
  disabled?: boolean;
  title?: string;
  testId: string;
}) {
  const active = stacks.filter((stack) => !stack.archivedAt);
  const orphan = current && !active.some((stack) => stack.id === current.id) ? current : null;
  return (
    <NativeSelect
      id={id}
      value={value}
      disabled={disabled}
      title={title}
      data-testid={testId}
      onChange={(event) => onChange(event.target.value)}
    >
      <option value="">— none —</option>
      {orphan && (
        <option value={orphan.id} disabled>
          {`${orphan.name} (archived)`}
        </option>
      )}
      {active.map((stack) => (
        <option key={stack.id} value={stack.id}>
          {stack.name}
        </option>
      ))}
    </NativeSelect>
  );
}

/**
 * An issue's Stack on its detail page (plan 036). Not rendered for an epic — the caller decides by
 * the type's level — and read-only once the issue is in a release that is cut or closed.
 *
 * A change is one `PATCH`: the server moves an open-release membership to the new stack's open
 * release, keeping targeting or in, and clearing the stack clears the release with it.
 */
export function StackField({ issue }: { issue: Issue }) {
  const stacks = useStacks(issue.projectId);
  const update = useUpdateIssue(issue.key);
  const [refusal, setRefusal] = useState<string | null>(null);
  const mark = issue.suggested.includes('STACK') ? <SuggestedMark /> : undefined;

  if (isFrozen(issue)) {
    return (
      <Field label="Stack" htmlFor="Issue-stack" help={mark}>
        <span id="Issue-stack" data-testid="Issue.Stack.Frozen" className="text-[12.5px] text-ink-2">
          {issue.stack?.name ?? '—'}
        </span>
      </Field>
    );
  }

  return (
    <PermissionGate projectId={issue.projectId} permission="issue:write">
      {({ allowed, reason }) => (
        <Field label="Stack" htmlFor="Issue-stack" error={refusal ?? undefined} help={mark}>
          <StackSelect
            id="Issue-stack"
            stacks={stacks.data ?? []}
            current={issue.stack}
            value={issue.stackId ?? ''}
            disabled={!allowed || update.isPending || stacks.isPending}
            title={allowed ? undefined : reason}
            testId="Issue.Stack.Select"
            onChange={(stackId) => {
              setRefusal(null);
              update.mutate(
                { stackId: stackId === '' ? null : stackId },
                { onError: (error) => setRefusal(refusalText(error)) },
              );
            }}
          />
          {stacks.isError && (
            <Banner tone="warn" className="mt-2" data-testid="Issue.Stack.Failed">
              <span>The stacks did not load, so the picker is empty.</span>
            </Banner>
          )}
        </Field>
      )}
    </PermissionGate>
  );
}
