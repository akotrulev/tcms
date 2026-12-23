/**
 * Plan 045, S5 — one runbook test being written. A save over a test somebody else saved since shows
 * theirs and keeps what was typed (AC2); the next save replaces theirs.
 *
 * A check line of a sheet is named by the server, so an issue is added here as a whole; lines a test
 * already carries are kept and may be removed.
 */
import { useState } from 'react';
import { useAddRunbookTest, useRunbook, useUpdateRunbookTest } from '../../api/queries';
import type { RunbookTest, Stack } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { Button, Input, Textarea } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { refusalText } from '../../lib/refusalText';
import {
  BODY_LIMIT,
  draftOfTest,
  inputOfDraft,
  isChangedSince,
  testBlocker,
  TITLE_LIMIT,
  withWholeIssue,
} from './runbookDraft';
import { TheirText } from './TheirText';

const TEST_ID = 'Runbook';

export function TestEditor({
  projectId,
  areaId,
  test,
  stacks,
  onClose,
  onAdded,
}: {
  projectId: string;
  areaId: string | null;
  /** Absent for a new test. */
  test?: RunbookTest;
  stacks: readonly Stack[];
  onClose: () => void;
  onAdded?: (added: RunbookTest) => void;
}) {
  const book = useRunbook(projectId, areaId);
  const add = useAddRunbookTest(projectId, areaId);
  const update = useUpdateRunbookTest(projectId, areaId);
  const [start] = useState(() => draftOfTest(test));
  const [draft, setDraft] = useState(start);
  const [issueKey, setIssueKey] = useState('');
  const [theirs, setTheirs] = useState<RunbookTest | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  useUnsavedWork(JSON.stringify(draft) !== JSON.stringify(start), 'a runbook test');

  const saving = add.isPending || update.isPending;
  const blocker = testBlocker(draft);
  const name = test ? test.key : 'the new test';

  const save = async () => {
    setRefusal(null);
    try {
      if (test) await update.mutateAsync({ testId: test.id, input: inputOfDraft(draft) });
      else onAdded?.(await add.mutateAsync(inputOfDraft(draft)));
      onClose();
    } catch (error) {
      if (test && isChangedSince(error)) {
        const now = (await book.refetch()).data?.tests.find((held) => held.id === test.id);
        if (now) {
          setTheirs(now);
          setDraft((typed) => ({ ...typed, replaces: now.revisionId, retired: now.retired }));
          return;
        }
      }
      setRefusal(refusalText(error));
    }
  };

  const addIssue = () => {
    setDraft((typed) => ({ ...typed, carries: withWholeIssue(typed.carries, issueKey) }));
    setIssueKey('');
  };

  return (
    <form
      aria-label={test ? `Edit ${test.key}` : 'New test'}
      className="flex flex-col gap-2.5"
      data-testid={`${TEST_ID}.TestEditor`}
      onSubmit={(event) => {
        event.preventDefault();
        if (blocker === null && !saving) void save();
      }}
    >
      {theirs && (
        <TheirText
          writtenBy={theirs.writtenBy}
          writtenAt={theirs.writtenAt}
          title={theirs.title}
          body={theirs.body}
        />
      )}
      <label className="flex flex-col gap-1 text-[12px] text-ink-3">
        Title
        <Input
          autoFocus
          maxLength={TITLE_LIMIT}
          value={draft.title}
          onChange={(event) => setDraft({ ...draft, title: event.target.value })}
          data-testid={`${TEST_ID}.TitleInput`}
        />
      </label>
      <label className="flex flex-col gap-1 text-[12px] text-ink-3">
        What to arrange, do and expect (Markdown)
        <Textarea
          className="field-sizing-content max-h-[60vh] min-h-28 font-mono"
          maxLength={BODY_LIMIT}
          value={draft.body}
          onChange={(event) => setDraft({ ...draft, body: event.target.value })}
          data-testid={`${TEST_ID}.BodyInput`}
        />
      </label>

      <fieldset className="m-0 flex flex-col gap-1.5 border-0 p-0">
        <legend className="p-0 text-[12px] text-ink-3">Carries</legend>
        {draft.carries.length > 0 && (
          <ul className="m-0 flex list-none flex-col gap-1 p-0 text-[12.5px] text-ink-2">
            {draft.carries.map((carried) => (
              <li
                key={`${carried.issueKey}:${carried.checkId ?? ''}`}
                className="flex flex-wrap items-center gap-2"
              >
                <span className="min-w-0 flex-1">
                  {`${carried.issueKey}: ${carried.checkText ?? 'the issue as a whole'}`}
                </span>
                <Button
                  size="sm"
                  variant="quiet"
                  aria-label={`Stop carrying ${carried.issueKey}: ${carried.checkText ?? 'the issue as a whole'}`}
                  onClick={() =>
                    setDraft({ ...draft, carries: draft.carries.filter((held) => held !== carried) })
                  }
                  data-testid={`${TEST_ID}.RemoveCarriedButton`}
                >
                  Remove
                </Button>
              </li>
            ))}
          </ul>
        )}
        <div className="flex flex-wrap items-center gap-2">
          <Input
            className="w-[160px]"
            aria-label="Issue key to carry"
            placeholder="ACME-124"
            value={issueKey}
            onChange={(event) => setIssueKey(event.target.value)}
            onKeyDown={(event) => {
              if (event.key !== 'Enter') return;
              event.preventDefault();
              addIssue();
            }}
            data-testid={`${TEST_ID}.IssueKeyInput`}
          />
          <Button
            size="sm"
            disabled={issueKey.trim() === ''}
            onClick={addIssue}
            data-testid={`${TEST_ID}.AddIssueButton`}
          >
            Add issue
          </Button>
        </div>
      </fieldset>

      <label className="flex flex-col gap-1 text-[12px] text-ink-3">
        Test cases (keys, separated by commas)
        <Input
          value={draft.caseKeys}
          onChange={(event) => setDraft({ ...draft, caseKeys: event.target.value })}
          data-testid={`${TEST_ID}.CaseKeysInput`}
        />
      </label>
      <div className="flex flex-wrap items-center gap-4 text-[12px] text-ink-3">
        <label className="flex items-center gap-1.5">
          Stack
          <NativeSelect
            className="w-auto max-w-[200px]"
            value={draft.stackId ?? ''}
            onChange={(event) => setDraft({ ...draft, stackId: event.target.value || null })}
            data-testid={`${TEST_ID}.StackSelect`}
          >
            <option value="">Every stack</option>
            {draft.stackId && !stacks.some((stack) => stack.id === draft.stackId) && (
              <option value={draft.stackId}>Its stack</option>
            )}
            {stacks
              .filter((stack) => stack.archivedAt === null || stack.id === draft.stackId)
              .map((stack) => (
                <option key={stack.id} value={stack.id}>
                  {stack.name}
                </option>
              ))}
          </NativeSelect>
        </label>
        <label className="flex min-h-6 cursor-pointer items-center gap-2">
          <input
            type="checkbox"
            className="size-4 accent-steel"
            checked={draft.everyRun}
            onChange={(event) => setDraft({ ...draft, everyRun: event.target.checked })}
            data-testid={`${TEST_ID}.EveryRunCheckbox`}
          />
          Run at every cut
        </label>
      </div>

      {refusal && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-2">
        <Button
          size="sm"
          type="submit"
          aria-label={`Save ${name}`}
          disabled={blocker !== null || saving}
          aria-busy={saving}
          data-testid={`${TEST_ID}.SaveButton`}
        >
          {saving ? 'Saving…' : 'Save'}
        </Button>
        <Button
          size="sm"
          variant="quiet"
          disabled={saving}
          onClick={onClose}
          data-testid={`${TEST_ID}.CancelButton`}
        >
          Cancel
        </Button>
        {blocker !== null && <span className="text-[11.5px] text-ink-3">{blocker}</span>}
      </div>
    </form>
  );
}
