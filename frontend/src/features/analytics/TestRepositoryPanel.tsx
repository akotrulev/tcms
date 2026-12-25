import { useDashboard } from '../../api/queries';
import { DataRegion } from '../../components/DataRegion';
import { DashboardBody } from '../dashboard/DashboardPage';

/* The ids keep the name of the Overview this panel came from (plan 051, AC25). */
const TEST_ID = 'ProjectOverview';

/** The repository status regions (lifecycle, health, coverage, activity), mounted whole. */
export function TestRepositoryPanel({ projectId }: { projectId: string }) {
  const dashboard = useDashboard(projectId);

  return (
    <section className="mt-4" data-testid={`${TEST_ID}.Repository`}>
      <h2 className="mb-2 font-mono text-[11px] font-semibold tracking-[.08em] text-ink-3 uppercase">
        Test repository
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Repository.Region`}
        state={{ ...dashboard, refetch: () => void dashboard.refetch() }}
      >
        {(data) => <DashboardBody data={data} projectId={projectId} />}
      </DataRegion>
    </section>
  );
}
