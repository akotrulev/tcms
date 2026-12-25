import { Link as RouterLink } from 'react-router-dom';

import { useDashboard } from '../../api/queries';
import type { RepositoryDashboard } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { formatCount, plural } from '../../lib/format';
import { labelForKey, lastRunLabels } from '../../lib/labels';
import { statusVar } from '../../lib/statusColors';

/* The ids keep the name of the Overview this panel came from (plan 051, AC25). */
const TEST_ID = 'ProjectOverview';

/**
 * `project-overview.html`'s **Test health** panel — M1's, and not deferred (D-f).
 *
 * 009's M1 says this page arrives "without its release and test-health panels". That is wrong in the
 * cheap direction: `DashboardPage` already rendered these numbers against endpoints that exist, and
 * D27 says the overview reuses those regions — so the panel costs a move rather than a build.
 * Recorded in 011's close-out.
 *
 * It reads `byLastRun`, ~~the same rows the `Tests passing` tile above sums and~~ (the tile went
 * with the Overview, plan 051) the same rows the `By last run` figure draws, so the two cannot
 * disagree. `NEVER_RUN` is the empty track
 * rather than a fill, for design language §6's measured reason: drawn as a grey it sits 10.7 ΔE from
 * `SKIPPED`, below the normal-vision floor before colour-blindness is considered, and "nothing ran"
 * is not an outcome.
 */
export function TestHealthPanel({ projectId }: { projectId: string }) {
  const dashboard = useDashboard(projectId);

  return (
    <Panel flush title="Test health" hint="latest run per case" testId={`${TEST_ID}.TestHealth`}>
      <DataRegion
        testId={`${TEST_ID}.TestHealth.Region`}
        state={{ ...dashboard, refetch: () => void dashboard.refetch() }}
      >
        {(data) => <TestHealthBody data={data} projectId={projectId} />}
      </DataRegion>
    </Panel>
  );
}

function TestHealthBody({ data, projectId }: { data: RepositoryDashboard; projectId: string }) {
  const counts = new Map<string, number>();
  for (const row of data.byLastRun) {
    for (const segment of row.segments) {
      counts.set(segment.key, (counts.get(segment.key) ?? 0) + segment.count);
    }
  }
  const total = [...counts.values()].reduce((sum, count) => sum + count, 0);
  const order = ['PASSED', 'FAILED', 'BLOCKED', 'SKIPPED', 'NEVER_RUN'].filter((key) =>
    counts.has(key),
  );

  if (total === 0) {
    return (
      <p className="m-0 max-w-[46ch] px-3.5 py-4 text-[12.5px] leading-[1.55] text-ink-4" data-testid={`${TEST_ID}.TestHealth.None`}>
        No case with a feature has a recorded result yet. This panel counts each case's latest run,
        so it is empty because nothing has run — not because nothing passed.
      </p>
    );
  }

  return (
    <div className="flex flex-col gap-3 p-3.5">
      <div aria-hidden className="flex h-[11px] overflow-hidden rounded-full bg-field">
        {order.map((key) => (
          <span
            key={key}
            className="block h-full"
            style={{
              width: `${(counts.get(key)! * 100) / total}%`,
              background: key === 'NEVER_RUN' ? 'transparent' : statusVar[key as keyof typeof statusVar],
            }}
          />
        ))}
      </div>

      <ul className="m-0 flex list-none flex-wrap gap-2.5 p-0">
        {order.map((key) => (
          <li key={key} className="text-[11.5px] text-ink-3" data-testid={`${TEST_ID}.TestHealth.${key}`}>
            <span
              aria-hidden
              className="mr-1.5 inline-block size-2 rounded-full align-[-1px]"
              style={{
                background: key === 'NEVER_RUN' ? 'transparent' : statusVar[key as keyof typeof statusVar],
                border: key === 'NEVER_RUN' ? '1px solid var(--color-line-strong)' : undefined,
              }}
            />
            {`${labelForKey(lastRunLabels, key)} ${formatCount(counts.get(key)!)}`}
          </li>
        ))}
      </ul>

      <p className="m-0 text-[11.5px] text-ink-4">
        {`${plural(total, 'case')} carry a feature and a recorded result. Cases without a feature are not counted here.`}
      </p>

      <div className="flex flex-wrap gap-2">
        <Button asChild size="sm">
          <RouterLink to={`/projects/${projectId}/runs`}>Runs</RouterLink>
        </Button>
        <Button asChild size="sm">
          <RouterLink to={`/projects/${projectId}/plans`}>Plans</RouterLink>
        </Button>
        <Button asChild size="sm">
          <RouterLink to={`/projects/${projectId}/cases`}>Cases</RouterLink>
        </Button>
      </div>
    </div>
  );
}
