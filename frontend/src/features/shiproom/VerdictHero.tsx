/**
 * Plan 051, S6, region 1: whether the stack's open release can be cut, how many things stand in the
 * way, and Built, Proven and Unblocked — each n of the same `totals.issues`. The verdict is the proof
 * read's, never readiness's, which counts results from before a story's last change.
 */
import { CircleCheck, CircleDashed, TriangleAlert, type LucideIcon } from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';

import { useReleaseProof } from '../../api/queries';
import type { ProofVerdict, ReleaseProof } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { Badge, type BadgeTone } from '../../components/kit';
import { Button, Skeleton } from '../../components/ui';
import { formatCount, plural } from '../../lib/format';
import { proofVerdictLabels } from '../../lib/labels';
import { obstaclesOf } from './obstacles';
import { targetLine } from './releaseDates';
import { boardPath, proofPath, releasePath } from './shipPaths';

const TEST_ID = 'ShipRoom';

const VERDICT_MARKS: Record<ProofVerdict, { tone: BadgeTone; icon: LucideIcon }> = {
  READY: { tone: 'passed', icon: CircleCheck },
  NOT_READY: { tone: 'blocked', icon: TriangleAlert },
  NOT_TESTED: { tone: 'plain', icon: CircleDashed },
};

export function VerdictHero({ projectId, releaseId }: { projectId: string; releaseId: string }) {
  const proof = useReleaseProof(releaseId);

  return (
    <DataRegion
      testId={`${TEST_ID}.Verdict.Region`}
      state={{ ...proof, refetch: () => void proof.refetch() }}
      skeleton={<Skeleton className="h-44 rounded-2xl" />}
    >
      {(data) => <Hero projectId={projectId} proof={data} />}
    </DataRegion>
  );
}

function headline(proof: ReleaseProof): string {
  if (proof.totals.issues === 0) return 'No story is in this release yet.';
  if (proof.verdict === 'READY') return 'Nothing stands in the way of the cut.';
  const count = obstaclesOf(proof).length;
  return `${plural(count, 'thing')} ${count === 1 ? 'stands' : 'stand'} in the way.`;
}

function Hero({ projectId, proof }: { projectId: string; proof: ReleaseProof }) {
  const gate = useCan(projectId);
  const { tone, icon: Icon } = VERDICT_MARKS[proof.verdict];
  const { issues, built, proven, blocked } = proof.totals;
  const mayCut = proof.verdict === 'READY' && !gate.pending && gate.can('release:cut');

  return (
    <section
      aria-label="Verdict"
      data-testid={`${TEST_ID}.Verdict`}
      className="flex flex-wrap items-center gap-x-12 gap-y-6 rounded-2xl border border-line bg-panel p-5 shadow-e1 md:p-7"
    >
      <div className="flex min-w-0 flex-[1_1_320px] flex-col items-start gap-3">
        <Badge tone={tone}>
          <Icon aria-hidden className="size-3.5" />
          {proofVerdictLabels[proof.verdict]}
        </Badge>
        <h2 className="m-0 text-[26px] leading-[1.15] font-semibold tracking-[-.02em] text-ink">
          {headline(proof)}
        </h2>
        <p className="m-0 flex flex-wrap gap-x-3 text-[13px] text-ink-2">
          <RouterLink
            to={releasePath(projectId, proof.releaseId)}
            className="font-semibold text-ink no-underline hover:underline"
          >
            {`${proof.stackName} ${proof.version}`}
          </RouterLink>
          <span>{targetLine(proof.targetDate)}</span>
        </p>
        {mayCut && (
          <Button
            asChild
            variant={obstaclesOf(proof).length === 0 ? 'primary' : 'ghost'}
            data-testid={`${TEST_ID}.CutLink`}
          >
            <RouterLink to={`/projects/${projectId}/releases/${proof.releaseId}/cut`}>
              Cut release
            </RouterLink>
          </Button>
        )}
      </div>

      <div className="flex min-w-0 flex-[1.15_1_360px] flex-wrap gap-x-6 gap-y-5">
        <Gauge
          name="Built"
          count={built}
          total={issues}
          detail="in the release"
          to={boardPath(projectId, proof.stackId)}
          fill="var(--color-skipped)"
        />
        <Gauge
          name="Proven"
          count={proven}
          total={issues}
          detail="every case passed"
          to={proofPath(projectId, proof.stackId)}
          fill="var(--color-passed)"
        />
        <Gauge
          name="Unblocked"
          count={issues - blocked}
          total={issues}
          detail={blocked === 0 ? 'none blocked' : `${formatCount(blocked)} blocked`}
          to={boardPath(projectId, proof.stackId)}
          fill="var(--color-steel)"
        />
      </div>
    </section>
  );
}

function Gauge({
  name,
  count,
  total,
  detail,
  to,
  fill,
}: {
  name: 'Built' | 'Proven' | 'Unblocked';
  count: number;
  total: number;
  detail: string;
  to: string;
  fill: string;
}) {
  return (
    <RouterLink
      to={to}
      data-testid={`${TEST_ID}.Gauge.${name}`}
      className="flex min-w-0 flex-[1_1_110px] flex-col gap-2 text-ink no-underline"
    >
      <b className="font-mono text-[28px] leading-none font-semibold tabular-nums">
        {formatCount(count)}
        <span className="text-[15px] font-medium text-ink-2">{` of ${formatCount(total)}`}</span>
      </b>
      <span aria-hidden className="block h-2 overflow-hidden rounded-sm bg-wash-3">
        <span
          className="block h-full"
          style={{ width: `${total === 0 ? 0 : (count / total) * 100}%`, background: fill }}
        />
      </span>
      <span className="flex flex-col">
        <strong className="text-[13px] leading-[1.3] font-semibold">{name}</strong>
        <span className="text-[12px] text-ink-2">{detail}</span>
      </span>
    </RouterLink>
  );
}
