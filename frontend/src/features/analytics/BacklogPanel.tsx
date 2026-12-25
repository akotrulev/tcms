import { Link as RouterLink } from 'react-router-dom';

import { useIssues } from '../../api/queries';
import type { IssueSummary } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Panel } from '../../components/PageHeader';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import { Button } from '../../components/ui';
import { StatusBadge } from '../tracker/StatusBadge';
import { TypeIcon } from '../tracker/TypeIcon';

/* The ids keep the name of the Overview this panel came from (plan 051, AC25). */
const TEST_ID = 'ProjectOverview';

/**
 * The unparented, story-level backlog — **and `solo-overview.html`'s "Quick tasks" is this panel.**
 *
 * The two mockups show the same rows under two headings, and which heading is right is decided by
 * one fact this panel reads: a project with **no epics** is a project whose whole backlog is
 * quick tasks — *"no epic, no story, no ceremony"* — and a project with epics has a backlog of work
 * that is not scheduled into one yet. So this is a filter over the same list, never a second
 * endpoint, which is what T7's own acceptance criterion asks for.
 *
 * **`unparented` is a flag on the wire, not `epicKey=null`.** An absent parameter already means
 * "don't filter", and a client cannot spell the difference — the contract says so at the parameter.
 */
export function BacklogPanel({ projectId }: { projectId: string }) {
  const backlog = useIssues(projectId, { unparented: true }, 'key');
  const epics = useIssues(projectId, { level: 'EPIC' }, 'key');

  /*
    Solo until proven otherwise would be wrong the other way: while the epics read is in flight
    `data` is undefined, and treating that as "no epics" would flash the quick-tasks heading on
    every load of every project that has them. An epic list that arrived and is empty is the only
    thing that means solo.
  */
  const solo = epics.data !== undefined && epics.data.length === 0;

  return (
    <Panel
      flush
      testId={`${TEST_ID}.Backlog`}
      title={
        <div className="flex flex-wrap items-center gap-2.5">
          <h2
            className="m-0 text-[13px] font-semibold tracking-[-.01em] text-ink"
            data-testid={`${TEST_ID}.Backlog.Title`}
          >
            {solo ? 'Quick tasks' : 'Unscheduled backlog'}
          </h2>
          <span className="text-[11.5px] text-ink-4">
            {solo ? 'no epic, no story, no ceremony' : 'no epic'}
          </span>
        </div>
      }
      actions={
        <Button asChild size="sm" data-testid={`${TEST_ID}.Backlog.All`}>
          <RouterLink to={`/projects/${projectId}/work`}>Open work table</RouterLink>
        </Button>
      }
    >
      <DataRegion
        testId={`${TEST_ID}.Backlog.Region`}
        state={{ ...backlog, refetch: () => void backlog.refetch() }}
        isEmpty={(data) => data.length === 0}
        empty={{
          kind: 'no-records',
          title: solo ? 'No tasks yet' : 'Nothing unscheduled',
          body: solo
            ? 'Everything here would be an issue with no epic above it. There are none.'
            : 'Every story-level issue in this project sits under an epic.',
        }}
      >
        {(data) => (
          <Table data-testid={`${TEST_ID}.Backlog.Table`}>
            <TableHead>
              <TableRow>
                <TableHeaderCell>Key</TableHeaderCell>
                <TableHeaderCell>Issue</TableHeaderCell>
                <TableHeaderCell>Status</TableHeaderCell>
                <TableHeaderCell align="right">Est</TableHeaderCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {data.map((issue) => (
                <BacklogRow key={issue.key} issue={issue} />
              ))}
            </TableBody>
          </Table>
        )}
      </DataRegion>
    </Panel>
  );
}

function BacklogRow({ issue }: { issue: IssueSummary }) {
  return (
    <TableRow data-testid={`${TEST_ID}.Backlog.Row`}>
      <TableCell>
        <Identifier variant="muted">{issue.key}</Identifier>
      </TableCell>
      <TableCell variant="title">
        <span className="flex items-center gap-1.5">
          <TypeIcon type={issue.type} />
          <RouterLink
            to={`/issues/${encodeURIComponent(issue.key)}`}
            className="text-inherit no-underline hover:text-steel hover:underline"
          >
            {issue.title}
          </RouterLink>
        </span>
      </TableCell>
      <TableCell>
        <StatusBadge status={issue.status} />
      </TableCell>
      <TableCell align="right">
        {issue.estimateHours != null ? (
          <Identifier variant="muted">{`${issue.estimateHours}h`}</Identifier>
        ) : (
          <span className="text-ink-4">&mdash;</span>
        )}
      </TableCell>
    </TableRow>
  );
}
