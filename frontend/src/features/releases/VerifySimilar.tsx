/** Plan 046, S4 — what may be the same defect. It is read, not chosen from: nothing here is preselected. */
import type { UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { SimilarToFinding } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { findingPath } from '../../lib/findingPaths';
import { similarReasonLabels } from '../../lib/labels';

const TEST_ID = 'VerifyFinding';

export function SimilarList({
  projectId,
  similar,
}: {
  projectId: string;
  similar: UseQueryResult<SimilarToFinding>;
}) {
  return (
    <section
      aria-labelledby="verify-similar"
      className="flex flex-col gap-1"
      data-testid={`${TEST_ID}.SimilarList`}
    >
      <h3 id="verify-similar" className="m-0 text-[12.5px] font-semibold text-ink">
        Similar
      </h3>
      <DataRegion
        testId={`${TEST_ID}.Similar`}
        state={{ ...similar, refetch: () => void similar.refetch() }}
        isEmpty={({ issues, findings }) => issues.length + findings.length === 0}
        empty={{ title: 'Nothing similar found' }}
      >
        {({ issues, findings }) => (
          <ul className="m-0 flex list-none flex-col gap-1 p-0 text-[12.5px] text-ink-2">
            {issues.map((issue) => (
              <li key={issue.key} className="flex flex-wrap items-baseline gap-x-2">
                <NewTabLink
                  to={`/issues/${encodeURIComponent(issue.key)}`}
                  testId={`${TEST_ID}.SimilarIssueLink`}
                >
                  <span className="font-mono">{issue.key}</span> {issue.title}
                </NewTabLink>
                <span className="text-[11.5px] text-ink-3">
                  {`${issue.statusName} · ${similarReasonLabels[issue.reason]}`}
                </span>
              </li>
            ))}
            {findings.map((other) => (
              <li key={other.id} className="flex flex-wrap items-baseline gap-x-2">
                <NewTabLink
                  to={findingPath(projectId, other.releaseId, other.id)}
                  testId={`${TEST_ID}.SimilarFindingLink`}
                >
                  <span className="font-mono">{`#${other.number}`}</span> {other.title}
                </NewTabLink>
                <span className="text-[11.5px] text-ink-3">Also to verify, from the same issue</span>
              </li>
            ))}
          </ul>
        )}
      </DataRegion>
    </section>
  );
}

/* A new tab, so that reading one does not lose the dialog and what was typed in it. */
function NewTabLink({ to, testId, children }: { to: string; testId: string; children: ReactNode }) {
  return (
    <RouterLink
      to={to}
      target="_blank"
      rel="noopener"
      data-testid={testId}
      className="text-steel no-underline hover:underline"
    >
      {children}
      <span aria-hidden> ↗</span>
      <span className="sr-only"> (opens in a new tab)</span>
    </RouterLink>
  );
}
