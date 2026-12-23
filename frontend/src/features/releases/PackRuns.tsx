/** Plan 045, S3 — the part's runbook runs, newest first. A part no run was started on draws nothing. */
import { Link as RouterLink } from 'react-router-dom';
import { useRunbookRuns } from '../../api/queries';
import type { ReleaseContents } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { formatDateTime } from '../../lib/format';
import { runbookRunStatusLabels } from '../../lib/labels';
import { runPath } from '../../lib/runbookPaths';
import type { PartAddress } from './packView';
import { releaseAreaAt } from './releaseGroups';

const TEST_ID = 'Pack';

export function PackRuns({
  projectId,
  releaseId,
  address: { areaId, part },
  contents,
}: {
  projectId: string;
  releaseId: string;
  address: PartAddress;
  contents: ReleaseContents;
}) {
  const counted = (releaseAreaAt(contents, areaId, part)?.runCount ?? 0) > 0;
  const runs = useRunbookRuns(releaseId, areaId, part, { enabled: counted });
  if (!counted) return null;

  return (
    <section
      aria-labelledby="pack-runs-heading"
      className="rounded-xl border border-line bg-panel px-4 py-3"
    >
      <h2 id="pack-runs-heading" className="m-0 mb-1 text-[13px] font-semibold text-ink">
        Runs
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Runs`}
        state={{ ...runs, refetch: () => void runs.refetch() }}
        isEmpty={(rows) => rows.length === 0}
        empty={{ title: 'No run' }}
      >
        {(rows) => (
          <ul className="m-0 list-none p-0" data-testid={`${TEST_ID}.RunList`}>
            {rows.map((run) => (
              <li key={run.id} className="flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
                <RouterLink
                  to={runPath(projectId, releaseId, run.id)}
                  className="font-semibold text-steel underline"
                  data-testid={`${TEST_ID}.RunLink`}
                >
                  {`Run ${run.number}`}
                </RouterLink>
                <span>{runbookRunStatusLabels[run.status]}</span>
                <span>{`by ${run.startedBy.displayName}`}</span>
                <span>{`${run.build} on ${run.environment}`}</span>
                <span>{formatDateTime(run.finishedAt ?? run.startedAt)}</span>
              </li>
            ))}
          </ul>
        )}
      </DataRegion>
    </section>
  );
}
