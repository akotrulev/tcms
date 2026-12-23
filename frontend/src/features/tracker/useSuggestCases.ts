/**
 * Plan 047: asking for case suggestions. The request queues one job an issue, and with a key saved
 * each job is run on it through the gateway at once; without one it is left waiting.
 *
 * The key goes to the gateway only.
 */
import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { ApiError } from '../../api/client';
import {
  useCaseSuggestionJobs,
  useFollowCaseSuggestionJobs,
  useRequestCaseSuggestions,
} from '../../api/queries';
import { inFlight } from '../../api/queries/assist';
import { keys } from '../../api/queries/keys';
import type { AiJobWaitingReason } from '../../api/types';
import { describeGatewayError, type GatewayProblem } from '../../lib/describeError';
import { runJob } from '../assistant/gatewayClient';
import { useModelKey } from '../assistant/keyStore';

/** How long the job list is watched after asking. */
const QUEUEING_MS = 20_000;

/** Where the newest suggestion job of an issue stands. */
export type SuggestionRun =
  | { state: 'looking' }
  | { state: 'waiting'; reason: AiJobWaitingReason | null }
  | { state: 'failed' }
  | { state: 'done'; summary: string | null }
  | { state: 'unread' };

export function useSuggestCases(projectId: string, { enabled }: { enabled: boolean }) {
  const client = useQueryClient();
  const modelKey = useModelKey();
  const [pollUntil, setPollUntil] = useState(0);
  const jobs = useCaseSuggestionJobs(projectId, { enabled, pollUntil });
  useFollowCaseSuggestionJobs(projectId, jobs.data);
  const request = useRequestCaseSuggestions(projectId);

  /* The issues being asked for and claimed, before the job list can say so. */
  const [starting, setStarting] = useState<ReadonlySet<string>>(new Set());
  const [needsKey, setNeedsKey] = useState(false);
  const [problem, setProblem] = useState<GatewayProblem>();

  const claim = async (jobIds: readonly string[]) => {
    if (!modelKey) return;
    for (const jobId of jobIds) {
      try {
        await runJob(jobId, projectId, modelKey);
      } catch (error) {
        /* A 409 is a job somebody else took; anything else would fail the next one too. */
        if (error instanceof ApiError && error.status === 409) continue;
        setProblem(describeGatewayError(error));
        return;
      }
    }
  };

  const start = async (issueKeys: readonly string[]) => {
    setProblem(undefined);
    setNeedsKey(modelKey === null);
    setStarting((current) => new Set([...current, ...issueKeys]));

    /* A refused request is announced by the query client; the others still run. */
    const asked = await Promise.allSettled(issueKeys.map((key) => request.mutateAsync(key)));
    setPollUntil(Date.now() + QUEUEING_MS);
    await claim(asked.flatMap((one) => (one.status === 'fulfilled' ? [one.value.jobId] : [])));
    await client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });

    setStarting((current) => new Set([...current].filter((key) => !issueKeys.includes(key))));
  };

  const runOf = (issueKey: string): SuggestionRun | null => {
    if (starting.has(issueKey)) return { state: 'looking' };
    if (!enabled) return null;
    if (jobs.isError && !jobs.data) return { state: 'unread' };
    const job = jobs.data?.find((one) => one.subjectKey === issueKey);
    if (!job) return null;
    if (inFlight(job)) return { state: 'looking' };
    if (job.state === 'WAITING') return { state: 'waiting', reason: job.waitingReason };
    if (job.state === 'FAILED') return { state: 'failed' };
    return job.state === 'DONE' ? { state: 'done', summary: job.summary } : null;
  };

  return {
    suggest: (issueKeys: readonly string[]) => void start(issueKeys),
    runOf,
    reread: () => void jobs.refetch(),
    needsKey,
    closeKeyPrompt: () => setNeedsKey(false),
    problem,
  };
}
