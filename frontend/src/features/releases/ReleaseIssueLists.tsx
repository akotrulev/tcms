import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import {
  useExcludeFromRelease,
  useIncludeInRelease,
  useReleaseIssues,
} from '../../api/queries';
import type { IssueSummary, Release } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner, Table, TableBody, TableCell, TableHead, TableHeaderCell, TableRow } from '../../components/kit';
import { Button } from '../../components/ui';
import { issueReleaseStateLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';

const TEST_ID = 'Release.Issues';

/**
 * The release's two lists: **In the release** and **Targeting**, from one read of the issues that
 * target or are in it, split on `releaseState`. "Move in" and "Move out" (`issue:write`) switch an
 * issue between them; both are absent once the release is cut or closed, because the issues of a
 * frozen release do not move.
 *
 * A refusal is the server's own sentence (`release-frozen`, `release-not-open`) on a banner above
 * the lists; the lists themselves keep rendering.
 */
export function ReleaseIssueLists({ projectId, release }: { projectId: string; release: Release }) {
  const issues = useReleaseIssues(projectId, release.id);
  const include = useIncludeInRelease();
  const exclude = useExcludeFromRelease();
  const [refusal, setRefusal] = useState<string | null>(null);

  const open = release.status === 'OPEN';
  const pending = include.isPending || exclude.isPending;
  const move = (action: typeof include | typeof exclude, key: string) => {
    setRefusal(null);
    action.mutate(key, { onError: (error) => setRefusal(refusalText(error)) });
  };

  return (
    <div className="mb-4 flex flex-col gap-4" data-testid={TEST_ID}>
      {refusal && (
        <Banner tone="bad" data-testid={`${TEST_ID}.Refused`}>
          <span role="alert">{refusal}</span>
        </Banner>
      )}
      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{ ...issues, refetch: () => void issues.refetch() }}
      >
        {(rows) => (
          <div className="grid gap-4 lg:grid-cols-2">
            <IssueSection
              testId={`${TEST_ID}.In`}
              title={issueReleaseStateLabels.IN}
              empty="Nothing is in this release yet."
              issues={rows.filter((issue) => issue.releaseState === 'IN')}
              projectId={projectId}
              action={
                open
                  ? { label: 'Move out', pending, onAct: (key) => move(exclude, key) }
                  : undefined
              }
            />
            <IssueSection
              testId={`${TEST_ID}.Targeting`}
              title={issueReleaseStateLabels.TARGETING}
              empty="No issue is waiting to go in."
              issues={rows.filter((issue) => issue.releaseState === 'TARGETING')}
              projectId={projectId}
              action={
                open ? { label: 'Move in', pending, onAct: (key) => move(include, key) } : undefined
              }
            />
          </div>
        )}
      </DataRegion>
    </div>
  );
}

function IssueSection({
  testId,
  title,
  empty,
  issues,
  projectId,
  action,
}: {
  testId: string;
  title: string;
  empty: string;
  issues: readonly IssueSummary[];
  projectId: string;
  action: { label: string; pending: boolean; onAct: (key: string) => void } | undefined;
}) {
  return (
    <section className="overflow-hidden rounded-lg border border-line bg-panel" data-testid={testId}>
      <h2
        data-testid={`${testId}.Title`}
        className="m-0 border-b border-line bg-field/60 px-3.5 py-2 text-[12.5px] font-semibold text-ink"
      >
        {`${title} · ${issues.length}`}
      </h2>
      {issues.length === 0 ? (
        <p className="m-0 px-3.5 py-3 text-[12.5px] text-ink-3" data-testid={`${testId}.Empty`}>
          {empty}
        </p>
      ) : (
        <Table className="min-w-0">
          <TableHead>
            <TableRow>
              <TableHeaderCell>Issue</TableHeaderCell>
              <TableHeaderCell>Status</TableHeaderCell>
              {action && <TableHeaderCell>
                <span className="sr-only">Action</span>
              </TableHeaderCell>}
            </TableRow>
          </TableHead>
          <TableBody>
            {issues.map((issue) => (
              <TableRow key={issue.key} data-testid={`${testId}.Row`}>
                <TableCell variant="title">
                  <RouterLink
                    to={`/issues/${encodeURIComponent(issue.key)}`}
                    data-testid={`${testId}.Row.Issue`}
                    className="text-inherit no-underline hover:text-steel hover:underline"
                  >
                    <span className="font-mono">{issue.key}</span>
                    {` · ${issue.title}`}
                  </RouterLink>
                </TableCell>
                <TableCell>{issue.status.name}</TableCell>
                {action && (
                  <TableCell>
                    <PermissionGate projectId={projectId} permission="issue:write">
                      {({ allowed, reason }) => (
                        <Button
                          size="sm"
                          disabled={!allowed || action.pending}
                          title={allowed ? undefined : reason}
                          aria-label={`${action.label} ${issue.key}`}
                          data-testid={`${testId}.Row.${action.label === 'Move in' ? 'MoveIn' : 'MoveOut'}`}
                          onClick={() => action.onAct(issue.key)}
                        >
                          {action.label}
                        </Button>
                      )}
                    </PermissionGate>
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </section>
  );
}
