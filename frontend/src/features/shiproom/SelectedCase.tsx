/**
 * Plan 051, S7: the picked case's newest result for the release, with **Run again** and **Open the
 * story**. The page it links to as the result holds the earlier runs and the failing step.
 */
import { Link as RouterLink, useLocation } from 'react-router-dom';

import type { ReleaseProof } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge, type BadgeTone } from '../../components/kit';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { releaseCaseOutcomeLabels } from '../../lib/labels';
import { runnerAddress, useStartTesting } from '../runs/useStartTesting';
import type { PickedCase } from './proofCases';
import { storyPath } from './shipPaths';

const TONES: Record<PickedCase['linked']['outcome'], BadgeTone> = {
  PASSED: 'passed',
  FAILED: 'failed',
  BLOCKED_OR_SKIPPED: 'blocked',
  NOT_RUN: 'plain',
  STALE: 'retest',
};

/** Give it a `key` per case: a refused run is forgotten when another case is picked. */
export function SelectedCase({ proof, picked }: { proof: ReleaseProof; picked: PickedCase }) {
  const location = useLocation();
  const testing = useStartTesting();
  const { issue, linked } = picked;
  const { projectId } = proof;
  const from = `${location.pathname}${location.search}`;

  return (
    <div className="flex flex-col gap-4">
      <div>
        <p className="m-0 font-mono text-[11px] font-medium tracking-[.06em] text-ink-2 uppercase">
          Selected case
        </p>
        <h2 className="m-0 mt-1.5 text-[18px] leading-[1.3] font-semibold text-ink">
          <span className="mb-0.5 block">
            <Identifier variant="muted">{linked.caseKey}</Identifier>
          </span>
          {linked.title}
        </h2>
      </div>

      <div>
        <Badge tone={TONES[linked.outcome]}>{releaseCaseOutcomeLabels[linked.outcome]}</Badge>
      </div>

      <dl className="m-0 grid grid-cols-[84px_minmax(0,1fr)] gap-x-3 gap-y-1.5 text-[13px]">
        <dt className="text-ink-2">Proves</dt>
        <dd className="m-0 text-ink">
          <Identifier variant="muted">{issue.key}</Identifier> {issue.title}
        </dd>
        <dt className="text-ink-2">Last run</dt>
        <dd className="m-0 text-ink">
          {linked.executedAt
            ? [formatDateTime(linked.executedAt), linked.executedBy?.displayName]
                .filter(Boolean)
                .join(', ')
            : 'Not run for this release'}
        </dd>
        <dt className="text-ink-2">Build</dt>
        <dd className="m-0 text-ink">
          {linked.build ? <Identifier>{linked.build}</Identifier> : 'Not named'}
        </dd>
      </dl>

      <div className="flex flex-wrap gap-2">
        <PermissionGate projectId={projectId} permission="result:submit">
          {({ allowed, reason }) => (
            <Button
              variant="primary"
              disabled={!allowed || testing.starting}
              title={allowed ? undefined : reason}
              onClick={() => testing.start({ proof, issue, from, caseIds: [linked.caseId] })}
              data-testid="ProofMap.RerunButton"
            >
              {testing.starting ? 'Starting…' : 'Run again'}
            </Button>
          )}
        </PermissionGate>
        <Button asChild data-testid="ProofMap.OpenStory">
          <RouterLink to={storyPath(projectId, proof.stackId, issue.key)}>Open the story</RouterLink>
        </Button>
        {linked.runId && linked.executionId && (
          <Button asChild variant="quiet" data-testid="ProofMap.OpenResult">
            <RouterLink
              to={runnerAddress({
                projectId,
                runId: linked.runId,
                executionId: linked.executionId,
                from,
              })}
            >
              Open the result
            </RouterLink>
          </Button>
        )}
      </div>

      {testing.refused && (
        <div className="flex flex-col items-start gap-1.5" data-testid="ProofMap.RunRefused">
          <p role="alert" className="m-0 text-[13px] text-[color:var(--color-failed)]">
            {testing.refused.text}
          </p>
          {testing.refused.runAnyway && (
            <PermissionGate projectId={projectId} permission="project:contribute">
              {({ allowed, reason }) => (
                <Button
                  size="sm"
                  disabled={!allowed || testing.starting}
                  title={allowed ? undefined : reason}
                  onClick={testing.refused?.runAnyway}
                  data-testid="ProofMap.RunAnywayButton"
                >
                  Run anyway
                </Button>
              )}
            </PermissionGate>
          )}
        </div>
      )}
    </div>
  );
}
