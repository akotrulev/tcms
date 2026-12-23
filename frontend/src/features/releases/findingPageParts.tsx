/** The links out and the failure line that writing a finding and reading one share. */
import { Link as RouterLink } from 'react-router-dom';
import { Button } from '../../components/ui';
import { findingsPath } from '../../lib/findingPaths';
import { findingRefusal, isFindingChanged } from './findingReport';
import { TEST_ID } from './findingPageState';

export function BackLinks({ projectId, releaseId }: { projectId: string; releaseId: string }) {
  return (
    <>
      <Button size="sm" asChild>
        <RouterLink to={findingsPath(projectId, releaseId)} data-testid={`${TEST_ID}.BackToList`}>
          Findings
        </RouterLink>
      </Button>
      <Button size="sm" asChild>
        <RouterLink
          to={`/projects/${projectId}/releases/${releaseId}`}
          data-testid={`${TEST_ID}.BackToRelease`}
        >
          Release
        </RouterLink>
      </Button>
    </>
  );
}

export function Failure({ error }: { error: unknown }) {
  if (!error || isFindingChanged(error)) return null;
  return (
    <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
      {findingRefusal(error)}
    </p>
  );
}
