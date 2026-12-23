/**
 * Plan 044, S3 — per stack, what a tester's assistant is told to do: the stack's own text, or the
 * built-in procedure while it has none.
 */
import { useState } from 'react';
import { useUpdateStack } from '../../api/queries';
import type { Attachment, Stack } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button, Textarea } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { DEFAULT_TEST_PROCEDURE } from './defaultTestProcedure';

const TEST_ID = 'StackSettings';

/** The contract's limit on `testProcedure`. */
const LIMIT = 10_000;

/** The built-in procedure names no file. */
const NO_FILES: Attachment[] = [];

export function TestProcedurePanel({
  projectId,
  stacks,
}: {
  projectId: string;
  stacks: readonly Stack[];
}) {
  if (stacks.length === 0) return null;
  return (
    <Panel title="Test procedure" testId={`${TEST_ID}.Procedures`}>
      <p className="m-0 mb-2 text-[12.5px] text-ink-3">
        What a tester’s assistant is told to do with a release of the stack.
      </p>
      <ul className="m-0 flex list-none flex-col gap-4 p-0">
        {stacks.map((stack) => (
          <StackProcedure key={stack.id} projectId={projectId} stack={stack} />
        ))}
      </ul>
    </Panel>
  );
}

function StackProcedure({ projectId, stack }: { projectId: string; stack: Stack }) {
  const update = useUpdateStack(projectId);
  const [draft, setDraft] = useState<string | null>(null);
  const saved = stack.testProcedure ?? '';
  const dirty = draft !== null && draft !== saved;
  useUnsavedWork(dirty, 'a test procedure');

  const save = (testProcedure: string | null) => {
    const sent = draft;
    update.mutate(
      { stackId: stack.id, input: { name: stack.name, testProcedure } },
      {
        onSuccess: () => {
          /* What was typed after the press is kept. */
          setDraft((current) => (current === sent ? null : current));
          toast(testProcedure === null ? 'The default procedure is back' : 'Procedure saved', {
            variant: 'success',
          });
        },
      },
    );
  };

  return (
    <li className="flex flex-col gap-2">
      <label htmlFor={`procedure-${stack.id}`} className="text-[13px] font-semibold text-ink">
        {`Test procedure for ${stack.name}`}
      </label>
      <Textarea
        id={`procedure-${stack.id}`}
        className="min-h-28 font-mono"
        maxLength={LIMIT}
        placeholder="The default procedure applies. Write here to replace it."
        value={draft ?? saved}
        onChange={(event) => setDraft(event.target.value)}
        data-testid={`${TEST_ID}.ProcedureEditor`}
      />
      {update.isError && (
        <Banner tone="bad" data-testid={`${TEST_ID}.ProcedureError`}>
          <span role="alert">{refusalText(update.error)}</span>
        </Banner>
      )}
      <div className="flex flex-wrap gap-2">
        <Button
          size="sm"
          variant="primary"
          aria-label={`Save the test procedure for ${stack.name}`}
          disabled={!dirty || update.isPending}
          onClick={() => save(draft?.trim() ? draft : null)}
          data-testid={`${TEST_ID}.ProcedureSaveButton`}
        >
          Save
        </Button>
        <Button
          size="sm"
          aria-label={`Use the default test procedure for ${stack.name}`}
          disabled={stack.testProcedure === null || update.isPending}
          onClick={() => save(null)}
          data-testid={`${TEST_ID}.ProcedureResetButton`}
        >
          Use the default
        </Button>
      </div>
      {stack.testProcedure === null && (
        <div
          className="rounded-md border border-line bg-field/60 px-3 py-2 text-[12.5px] text-ink-2"
          data-testid={`${TEST_ID}.DefaultProcedure`}
        >
          <p className="m-0 font-semibold">Default procedure, in use now</p>
          <MarkdownText text={DEFAULT_TEST_PROCEDURE} attachments={NO_FILES} />
        </div>
      )}
    </li>
  );
}
