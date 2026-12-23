/**
 * Plan 046, S4 — the open issue that already describes the finding: one of the similar ones, or one found by
 * searching the project.
 */
import { useState } from 'react';
import { useIssueSearch } from '../../api/queries';
import type { SimilarIssue } from '../../api/types';
import { Button } from '../../components/ui';
import { Input } from '../../components/ui/input';
import { useDebouncedValue } from '../../lib/useDebouncedValue';
import { Choice, Choices } from './checkDrawerParts';
import { Field } from './FindingReportForm';

const TEST_ID = 'VerifyFinding';

export interface PickedIssue {
  key: string;
  title: string;
}

export function IssuePicker({
  projectId,
  similar,
  picked,
  onPick,
}: {
  projectId: string;
  similar: readonly SimilarIssue[];
  picked: PickedIssue | null;
  onPick: (issue: PickedIssue) => void;
}) {
  const [term, setTerm] = useState('');
  const searched = useDebouncedValue(term.trim(), 250);
  const search = useIssueSearch(searched, 10);
  /* The server refuses an epic and a done issue, and another project's is not this finding's. */
  const found = (searched ? (search.data ?? []) : []).filter(
    (hit) => hit.projectId === projectId && hit.typeLevel !== 'EPIC' && hit.status.kind !== 'DONE',
  );
  const offered = new Map<string, PickedIssue>(
    [...similar, ...(picked ? [picked] : []), ...found].map((issue) => [issue.key, issue]),
  );

  return (
    <div className="flex flex-col gap-2" data-testid={`${TEST_ID}.IssuePicker`}>
      {offered.size > 0 && (
        <Choices legend="The issue that already describes it">
          {[...offered.values()].map(({ key, title }) => (
            <Choice
              key={key}
              name="verify-issue"
              label={`${key} ${title}`}
              checked={picked?.key === key}
              onChoose={() => onPick({ key, title })}
              testId={`${TEST_ID}.IssueRadio`}
            />
          ))}
        </Choices>
      )}
      <Field label="Search issues" hint="By key or title.">
        {(control) => (
          <Input
            {...control}
            type="search"
            data-testid={`${TEST_ID}.IssueSearchInput`}
            value={term}
            onChange={(event) => setTerm(event.target.value)}
            /* Enter here is a search, never the confirmation of the dialog around it. */
            onKeyDown={(event) => {
              if (event.key === 'Enter') event.preventDefault();
            }}
          />
        )}
      </Field>
      {searched && search.isFetching && (
        <p role="status" className="m-0 text-[12px] text-ink-3">
          Searching…
        </p>
      )}
      {searched && search.isError && (
        <p role="alert" className="m-0 flex flex-wrap items-center gap-2 text-[12px] text-ink-2">
          The search failed.
          <Button size="sm" onClick={() => void search.refetch()} data-testid={`${TEST_ID}.SearchRetry`}>
            Try again
          </Button>
        </p>
      )}
      {searched && search.isSuccess && found.length === 0 && (
        <p className="m-0 text-[12px] text-ink-3">No open issue of this project matches.</p>
      )}
    </div>
  );
}
