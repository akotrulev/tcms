/**
 * Plan 051, S7: how each story of the stack's open release stands against its test cases.
 * `?stack=` picks the stack, `?case=` the case shown beside the map, `?as=list` the text view.
 * `?story=` is written only for a case that proves several stories.
 */
import { ArrowLeft } from 'lucide-react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';

import { useReleaseProof } from '../../api/queries';
import type { ProofCase, ProofIssue, ReleaseProof } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { ResultBar, Segmented } from '../../components/kit';
import { Button, Skeleton } from '../../components/ui';
import { formatCount } from '../../lib/format';
import { releaseCaseOutcomeLabels } from '../../lib/labels';
import { SprintStackPicker } from '../releases/SprintStackPicker';
import { useSprint } from '../releases/useSprint';
import { isSharedCase, pickedCase } from './proofCases';
import { ProofGrid } from './ProofGrid';
import { ProofList } from './ProofList';
import { SelectedCase } from './SelectedCase';
import { shipRoomPath } from './shipPaths';
import { SprintRegion } from './SprintRegion';

type View = 'map' | 'list';

export function ProofMapPage() {
  const { projectId = '' } = useParams();
  const sprint = useSprint(projectId);
  const [params, setParams] = useSearchParams();
  const view: View = params.get('as') === 'list' ? 'list' : 'map';

  const showAs = (next: View) =>
    setParams(
      (current) => {
        const after = new URLSearchParams(current);
        if (next === 'list') after.set('as', 'list');
        else after.delete('as');
        return after;
      },
      { replace: true },
    );

  return (
    <>
      <PageHeader
        testId="ProofMap.Header"
        title="Proof map"
        subtitle={
          sprint.stack && sprint.release
            ? `Tests in ${sprint.stack.name} ${sprint.release.version}`
            : undefined
        }
        views={
          <Segmented<View>
            label="View"
            testId="ProofMap.ViewSwitch"
            value={view}
            onChange={showAs}
            options={[
              { value: 'map', label: 'Map' },
              { value: 'list', label: 'List' },
            ]}
          />
        }
        actions={
          <>
            <Button asChild variant="quiet" data-testid="ProofMap.Back">
              <RouterLink to={shipRoomPath(projectId, sprint.stack?.id)}>
                <ArrowLeft aria-hidden className="size-4" />
                Ship room
              </RouterLink>
            </Button>
            <SprintStackPicker sprint={sprint} testId="ProofMap.StackPicker" />
          </>
        }
      />

      <SprintRegion projectId={projectId} sprint={sprint} testId="ProofMap.Sprint">
        {(_stack, releaseId) => <Proof releaseId={releaseId} view={view} />}
      </SprintRegion>
    </>
  );
}

function Proof({ releaseId, view }: { releaseId: string; view: View }) {
  const proof = useReleaseProof(releaseId);

  return (
    <DataRegion
      testId="ProofMap.Region"
      state={{ ...proof, refetch: () => void proof.refetch() }}
      skeleton={<Skeleton className="h-72 rounded-xl" />}
      isEmpty={(data) => data.issues.length === 0}
      empty={{
        kind: 'no-records',
        title: 'No story in this release yet',
        body: 'A story shows here once it targets the release, with a mark for each of its test cases.',
      }}
    >
      {(data) => <Loaded proof={data} view={view} />}
    </DataRegion>
  );
}

function Loaded({ proof, view }: { proof: ReleaseProof; view: View }) {
  const [params, setParams] = useSearchParams();
  const picked = pickedCase(proof, params.get('case'), params.get('story'));

  const pick = (issue: ProofIssue, linked: ProofCase) =>
    setParams(
      (current) => {
        const after = new URLSearchParams(current);
        after.set('case', linked.caseId);
        if (isSharedCase(proof, linked.caseId)) after.set('story', issue.key);
        else after.delete('story');
        return after;
      },
      { replace: true },
    );

  const Rows = view === 'list' ? ProofList : ProofGrid;

  return (
    <div className="flex flex-wrap items-start gap-6">
      <div className="flex min-w-0 flex-[999_1_480px] flex-col gap-3.5">
        <Legend proof={proof} />
        <Rows proof={proof} picked={picked} onPick={pick} />
      </div>
      <aside
        aria-label="Selected case"
        aria-live="polite"
        data-testid="ProofMap.Selected"
        className="min-w-0 flex-[1_1_300px] rounded-xl border border-line bg-panel p-5"
      >
        {picked ? (
          <SelectedCase
            key={`${picked.issue.key} ${picked.linked.caseId}`}
            proof={proof}
            picked={picked}
          />
        ) : (
          <p className="m-0 text-[13px] text-ink-2">Pick a case to see its result.</p>
        )}
      </aside>
    </div>
  );
}

/** The bar is for the eye; the counts beside it are the same facts in words. */
function Legend({ proof }: { proof: ReleaseProof }) {
  const { passed, failed, blockedOrSkipped, notRun, stale } = proof.totals.cases;
  const counts = [
    { outcome: 'PASSED', count: passed },
    { outcome: 'FAILED', count: failed },
    { outcome: 'BLOCKED_OR_SKIPPED', count: blockedOrSkipped },
    { outcome: 'NOT_RUN', count: notRun },
    { outcome: 'STALE', count: stale },
  ] as const;

  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
      <div aria-hidden className="max-w-[320px] flex-[1_1_200px]">
        <ResultBar
          passed={passed}
          failed={failed}
          blocked={blockedOrSkipped}
          untested={notRun + stale}
          className="h-2"
        />
      </div>
      <ul
        data-testid="ProofMap.Legend"
        className="m-0 flex list-none flex-wrap gap-x-3.5 gap-y-1 p-0 text-[12px] text-ink-2"
      >
        {counts.map(({ outcome, count }) => (
          <li key={outcome}>{`${formatCount(count)} ${releaseCaseOutcomeLabels[outcome].toLowerCase()}`}</li>
        ))}
      </ul>
    </div>
  );
}
