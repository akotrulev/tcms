import { useState } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import { CalendarRange, ChevronDown, ChevronRight } from 'lucide-react';
import { useProject, useReleases, useStacks } from '../../api/queries';
import type { ReleaseStatus, ReleaseSummary, Stack } from '../../api/types';
import { DataRegion, GridSkeleton, type DataRegionState } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PageHeader } from '../../components/PageHeader';
import {
  Badge,
  Banner,
  Table,
  TableBody,
  TableCell,
  TableFoot,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { formatDate, plural } from '../../lib/format';
import { inProductionLabel, releaseStatusLabels } from '../../lib/labels';
import { runbooksPath } from '../../lib/runbookPaths';
import { AddStackHint } from './AddStackHint';
import { releaseBadge } from './releaseBadge';
import { leftOf } from './testingSummary';

/**
 * `releases.html` — the project's releases, one group per stack.
 *
 * <h2>Every stack shows its open release first, then Cut, then Closed newest first</h2>
 *
 * The server orders the list by stack, then by state, then newest first; the state rank is applied
 * again here (a stable sort) so the order a reader sees is a rule of this screen and not an accident
 * of an endpoint. An archived stack's group is not dropped: it is collapsed at the end, because its
 * releases stay readable (AC14).
 *
 * <h2>There is no "New release" and no "Mark released"</h2>
 *
 * A stack's open release exists from the stack's creation and leaves `OPEN` only through the cut
 * (a later feature), so this screen has nothing to create. The one thing it can be asked for with
 * no rows at all is a stack, and it says where (AC4).
 *
 * <h2>The Tests cell says `no run yet`, and that is the module's criterion (D-d)</h2>
 *
 * A version nothing has run against is not a version with no failures. `ReadinessSummary.hasRun` is
 * on the wire beside the verdict for exactly this, and `casesPassed` / `casesFailed` are **null
 * rather than zero** when it is false — so the cell renders the mockup's literal words instead of a
 * meter. A `?? 0` anywhere between that null and the bar would turn "nothing has run" into
 * "nothing failed", which is why the branch is on `hasRun` and never on a count.
 *
 * <h2>The filters are in the URL</h2>
 *
 * `?stack=<id>&state=OPEN|CUT|CLOSED`, applied over the one `releases` read the roadmap and the
 * calendar share, so an edit anywhere refreshes all three.
 */

const TEST_ID = 'Releases';

const STATES = ['OPEN', 'CUT', 'CLOSED'] as const satisfies readonly ReleaseStatus[];
const STATE_RANK: Record<ReleaseStatus, number> = { OPEN: 0, CUT: 1, CLOSED: 2 };

interface Group {
  stackId: string;
  stackName: string;
  archived: boolean;
  releases: ReleaseSummary[];
}

export function ReleaseListPage() {
  const { projectId = '' } = useParams();
  const [params, setParams] = useSearchParams();
  const project = useProject(projectId);
  const releases = useReleases(projectId);
  const stacks = useStacks(projectId, { includeArchived: true });

  const stackFilter = params.get('stack') ?? '';
  const rawState = params.get('state') ?? '';
  const stateFilter = STATES.find((state) => state === rawState) ?? '';

  const setFilter = (key: 'stack' | 'state', value: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (value === '') next.delete(key);
        else next.set(key, value);
        return next;
      },
      { replace: true },
    );

  const noActiveStack = stacks.isSuccess && !stacks.data.some((stack) => stack.archivedAt === null);
  /*
    The groups need both reads: a stack still unknown would draw an archived group as an active one
    for a moment. So while the stacks read is the one outstanding, the region is that read's.
  */
  const regionState: DataRegionState<ReleaseSummary[]> =
    releases.isSuccess && !stacks.isSuccess
      ? {
          data: undefined,
          isPending: stacks.isPending,
          isError: stacks.isError,
          error: stacks.error,
          refetch: () => void stacks.refetch(),
        }
      : { ...releases, refetch: () => void releases.refetch() };

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="Releases"
        documentTitle={project.data ? `Releases · ${project.data.name}` : 'Releases'}
        subtitle="Each stack has one open release — a cadence without inventing sprints, and no velocity to measure over them"
        actions={
          <>
            <Button size="sm" asChild>
              <RouterLink to={runbooksPath(projectId)} data-testid={`${TEST_ID}.Runbooks`}>
                Runbooks
              </RouterLink>
            </Button>
            <Button size="sm" asChild>
              <RouterLink
                to={`/projects/${projectId}/work?view=timeline`}
                data-testid={`${TEST_ID}.Timeline`}
              >
                On the timeline
              </RouterLink>
            </Button>
          </>
        }
      />

      <div className="mb-3 flex flex-wrap items-center gap-2" data-testid={`${TEST_ID}.Filters`}>
        <NativeSelect
          aria-label="Stack"
          value={stackFilter}
          onChange={(event) => setFilter('stack', event.target.value)}
          className="w-auto min-w-[160px]"
          data-testid={`${TEST_ID}.Filter.Stack`}
        >
          <option value="">All stacks</option>
          {(stacks.data ?? []).map((stack) => (
            <option key={stack.id} value={stack.id}>
              {stack.archivedAt === null ? stack.name : `${stack.name} (archived)`}
            </option>
          ))}
        </NativeSelect>
        <NativeSelect
          aria-label="State"
          value={stateFilter}
          onChange={(event) => setFilter('state', event.target.value)}
          className="w-auto min-w-[140px]"
          data-testid={`${TEST_ID}.Filter.State`}
        >
          <option value="">Every state</option>
          {STATES.map((state) => (
            <option key={state} value={state}>
              {releaseStatusLabels[state]}
            </option>
          ))}
        </NativeSelect>
        {(stackFilter !== '' || stateFilter !== '') && (
          <Button
            size="sm"
            variant="quiet"
            data-testid={`${TEST_ID}.Filter.Clear`}
            onClick={() => setParams({}, { replace: true })}
          >
            Clear filters
          </Button>
        )}
      </div>

      <section className="overflow-hidden rounded-lg border border-line bg-panel">
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={regionState}
          isEmpty={() => releases.data?.length === 0}
          skeleton={<GridSkeleton rows={5} />}
          empty={{
            kind: 'by-design',
            icon: CalendarRange,
            title: noActiveStack ? 'No stack, so no release' : 'No releases yet',
            body: noActiveStack
              ? 'A release belongs to a stack, and this project has no active one.'
              : 'A release belongs to a stack, and a stack opens its first one itself.',
            action: noActiveStack ? (
              <AddStackHint projectId={projectId} testId={`${TEST_ID}.AddStack`} />
            ) : undefined,
          }}
        >
          {() => {
            const shown = (releases.data ?? []).filter(
              (release) =>
                (stackFilter === '' || release.stackId === stackFilter)
                && (stateFilter === '' || release.status === stateFilter),
            );
            const groups = groupByStack(shown, stacks.data ?? []);
            const active = groups.filter((group) => !group.archived);
            const archived = groups.filter((group) => group.archived);

            return (
              <>
                {noActiveStack && (
                  <div className="p-3">
                    <Banner tone="warn" data-testid={`${TEST_ID}.NoStack`}>
                      <span>
                        This project has no active stack, so nothing is open.{' '}
                        <AddStackHint projectId={projectId} testId={`${TEST_ID}.NoStack.Add`} />
                      </span>
                    </Banner>
                  </div>
                )}

                {groups.length === 0 && (
                  <p className="m-0 p-4 text-[13px] text-ink-3" data-testid={`${TEST_ID}.NoMatch`}>
                    No release matches these filters.
                  </p>
                )}

                {active.map((group) => (
                  <StackGroup key={group.stackId} projectId={projectId} group={group} />
                ))}

                {archived.length > 0 && (
                  <ArchivedStacks projectId={projectId} groups={archived} />
                )}

                <TableFoot
                  data-testid={`${TEST_ID}.Foot`}
                  summary={plural(shown.length, 'release')}
                  sort="2.10 sorts after 2.5, not between 2.1 and 2.2 — versions are compared segment by segment, not as text"
                />
              </>
            );
          }}
        </DataRegion>
      </section>

      <div className="mt-4">
        <Banner tone="steel" data-testid={`${TEST_ID}.Scope`}>
          <span>
            A version is unique <strong>within a stack</strong>: Backend and Frontend may both ship
            &ldquo;2.4&rdquo; and they are two releases. Results posted with only a version count when
            exactly one stack has it.
          </span>
        </Banner>
      </div>
    </div>
  );
}

/**
 * The server's order, regrouped: stacks in first-seen order, each group's releases open → cut →
 * closed. A stack unknown to the stacks read (still loading) is drawn as active.
 */
function groupByStack(releases: readonly ReleaseSummary[], stacks: readonly Stack[]): Group[] {
  const archivedIds = new Set(stacks.filter((stack) => stack.archivedAt !== null).map((s) => s.id));
  const groups = new Map<string, Group>();
  for (const release of releases) {
    const group = groups.get(release.stackId) ?? {
      stackId: release.stackId,
      stackName: release.stackName,
      archived: archivedIds.has(release.stackId),
      releases: [],
    };
    group.releases.push(release);
    groups.set(release.stackId, group);
  }
  return [...groups.values()].map((group) => ({
    ...group,
    releases: [...group.releases].sort((a, b) => STATE_RANK[a.status] - STATE_RANK[b.status]),
  }));
}

function StackGroup({ projectId, group }: { projectId: string; group: Group }) {
  return (
    <div className="border-b border-line last:border-b-0" data-testid={`${TEST_ID}.Group`}>
      <h2
        data-testid={`${TEST_ID}.Group.Name`}
        className="m-0 border-b border-line bg-field/60 px-3.5 py-2 text-[12.5px] font-semibold text-ink"
      >
        {group.stackName}
      </h2>
      <ReleaseTable projectId={projectId} releases={group.releases} />
    </div>
  );
}

function ArchivedStacks({ projectId, groups }: { projectId: string; groups: Group[] }) {
  const [open, setOpen] = useState(false);
  const Chevron = open ? ChevronDown : ChevronRight;

  return (
    <div data-testid={`${TEST_ID}.Archived`}>
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((current) => !current)}
        data-testid={`${TEST_ID}.Archived.Toggle`}
        className="flex w-full items-center gap-1.5 border-b border-line bg-wash-1 px-3.5 py-2 text-left text-[12.5px] font-semibold text-ink-3 hover:text-ink"
      >
        <Chevron aria-hidden className="size-4" />
        {`Archived stacks (${groups.length})`}
      </button>
      {open && groups.map((group) => <StackGroup key={group.stackId} projectId={projectId} group={group} />)}
    </div>
  );
}

function ReleaseTable({
  projectId,
  releases,
}: {
  projectId: string;
  releases: readonly ReleaseSummary[];
}) {
  return (
    <Table data-testid={`${TEST_ID}.Table`}>
      <TableHead>
        <TableRow>
          <TableHeaderCell>Version</TableHeaderCell>
          <TableHeaderCell>State</TableHeaderCell>
          <TableHeaderCell>Target date</TableHeaderCell>
          <TableHeaderCell>Description</TableHeaderCell>
          <TableHeaderCell>In the release</TableHeaderCell>
          <TableHeaderCell>Tests</TableHeaderCell>
          <TableHeaderCell>Readiness or testing</TableHeaderCell>
        </TableRow>
      </TableHead>
      <TableBody>
        {releases.map((release) => (
          <ReleaseRow key={release.id} projectId={projectId} release={release} />
        ))}
      </TableBody>
    </Table>
  );
}

function ReleaseRow({ projectId, release }: { projectId: string; release: ReleaseSummary }) {
  const { readiness } = release;

  return (
    <TableRow
      data-testid={`${TEST_ID}.Row`}
      className={release.status === 'CLOSED' ? 'opacity-80' : undefined}
    >
      <TableCell variant="title">
        <RouterLink
          to={`/projects/${projectId}/releases/${release.id}`}
          data-testid={`${TEST_ID}.Row.Version`}
          className="font-mono text-inherit no-underline hover:text-steel hover:underline"
        >
          {release.version}
        </RouterLink>
      </TableCell>
      <TableCell>
        <Badge tone={release.status === 'OPEN' ? 'steel' : 'plain'} data-testid={`${TEST_ID}.Row.State`}>
          {release.status === 'CUT' && release.productionAt !== null
            ? inProductionLabel
            : releaseStatusLabels[release.status]}
        </Badge>
      </TableCell>
      <TableCell>{formatDate(release.targetDate)}</TableCell>
      <TableCell>
        {release.description ? (
          <span className="text-ink-2">{release.description}</span>
        ) : (
          <span className="text-ink-4">&mdash;</span>
        )}
      </TableCell>
      <TableCell>
        <span data-testid={`${TEST_ID}.Row.Counts`} className="text-[12px] text-ink-2">
          {`${release.includedCount} in · ${release.targetingCount} targeting`}
        </span>
        <Meter
          testId={`${TEST_ID}.Row.Stories`}
          done={readiness.storiesDone}
          total={readiness.storiesTotal}
        />
      </TableCell>
      <TableCell>
        {readiness.hasRun ? (
          <Meter
            testId={`${TEST_ID}.Row.Tests`}
            done={readiness.casesPassed ?? 0}
            failed={readiness.casesFailed ?? 0}
            total={readiness.linkedCases}
          />
        ) : (
          <span data-testid={`${TEST_ID}.Row.NoRun`} className="text-ink-4">
            no run yet
          </span>
        )}
        {readiness.resultsWithoutStack > 0 && (
          <span data-testid={`${TEST_ID}.Row.NoStackResults`} className="block text-[11.5px] text-ink-4">
            {`${plural(readiness.resultsWithoutStack, 'result')} posted without a stack`}
          </span>
        )}
      </TableCell>
      <TableCell>
        {release.status === 'OPEN' ? (
          <ReadinessCell release={release} />
        ) : (
          <TestingCounts release={release} />
        )}
      </TableCell>
    </TableRow>
  );
}

function ReadinessCell({ release }: { release: ReleaseSummary }) {
  const badge = releaseBadge(release.status, release.readiness.verdict);
  return (
    <Badge tone={badge.tone} data-testid={`${TEST_ID}.Row.Readiness`}>
      {badge.label}
    </Badge>
  );
}

/**
 * A cut or closed release's verdicts in place of readiness (plan 043). A release closed by import was
 * never tested, so a closed one with no issue counted says nothing.
 */
function TestingCounts({ release }: { release: ReleaseSummary }) {
  const { testing, status } = release;
  const counted = testing && testing.passed + testing.failed + leftOf(testing) > 0;
  if (!testing || (status === 'CLOSED' && !counted)) {
    return (
      <span className="text-ink-4" data-testid={`${TEST_ID}.Row.NoTesting`}>
        &mdash;
      </span>
    );
  }
  return (
    <span className="flex flex-wrap gap-x-2 text-[12px] text-ink-2" data-testid={`${TEST_ID}.TestingCounts`}>
      <span className="whitespace-nowrap">{`${testing.passed} passed`}</span>
      <span className="whitespace-nowrap">{`${testing.failed} failed`}</span>
      <span className="whitespace-nowrap">{`${leftOf(testing)} left`}</span>
    </span>
  );
}

/**
 * `n/m` and a 56px bar — the mockup's cell, twice per row.
 *
 * **Only reached when the numbers are real.** The Tests column branches on `hasRun` before this,
 * because a meter is a claim that the denominator was measured; the `?? 0`s at the call site are
 * inside that branch and not a substitute for it.
 *
 * `failed` is the second segment, in the failed tone, so a 61/63 row shows where the two went
 * rather than only that they are missing.
 */
function Meter({
  done,
  failed = 0,
  total,
  testId,
}: {
  done: number;
  failed?: number;
  total: number;
  testId: string;
}) {
  const pct = (count: number) => (total > 0 ? (count / total) * 100 : 0);

  return (
    <span data-testid={testId} className="flex items-center gap-2">
      <Identifier variant="muted">{`${done}/${total}`}</Identifier>
      <span aria-hidden className="flex h-1.5 w-14 flex-none overflow-hidden rounded-full bg-wash-3">
        <span
          className="block h-full bg-[color:var(--color-passed)]"
          style={{ width: `${pct(done)}%` }}
        />
        <span
          className="block h-full bg-[color:var(--color-failed)]"
          style={{ width: `${pct(failed)}%` }}
        />
      </span>
    </span>
  );
}
