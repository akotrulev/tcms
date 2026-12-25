/**
 * Plan 051, S6: can the stack's open release be cut. `?stack=` picks the stack. The verdict, the
 * obstacles and the stages come from the proof read, the changes and the cut releases from their own,
 * and each region fails on its own.
 */
import { Link as RouterLink, useParams } from 'react-router-dom';

import { PageHeader } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { SprintStackPicker } from '../releases/SprintStackPicker';
import { useSprint } from '../releases/useSprint';
import { ChangesList } from './ChangesList';
import { InTesting } from './InTesting';
import { ObstacleList } from './ObstacleList';
import { proofPath } from './shipPaths';
import { SprintRegion } from './SprintRegion';
import { StageTiles } from './StageTiles';
import { VerdictHero } from './VerdictHero';

export function ShipRoomPage() {
  const { projectId = '' } = useParams();
  const sprint = useSprint(projectId);

  return (
    <>
      <PageHeader
        testId="ShipRoom.Header"
        title="Ship room"
        actions={
          <>
            <SprintStackPicker sprint={sprint} testId="ShipRoom.StackPicker" />
            {sprint.stack && (
              <Button asChild data-testid="ShipRoom.ProofLink">
                <RouterLink to={proofPath(projectId, sprint.stack.id)}>Proof map</RouterLink>
              </Button>
            )}
          </>
        }
      />

      <SprintRegion projectId={projectId} sprint={sprint} testId="ShipRoom.Sprint">
        {(stack, releaseId) => (
          <div className="mx-auto flex max-w-[1200px] flex-col gap-6">
            <VerdictHero projectId={projectId} releaseId={releaseId} />
            <div className="grid gap-7 lg:grid-cols-[minmax(0,1fr)_320px]">
              <div className="flex min-w-0 flex-col gap-7">
                <ObstacleList releaseId={releaseId} />
                <StageTiles releaseId={releaseId} />
              </div>
              <div className="flex min-w-0 flex-col gap-7">
                <ChangesList projectId={projectId} stackId={stack.id} releaseId={releaseId} />
                <InTesting projectId={projectId} stackName={stack.name} />
              </div>
            </div>
          </div>
        )}
      </SprintRegion>
    </>
  );
}
