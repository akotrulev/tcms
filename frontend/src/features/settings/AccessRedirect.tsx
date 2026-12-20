import { Navigate, useParams } from 'react-router-dom';

/** `/projects/:projectId/access` was Access & roles; saved links land on People (034). */
export function AccessRedirect() {
  const { projectId = '' } = useParams();
  return <Navigate to={`/projects/${projectId}/settings/people`} replace />;
}
