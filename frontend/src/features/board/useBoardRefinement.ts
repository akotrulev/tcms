/**
 * Plan 048, S2 — the refinement side of a board: one read of the `story.refine` jobs for all its cards,
 * asking for a proposal, and reading the cards again when a run moves. Nothing is read unless the board is
 * one of kind `REFINEMENT`.
 */
import { useMemo, useState } from 'react';
import { useAssist, useFollowBoardRefinementJobs, useRefinementJobs } from '../../api/queries';
import type { AiJob } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { useModelKey } from '../assistant/keyStore';
import { useRequestRefinement } from '../tracker/useRequestRefinement';
import type { RefinementCards } from './refinementCards';

const NO_JOBS: ReadonlyMap<string, AiJob> = new Map();

/** The list is newest first, so the first job of an issue is the one that speaks for it. */
function newestByIssue(jobs: readonly AiJob[]): ReadonlyMap<string, AiJob> {
  const byKey = new Map<string, AiJob>();
  for (const job of jobs) {
    if (job.subjectKey && !byKey.has(job.subjectKey)) byKey.set(job.subjectKey, job);
  }
  return byKey;
}

export function useBoardRefinement(projectId: string, refining: boolean) {
  const assist = useAssist({ enabled: refining });
  const ai = refining && assist.data?.enabled === true;
  const asker = useRequestRefinement(projectId);
  const jobs = useRefinementJobs(projectId, { enabled: ai, pollUntil: asker.pollUntil });
  useFollowBoardRefinementJobs(jobs.data);

  const hasKey = useModelKey() !== null;
  const gate = useCan(projectId);
  const askRefusal = gate.can('project:contribute') ? undefined : gate.reason('project:contribute');
  const [target, setTarget] = useState<{ issueKey: string; opener: HTMLElement | null } | null>(null);

  const jobOf = useMemo(() => (ai && jobs.data ? newestByIssue(jobs.data) : NO_JOBS), [ai, jobs.data]);

  const cards = useMemo<RefinementCards | null>(
    () =>
      refining
        ? {
            jobOf,
            hasKey,
            ask: ai ? (issueKey, opener) => setTarget({ issueKey, opener }) : null,
            askRefusal,
          }
        : null,
    [refining, jobOf, hasKey, ai, askRefusal],
  );

  return {
    cards,
    /** The card being asked about, or null. */
    target: target && { ...target, waiting: jobOf.get(target.issueKey)?.state === 'WAITING' },
    close: () => setTarget(null),
    request: asker.request,
    asking: asker.asking,
    problem: refining ? asker.problem : undefined,
    jobsUnread: ai && jobs.isError,
    retryJobs: () => void jobs.refetch(),
  };
}
