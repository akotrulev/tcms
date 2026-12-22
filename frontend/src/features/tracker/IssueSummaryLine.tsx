/** Plan 040, S1: the plain summary under an issue's title, edited in place. */
import { useState } from 'react';
import { useUpdateIssue } from '../../api/queries';
import type { Issue } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { Button, Input } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { SuggestedMark } from './SuggestedMark';

export function IssueSummaryLine({ issue }: { issue: Issue }) {
  const gate = useCan(issue.projectId);
  const update = useUpdateIssue(issue.key);
  const [draft, setDraft] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string>();

  const shown = update.isPending ? update.variables.summary : issue.summary;
  const writable = gate.can('issue:write');

  const save = (event: React.FormEvent) => {
    event.preventDefault();
    const summary = draft?.trim() || null;
    setDraft(null);
    if (summary === (issue.summary ?? null)) return;
    update.mutate({ summary }, { onError: (error) => setRefusal(refusalText(error)) });
  };

  if (draft !== null) {
    return (
      <form onSubmit={save} className="mb-3 flex flex-wrap items-center gap-2">
        <Input
          autoFocus
          aria-label="Summary"
          className="min-w-0 flex-1"
          maxLength={200}
          value={draft}
          onChange={(event) => setDraft(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Escape') setDraft(null);
          }}
          data-testid="Issue.Summary.Input"
        />
        <Button type="submit" size="sm" variant="primary" data-testid="Issue.Summary.SaveButton">
          Save
        </Button>
        <Button size="sm" onClick={() => setDraft(null)} data-testid="Issue.Summary.CancelButton">
          Cancel
        </Button>
      </form>
    );
  }

  if (!shown && !writable) return null;

  return (
    <div className="mb-3">
      <div className="flex flex-wrap items-center gap-2 text-[13.5px]">
        {writable ? (
          <button
            type="button"
            title="Edit the summary"
            disabled={update.isPending}
            className={`min-w-0 cursor-text text-left ${shown ? 'text-ink-2' : 'text-ink-4'}`}
            onClick={() => {
              setRefusal(undefined);
              setDraft(issue.summary ?? '');
            }}
            data-testid="Issue.Summary"
          >
            {shown || 'Add a one-line summary'}
          </button>
        ) : (
          <span className="text-ink-2" data-testid="Issue.Summary">
            {shown}
          </span>
        )}
        {issue.suggested.includes('SUMMARY') && <SuggestedMark />}
      </div>
      {refusal && (
        <p role="alert" className="m-0 mt-1 text-[12px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
    </div>
  );
}
