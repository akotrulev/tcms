import { useParams } from 'react-router-dom';
import { PageHeader } from '../../components/PageHeader';

/** One component for a project's Today and, without a `:projectId`, for everyone's. */
export function TodayPage() {
  const { projectId } = useParams();

  return (
    <div data-project-id={projectId}>
      <PageHeader testId="Today.Header" title="Today" />
    </div>
  );
}
