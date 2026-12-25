import { Link as RouterLink } from 'react-router-dom';

import { useHomeActivity } from '../../api/queries';
import type { HomeRelease } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { formatCount } from '../../lib/format';
import { inProductionLabel } from '../../lib/labels';
import { releasePath } from './shipPaths';

const TEST_ID = 'ShipRoom.InTesting';

/**
 * Plan 051, S6, region 5: the stack's releases that are cut and not closed. The read names a stack by
 * name only, and a project has one active stack of each name.
 */
export function InTesting({ projectId, stackName }: { projectId: string; stackName: string }) {
  const activity = useHomeActivity(projectId, '1d');
  const ofStack = (releases: HomeRelease[]) =>
    releases.filter(
      (release) => release.projectId === projectId && release.stackName === stackName,
    );

  return (
    <section aria-labelledby="ship-in-testing">
      <h2 id="ship-in-testing" className="m-0 mb-2.5 text-[14px] font-semibold text-ink">
        Being tested on stage
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Region`}
        state={{ ...activity, refetch: () => void activity.refetch() }}
        isEmpty={(data) => ofStack(data.releases).length === 0}
        empty={{
          kind: 'no-records',
          title: 'Nothing being tested',
          body: 'This stack has no cut release that is still open.',
        }}
      >
        {(data) => (
          <ul
            data-testid={TEST_ID}
            className="m-0 list-none overflow-hidden rounded-xl border border-line bg-panel p-0"
          >
            {ofStack(data.releases).map((release) => (
              <li
                key={release.releaseId}
                data-testid={`${TEST_ID}.Row`}
                className="border-t border-line px-3.5 py-2.5 first:border-t-0"
              >
                <RouterLink
                  to={releasePath(projectId, release.releaseId)}
                  className="text-[13px] font-semibold text-ink no-underline hover:underline"
                >
                  {`${release.stackName} ${release.version}`}
                </RouterLink>
                {release.inProduction && (
                  <span className="ml-2 text-[12px] text-ink-2">{inProductionLabel}</span>
                )}
                <p className="m-0 text-[12px] text-ink-2">
                  {`${formatCount(release.passed)} passed · ${formatCount(release.failed)} failed · ${formatCount(release.toTest)} to test`}
                </p>
              </li>
            ))}
          </ul>
        )}
      </DataRegion>
    </section>
  );
}
