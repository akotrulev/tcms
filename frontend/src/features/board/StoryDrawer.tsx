/**
 * Plan 051, S4: a story beside the board, opened by `?issue=`, so the address restores it and the
 * browser's back closes it. The header is the board's own card; each tab reads for itself.
 */
import { ExternalLink, Flag, X } from 'lucide-react';
import { lazy, Suspense, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useIssueComments, useReleaseProof } from '../../api/queries';
import type { BoardContents, BoardIssueCard, Stack } from '../../api/types';
import { DataRegion, type DataRegionState } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Button, Skeleton, Tabs, TabsContent, TabsList, TabsTrigger } from '../../components/ui';
import { Sheet, SheetContent, SheetTitle } from '../../components/ui/sheet';
import { useReturnFocus } from '../settings/useReturnFocus';
import { TypeIcon } from '../tracker/TypeIcon';
import { StoryTests } from './StoryTests';

/* The other two tabs draw Markdown, which the board itself has no use for. */
const StoryDetails = lazy(() =>
  import('./StoryDetails').then((m) => ({ default: m.StoryDetails })),
);
const StoryActivity = lazy(() =>
  import('./StoryActivity').then((m) => ({ default: m.StoryActivity })),
);

export function StoryDrawer({
  projectId,
  issueKey,
  board,
  card,
  releaseId,
  stacks,
  onClose,
}: {
  projectId: string;
  issueKey: string;
  /** The board's cards read, which says whether the story is on this board. */
  board: DataRegionState<BoardContents>;
  card: BoardIssueCard | undefined;
  releaseId: string | undefined;
  stacks: DataRegionState<Stack[]>;
  onClose: () => void;
}) {
  const returnFocus = useReturnFocus();

  return (
    <Sheet open onOpenChange={(open) => !open && onClose()}>
      <SheetContent
        aria-describedby={undefined}
        data-testid="StoryDrawer"
        onCloseAutoFocus={returnFocus}
      >
        <div className="flex items-center gap-2 px-4 pt-3 text-[12.5px] text-ink-2">
          {card && (
            <TypeIcon
              type={{
                name: card.typeName,
                level: card.typeLevel,
                countsTowardCompletion: card.countsTowardCompletion,
              }}
            />
          )}
          <Identifier variant="muted">{issueKey}</Identifier>
          {card && <span>{card.status.name}</span>}
          <span className="flex-1" />
          <Button size="sm" variant="quiet" asChild>
            <RouterLink
              to={`/issues/${encodeURIComponent(issueKey)}`}
              data-testid="StoryDrawer.OpenIssue"
            >
              <ExternalLink aria-hidden className="size-3" />
              Open the issue
            </RouterLink>
          </Button>
          <Button
            size="sm"
            variant="quiet"
            aria-label="Close"
            onClick={onClose}
            data-testid="StoryDrawer.Close"
          >
            <X aria-hidden className="size-4" />
          </Button>
        </div>

        {card ? (
          <Story
            projectId={projectId}
            card={card}
            releaseId={releaseId}
            stacks={stacks}
          />
        ) : (
          <div className="px-4 py-3">
            <SheetTitle>{issueKey}</SheetTitle>
            <DataRegion testId="StoryDrawer.Board" state={board}>
              {() => (
                <p data-testid="StoryDrawer.NotHere" className="m-0 mt-2 text-[13px] text-ink-2">
                  {`${issueKey} is not on this board. Open the issue to read it.`}
                </p>
              )}
            </DataRegion>
          </div>
        )}
      </SheetContent>
    </Sheet>
  );
}

function Story({
  projectId,
  card,
  releaseId,
  stacks,
}: {
  projectId: string;
  card: BoardIssueCard;
  releaseId: string | undefined;
  stacks: DataRegionState<Stack[]>;
}) {
  const [tab, setTab] = useState('tests');
  /* Once opened, Activity stays mounted: a half-written comment survives a look at another tab. */
  const [commented, setCommented] = useState(false);
  const proof = useReleaseProof(releaseId);
  const comments = useIssueComments(card.key);
  const caseCount = proof.data?.issues.find((row) => row.key === card.key)?.cases.length;
  const release =
    card.stack && card.releaseVersion
      ? `${card.stack.name} ${card.releaseVersion}`
      : 'No release';

  return (
    <>
      <div className="flex flex-col gap-1 border-b border-line px-4 pt-1 pb-3">
        <SheetTitle>
          <span className="sr-only">{`${card.key}, `}</span>
          {card.title}
        </SheetTitle>
        <p className="m-0 text-[12.5px] text-ink-2">
          {`${release} · ${card.assignee?.displayName ?? 'Unassigned'}`}
        </p>
        {card.blocked && (
          <p className="m-0 flex items-start gap-1 text-[12.5px] text-ink-2">
            <Flag aria-hidden className="mt-0.5 size-3 flex-none text-[color:var(--color-blocked)]" />
            <span>
              <strong>Blocked.</strong> {card.blocked.reason}
            </span>
          </p>
        )}
      </div>

      <Tabs
        value={tab}
        onValueChange={(next) => {
          setTab(next);
          if (next === 'activity') setCommented(true);
        }}
        className="px-4 py-3"
      >
        <TabsList aria-label="Story sections">
          <TabsTrigger value="tests" data-testid="StoryDrawer.Tab.Tests">
            {caseCount === undefined ? 'Tests' : `Tests (${caseCount})`}
          </TabsTrigger>
          <TabsTrigger value="details" data-testid="StoryDrawer.Tab.Details">
            Details
          </TabsTrigger>
          <TabsTrigger value="activity" data-testid="StoryDrawer.Tab.Activity">
            {comments.data === undefined ? 'Activity' : `Activity (${comments.data.length})`}
          </TabsTrigger>
        </TabsList>

        <TabsContent value="tests" className="mt-3">
          <StoryTests
            projectId={projectId}
            issueKey={card.key}
            releaseId={releaseId}
            stacks={stacks}
          />
        </TabsContent>
        <TabsContent value="details" className="mt-3">
          <Suspense fallback={<Skeleton className="h-24 rounded-md" />}>
            <StoryDetails issueKey={card.key} />
          </Suspense>
        </TabsContent>
        <TabsContent value="activity" className="mt-3" forceMount hidden={tab !== 'activity'}>
          {commented && (
            <Suspense fallback={<Skeleton className="h-24 rounded-md" />}>
              <StoryActivity issueKey={card.key} projectId={projectId} />
            </Suspense>
          )}
        </TabsContent>
      </Tabs>
    </>
  );
}
