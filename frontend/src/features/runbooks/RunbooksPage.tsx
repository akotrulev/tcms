/** Plan 045, S6 — the areas that have a runbook, each with its live tests and last run. */
import { Link as RouterLink, useParams } from 'react-router-dom';
import { useRunbooks } from '../../api/queries';
import type { RunbookSummary } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { formatDateTime, plural } from '../../lib/format';
import { runbookPath } from '../../lib/runbookPaths';

const TEST_ID = 'Runbooks';

export function RunbooksPage() {
  const { projectId = '' } = useParams();
  const runbooks = useRunbooks(projectId);

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="Runbooks"
        subtitle="Per area, what a tester’s assistant runs at each cut"
      />
      <section className="mt-3 overflow-hidden rounded-lg border border-line bg-panel">
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={{ ...runbooks, refetch: () => void runbooks.refetch() }}
          isEmpty={(rows) => rows.length === 0}
          empty={{
            kind: 'by-design',
            title: 'No runbook yet',
            body: 'Copy an area’s prompt, or add a test from the area’s Runbook link on a cut release.',
          }}
        >
          {(rows) => (
            <ul className="m-0 list-none p-0" data-testid={`${TEST_ID}.List`}>
              {inOrder(rows).map((row) => (
                <li
                  key={row.areaId ?? 'none'}
                  className="flex flex-wrap items-center gap-x-4 gap-y-1 border-t border-line px-4 py-2.5 first:border-t-0"
                >
                  <RouterLink
                    to={runbookPath(projectId, row.areaId)}
                    data-testid={`${TEST_ID}.AreaLink`}
                    className="min-w-0 flex-1 text-[13px] font-semibold text-steel no-underline hover:underline"
                  >
                    {row.areaName ?? 'No area'}
                  </RouterLink>
                  <span className="text-[12px] text-ink-3">{plural(row.testCount, 'live test')}</span>
                  <span className="text-[12px] text-ink-3">
                    {row.lastRunAt ? `Last run ${formatDateTime(row.lastRunAt)}` : 'Never run'}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </DataRegion>
      </section>
    </div>
  );
}

/** By name, "No area" last. */
function inOrder(rows: readonly RunbookSummary[]): RunbookSummary[] {
  return [...rows].sort(
    (a, b) =>
      Number(a.areaId === null) - Number(b.areaId === null)
      || (a.areaName ?? '').localeCompare(b.areaName ?? '')
      || (a.areaId ?? '').localeCompare(b.areaId ?? ''),
  );
}
