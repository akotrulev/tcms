import { Navigate, useParams } from 'react-router-dom';
import { useRelease } from '../../api/queries';
import { DataRegion } from '../../components/DataRegion';

/** `/projects/:projectId/releases/new` was the New release form; saved links land on the list (036). */
export function ReleaseNewRedirect() {
  const { projectId = '' } = useParams();
  return <Navigate to={`/projects/${projectId}/releases`} replace />;
}

/**
 * `/releases/:releaseId` — the address an issue's Release field links to, which names no project.
 * The release read says which project it is in; the screen itself lives under the project.
 */
export function ReleaseRedirect() {
  const { releaseId = '' } = useParams();
  const release = useRelease(releaseId);

  return (
    <DataRegion
      testId="ReleaseRedirect"
      state={{ ...release, refetch: () => void release.refetch() }}
    >
      {(data) => <Navigate to={`/projects/${data.projectId}/releases/${data.id}`} replace />}
    </DataRegion>
  );
}
