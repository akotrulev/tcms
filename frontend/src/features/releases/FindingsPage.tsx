/**
 * Plan 046, S2 — a release's findings, filtered by what the address says. It opens on what is left to verify.
 */
import type { ReactNode } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import {
  useFindings,
  useProjectMembers,
  useReleaseContents,
  useStacks,
} from '../../api/queries';
import type { FindingSummary, Stack } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { DataRegion, EmptyState } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import {
  Table,
  TableBody,
  TableCell,
  TableFoot,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import { Button, Skeleton } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { findingPath } from '../../lib/findingPaths';
import { plural } from '../../lib/format';
import { findingKindLabels, findingStatusLabels, priorityLabels } from '../../lib/labels';
import { FindingKindMark, FindingStatusMark, IncompleteMark } from './IssueFindings';
import {
  ALL,
  MINE,
  NOBODY,
  NONE,
  PAGE_SIZE,
  readFindingFilters,
  queryOf,
  type FindingListFilters,
} from './findingFilters';

const TEST_ID = 'Findings';

export function FindingsPage() {
  const { projectId = '', releaseId = '' } = useParams();
  const [params, setParams] = useSearchParams();
  const filters = readFindingFilters(params);
  const me = useCurrentUserId();
  const contents = useReleaseContents(releaseId);
  const members = useProjectMembers(projectId, true);
  const stacks = useStacks(projectId, { includeArchived: true });
  const list = useFindings(projectId, queryOf(filters, releaseId, me));
  /* An empty list says "nothing found yet" only when the release holds no finding at all. */
  const nothingListed = list.data?.total === 0;
  const any = useFindings(projectId, { releaseId, size: 1 }, { enabled: nothingListed });

  const change = (name: string, value: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (value === '') next.delete(name);
        else next.set(name, value);
        if (name !== 'page') next.delete('page');
        return next;
      },
      { replace: true },
    );
  const showAll = () => setParams(new URLSearchParams({ status: ALL }), { replace: true });

  const release = contents.data && `${contents.data.stackName} ${contents.data.version}`;

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="Findings"
        documentTitle="Findings"
        subtitle={release}
        actions={
          <Button size="sm" asChild>
            <RouterLink
              to={`/projects/${projectId}/releases/${releaseId}`}
              data-testid={`${TEST_ID}.BackToRelease`}
            >
              Release
            </RouterLink>
          </Button>
        }
      />

      <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
        <Filter
          label="Status"
          testId="StatusFilter"
          value={filters.status}
          onChange={(value) => change('status', value === 'OPEN' ? '' : value)}
        >
          {Object.entries(findingStatusLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
          <option value={ALL}>Any status</option>
        </Filter>
        <Filter
          label="Kind"
          testId="KindFilter"
          value={filters.kind}
          onChange={(value) => change('kind', value)}
        >
          <option value="">Any kind</option>
          {Object.entries(findingKindLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </Filter>
        <Filter
          label="Owner"
          testId="OwnerFilter"
          value={filters.owner}
          onChange={(value) => change('owner', value)}
        >
          <option value="">Anyone</option>
          <option value={MINE}>Mine</option>
          <option value={NOBODY}>Nobody</option>
          {(members.data ?? []).map((person) => (
            <option key={person.id} value={person.id}>
              {person.displayName}
            </option>
          ))}
        </Filter>
        <Filter
          label="Area"
          testId="AreaFilter"
          value={filters.area}
          onChange={(value) => change('area', value)}
        >
          <option value="">All areas</option>
          {(contents.data?.areas ?? []).map((area) => (
            <option key={area.id} value={area.id}>
              {area.name}
            </option>
          ))}
          <option value={NONE}>No area</option>
        </Filter>
        <Filter
          label="Stack"
          testId="StackFilter"
          value={filters.stack}
          onChange={(value) => change('stack', value)}
        >
          <option value="">Any stack</option>
          {(stacks.data ?? []).map((stack) => (
            <option key={stack.id} value={stack.id}>
              {stack.name}
            </option>
          ))}
        </Filter>
      </div>

      <div className="mt-3">
        <DataRegion testId={`${TEST_ID}.Content`} state={{ ...list, refetch: () => void list.refetch() }}>
          {(page) => {
            if (page.total === 0) {
              return (
                <NothingListed
                  none={any.data?.total === 0}
                  checking={any.isPending}
                  onShowAll={showAll}
                />
              );
            }
            return (
              <FindingsTable
                projectId={projectId}
                filters={filters}
                rows={page.items}
                total={page.total}
                stacks={stacks.data ?? []}
                onPage={(next) => change('page', next === 0 ? '' : String(next))}
              />
            );
          }}
        </DataRegion>
      </div>
    </div>
  );
}

function Filter({
  label,
  testId,
  value,
  onChange,
  children,
}: {
  label: string;
  testId: string;
  value: string;
  onChange: (value: string) => void;
  children: ReactNode;
}) {
  return (
    <label className="flex items-center gap-1.5 text-[11.5px] text-ink-3">
      {label}
      <NativeSelect
        className="w-auto max-w-[180px]"
        value={value}
        onChange={(event) => onChange(event.target.value)}
        data-testid={`${TEST_ID}.${testId}`}
      >
        {children}
      </NativeSelect>
    </label>
  );
}

function NothingListed({
  none,
  checking,
  onShowAll,
}: {
  none: boolean;
  checking: boolean;
  onShowAll: () => void;
}) {
  if (checking) return <Skeleton className="h-24 rounded-sm" />;
  return none ? (
    <EmptyState testId={`${TEST_ID}.Empty`} kind="no-records" title="Nothing found yet" />
  ) : (
    <EmptyState
      testId={`${TEST_ID}.NoMatch`}
      kind="no-filter-match"
      title="Nothing matches"
      action={
        <Button size="sm" onClick={onShowAll} data-testid={`${TEST_ID}.ShowAll`}>
          Show every finding
        </Button>
      }
    />
  );
}

function FindingsTable({
  projectId,
  filters,
  rows,
  total,
  stacks,
  onPage,
}: {
  projectId: string;
  filters: FindingListFilters;
  rows: readonly FindingSummary[];
  total: number;
  stacks: readonly Stack[];
  onPage: (page: number) => void;
}) {
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
  const stackName = (id: string | null) =>
    id === null ? 'Not sure' : (stacks.find((stack) => stack.id === id)?.name ?? 'Unknown stack');

  return (
    <>
      <Table data-testid={`${TEST_ID}.List`}>
        <TableHead>
          <TableRow>
            {['No.', 'Finding', 'Kind', 'Severity', 'Found in', 'Fix side', 'Owner', 'Status', 'Logged as'].map(
              (heading) => (
                <TableHeaderCell key={heading} scope="col">
                  {heading}
                </TableHeaderCell>
              ),
            )}
          </TableRow>
        </TableHead>
        <TableBody>
          {rows.map((finding) => (
            <TableRow key={finding.id} data-testid={`${TEST_ID}.Row`}>
              <TableCell>{finding.number}</TableCell>
              <TableCell variant="title">
                <RouterLink
                  to={findingPath(projectId, finding.releaseId, finding.id)}
                  data-testid={`${TEST_ID}.Link`}
                  className="text-steel no-underline hover:underline"
                >
                  {finding.title}
                </RouterLink>
              </TableCell>
              <TableCell>
                <FindingKindMark kind={finding.kind} />
              </TableCell>
              <TableCell>{priorityLabels[finding.severity]}</TableCell>
              <TableCell>{finding.foundInKey ? <IssueKey of={finding.foundInKey} /> : 'No issue'}</TableCell>
              <TableCell>{stackName(finding.stackId)}</TableCell>
              <TableCell>{finding.owner?.displayName ?? 'Nobody'}</TableCell>
              <TableCell>
                <span className="flex flex-col gap-0.5">
                  <FindingStatusMark status={finding.status} />
                  {finding.status === 'OPEN' && finding.missing.length > 0 && <IncompleteMark />}
                </span>
              </TableCell>
              <TableCell>{finding.issueKey && <IssueKey of={finding.issueKey} />}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
      <TableFoot
        data-testid={`${TEST_ID}.Foot`}
        summary={plural(total, 'finding')}
        sort="by number"
      />
      {pages > 1 && (
        <nav aria-label="Pages of findings" className="mt-2 flex items-center gap-2 text-[12px] text-ink-3">
          <Button
            size="sm"
            disabled={filters.page === 0}
            onClick={() => onPage(filters.page - 1)}
            data-testid={`${TEST_ID}.PreviousPage`}
          >
            Previous
          </Button>
          <span>{`Page ${filters.page + 1} of ${pages}`}</span>
          <Button
            size="sm"
            disabled={filters.page + 1 >= pages}
            onClick={() => onPage(filters.page + 1)}
            data-testid={`${TEST_ID}.NextPage`}
          >
            Next
          </Button>
        </nav>
      )}
    </>
  );
}

function IssueKey({ of }: { of: string }) {
  return (
    <RouterLink
      to={`/issues/${encodeURIComponent(of)}`}
      data-testid={`${TEST_ID}.IssueLink`}
      className="font-mono text-[12px] text-steel no-underline hover:underline"
    >
      {of}
    </RouterLink>
  );
}
