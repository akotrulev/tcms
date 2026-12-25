import { Hexagon } from 'lucide-react';
import type { ReactNode } from 'react';

import type { Stack } from '../../api/types';
import { DataRegion, EmptyState } from '../../components/DataRegion';
import { AddStackHint } from '../releases/AddStackHint';
import type { Sprint } from '../releases/useSprint';

/**
 * What both screens wait for before they can say anything: the stack on screen and its open release.
 * A project with no stack is shown the way to add one.
 */
export function SprintRegion({
  projectId,
  sprint,
  testId,
  children,
}: {
  projectId: string;
  sprint: Sprint;
  testId: string;
  children: (stack: Stack, releaseId: string) => ReactNode;
}) {
  return (
    <DataRegion
      testId={testId}
      state={{ ...sprint.state, refetch: () => void sprint.state.refetch() }}
      isEmpty={(stacks) => stacks.length === 0}
      empty={{
        kind: 'by-design',
        icon: Hexagon,
        title: 'No stack, so no release',
        body: 'Each stack has one open release at a time. This project has no active stack.',
        action: <AddStackHint projectId={projectId} testId={`${testId}.AddStack`} />,
      }}
    >
      {() =>
        sprint.stack && sprint.release ? (
          children(sprint.stack, sprint.release.id)
        ) : (
          <EmptyState
            testId={`${testId}.NoRelease`}
            kind="by-design"
            title="No open release"
            body="This stack has no open release, so there is no sprint to read."
          />
        )
      }
    </DataRegion>
  );
}
