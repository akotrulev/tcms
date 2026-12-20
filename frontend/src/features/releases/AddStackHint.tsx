import { Link as RouterLink } from 'react-router-dom';
import { useCan } from '../../auth/useCan';

/**
 * What a screen says when the project has no active stack, so it has no release to show (AC4).
 *
 * Reached only after a Manager deleted or archived every stack: a new project starts with "Main".
 * The place to act is Settings → Stacks, which is a link for the people who may manage stacks and
 * the same sentence, unlinked, for everybody else.
 */
export function AddStackHint({ projectId, testId }: { projectId: string; testId: string }) {
  const gate = useCan(projectId);

  return (
    <span data-testid={testId}>
      {'Add your first stack in '}
      {gate.can('project:settings') ? (
        <RouterLink
          to={`/projects/${projectId}/settings/stacks`}
          data-testid={`${testId}.Link`}
          className="text-steel no-underline hover:underline"
        >
          Settings → Stacks
        </RouterLink>
      ) : (
        'Settings → Stacks'
      )}
      .
    </span>
  );
}
