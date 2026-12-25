import { Link as RouterLink } from 'react-router-dom';

import { useReleaseProof } from '../../api/queries';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Button, Skeleton } from '../../components/ui';
import { obstaclesOf } from './obstacles';

const TEST_ID = 'ShipRoom.Obstacles';

/**
 * Plan 051, S6, region 2: a row per obstacle with its count, each opening the stories it counts. The
 * first row's link is the screen's primary action.
 */
export function ObstacleList({ releaseId }: { releaseId: string }) {
  const proof = useReleaseProof(releaseId);

  return (
    <section aria-labelledby="ship-obstacles">
      <h2 id="ship-obstacles" className="m-0 mb-2.5 text-[14px] font-semibold text-ink">
        What stands in the way, biggest first
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Region`}
        state={{ ...proof, refetch: () => void proof.refetch() }}
        skeleton={<Skeleton className="h-40 rounded-xl" />}
        isEmpty={(data) => obstaclesOf(data).length === 0}
        empty={{
          kind: 'by-design',
          title: 'Nothing stands in the way',
          body: 'No story of this release is blocked, failing, still to test or not built.',
        }}
      >
        {(data) => (
          <>
            <ol
              data-testid={TEST_ID}
              className="m-0 list-none overflow-hidden rounded-xl border border-line bg-panel p-0"
            >
              {obstaclesOf(data).map((obstacle, index) => (
                <li
                  key={obstacle.kind}
                  data-testid="ShipRoom.Obstacle"
                  className="flex flex-wrap items-center gap-x-3.5 gap-y-2 border-t border-line px-4 py-3.5 first:border-t-0"
                >
                  <span
                    aria-hidden
                    className="grid size-7 shrink-0 place-items-center rounded-full bg-wash-2 font-mono text-[12px] font-semibold text-ink"
                  >
                    {index + 1}
                  </span>
                  <div className="min-w-0 flex-[1_1_240px]">
                    <p className="m-0 text-[14px] font-semibold text-ink">{obstacle.title}</p>
                    <p className="m-0 flex flex-wrap gap-x-2 text-[12px] text-ink-3">
                      {obstacle.issueKeys.map((key) => (
                        <Identifier key={key}>{key}</Identifier>
                      ))}
                    </p>
                  </div>
                  <Button asChild variant={index === 0 ? 'primary' : 'ghost'}>
                    <RouterLink to={obstacle.to}>{obstacle.action}</RouterLink>
                  </Button>
                </li>
              ))}
            </ol>
            {data.verdict === 'READY' && (
              <p className="mt-2 mb-0 text-[12px] text-ink-2">
                A story with no test case does not hold the cut back.
              </p>
            )}
          </>
        )}
      </DataRegion>
    </section>
  );
}
