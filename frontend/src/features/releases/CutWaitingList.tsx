import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { useAddWaitingIssue, useStacks } from '../../api/queries';
import type { CutPreview } from '../../api/types';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { mergeWaitingMarkLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';

const TEST_ID = 'CutRelease';

type Waiting = CutPreview['waiting'][number];

/**
 * Merged work outside the release (AC4): this stack's, and the issues with no stack. **Add to
 * release** includes one; an issue with no stack is given the chosen one first, and goes to that
 * stack's open release.
 */
export function CutWaitingList({
  projectId,
  releaseId,
  stack,
  waiting,
}: {
  projectId: string;
  releaseId: string;
  /** The stack being cut — the choice an issue with no stack starts on. */
  stack: { id: string; name: string };
  waiting: readonly Waiting[];
}) {
  const add = useAddWaitingIssue(projectId, releaseId);
  const announce = useAnnounce();
  const stacks = useStacks(projectId, {
    enabled: waiting.some((issue) => issue.stackId === null),
  });
  const choices = stacks.data ?? [stack];

  return (
    <section
      aria-label="Waiting outside this release"
      data-testid={`${TEST_ID}.WaitingList`}
      className="overflow-hidden rounded-xl border border-line bg-panel"
    >
      <h2 className="m-0 border-b border-line px-3.5 py-2 text-[13px] font-semibold text-ink">
        {`Waiting outside this release · ${waiting.length}`}
      </h2>
      {add.error && (
        <Banner tone="bad" className="m-2" data-testid={`${TEST_ID}.WaitingError`}>
          <span role="alert">{`${add.variables.key}: ${refusalText(add.error)}`}</span>
        </Banner>
      )}
      <ul className="m-0 list-none p-0">
        {waiting.map((issue) => (
          <WaitingRow
            key={issue.key}
            issue={issue}
            stackId={stack.id}
            choices={choices}
            pending={add.isPending}
            onAdd={(stackId) =>
              add.mutate(
                { key: issue.key, stackId },
                { onSuccess: () => announce(`${issue.key} added to its release`) },
              )
            }
          />
        ))}
      </ul>
    </section>
  );
}

function WaitingRow({
  issue,
  stackId,
  choices,
  pending,
  onAdd,
}: {
  issue: Waiting;
  stackId: string;
  choices: readonly { id: string; name: string }[];
  pending: boolean;
  /** The stack to give the issue first, or null when it has one. */
  onAdd: (stackId: string | null) => void;
}) {
  const [chosen, setChosen] = useState(stackId);

  return (
    <li className="flex flex-wrap items-center gap-2 border-t border-line px-3.5 py-2 first:border-t-0">
      <RouterLink
        to={`/issues/${encodeURIComponent(issue.key)}`}
        data-testid={`${TEST_ID}.WaitingIssue`}
        className="font-mono text-[12px] text-steel no-underline hover:underline"
      >
        {issue.key}
      </RouterLink>
      <span className="min-w-0 flex-1 text-[13px] text-ink">{issue.title}</span>
      <span className="text-[11.5px] text-ink-3">{`Merged · ${mergeWaitingMarkLabels[issue.reason]}`}</span>
      {issue.stackId === null && (
        <NativeSelect
          aria-label={`Stack for ${issue.key}`}
          className="w-auto"
          value={chosen}
          onChange={(event) => setChosen(event.target.value)}
          data-testid={`${TEST_ID}.WaitingStackSelect`}
        >
          {choices.map((choice) => (
            <option key={choice.id} value={choice.id}>
              {choice.name}
            </option>
          ))}
        </NativeSelect>
      )}
      <Button
        size="sm"
        disabled={pending}
        aria-label={`Add ${issue.key} to release`}
        onClick={() => onAdd(issue.stackId === null ? chosen : null)}
        data-testid={`${TEST_ID}.AddWaitingButton`}
      >
        Add to release
      </Button>
    </li>
  );
}
