import { useEffect, useState, type ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import { DataRegion, type EmptyStateProps } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { Button, Skeleton } from '../../components/ui';

/** A region that is still loading after this long says so. */
const SLOW_AFTER_MS = 4_000;

/** A reader on no project has nothing to wait for, so every region says where to look instead. */
const NO_PROJECT: EmptyStateProps = {
  kind: 'by-design',
  title: 'No project yet',
  body: 'You are on no project, so there is nothing to show here.',
  action: (
    <Button asChild size="sm">
      <RouterLink to="/projects" data-testid="Home.NoProject.Projects">
        Go to Projects
      </RouterLink>
    </Button>
  ),
};

/** Also Today's: rows that hold the region's shape, and say so when the wait is long. */
export function HomeSkeleton() {
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    const timer = setTimeout(() => setSlow(true), SLOW_AFTER_MS);
    return () => clearTimeout(timer);
  }, []);

  return (
    <div className="flex flex-col gap-2 py-3">
      {[0, 1, 2].map((row) => (
        <Skeleton key={row} className="h-6 rounded-sm" />
      ))}
      {slow && <p className="m-0 text-[12px] text-ink-3">Still loading…</p>}
    </div>
  );
}

/** One region of Activity: its own panel, and its own loading, failed and empty states. */
export function HomeRegion<T>({
  testId,
  title,
  query,
  noProject,
  isEmpty,
  emptyTitle,
  children,
}: {
  testId: string;
  title: string;
  query: UseQueryResult<T>;
  noProject: boolean;
  isEmpty: (data: T) => boolean;
  emptyTitle: string;
  children: (data: T) => ReactNode;
}) {
  return (
    <Panel flush testId={testId} title={title}>
      <div className="px-3.5">
        <DataRegion
          testId={`${testId}.Content`}
          state={{ ...query, refetch: () => void query.refetch() }}
          isEmpty={isEmpty}
          empty={noProject ? NO_PROJECT : { kind: 'by-design', title: emptyTitle }}
          skeleton={<HomeSkeleton />}
        >
          {children}
        </DataRegion>
      </div>
    </Panel>
  );
}
