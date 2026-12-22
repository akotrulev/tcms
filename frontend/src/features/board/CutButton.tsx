import { useId } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { BoardOpenRelease } from '../../api/types';
import { Button } from '../../components/ui';

/**
 * **Cut** in the head of a stack's group in In release (plan 041, S3) — a link to the cut page, or a
 * disabled button that says why in words beside it.
 */
export function CutButton({
  projectId,
  release,
  empty,
}: {
  projectId: string;
  release: BoardOpenRelease;
  empty: boolean;
}) {
  const reasonId = useId();
  const label = `Cut ${release.stackName} ${release.version}`;

  if (empty) {
    return (
      <span className="ml-auto flex items-center gap-1.5">
        <span id={reasonId} className="text-[11px] text-ink-4">
          Nothing to cut
        </span>
        <Button
          size="sm"
          disabled
          aria-label={label}
          aria-describedby={reasonId}
          data-testid="ProjectBoard.CutButton"
        >
          Cut
        </Button>
      </span>
    );
  }

  return (
    <Button size="sm" asChild className="ml-auto">
      <RouterLink
        to={`/projects/${projectId}/releases/${release.releaseId}/cut`}
        aria-label={label}
        data-testid="ProjectBoard.CutButton"
      >
        Cut
      </RouterLink>
    </Button>
  );
}
