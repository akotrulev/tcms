/**
 * Plan 049 — asks for a project's digest, runs the job on the person's own key, follows it, and reads Home
 * again when it ends. With no key the job is left waiting.
 *
 * The key goes to the gateway only.
 */
import { useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { ApiError } from '../../api/client';
import { inFlight, useAiJob, useAskForDigest } from '../../api/queries';
import { keys } from '../../api/queries/keys';
import type { HomePeriod } from '../../api/types';
import { describeGatewayError, type GatewayProblem } from '../../lib/describeError';
import { runJob } from '../assistant/gatewayClient';
import { useModelKey } from '../assistant/keyStore';

/** How long a job is watched after a claim, which it may not show yet. */
const CLAIM_SHOWS_MS = 20_000;

/** `followedJobId` and `onFollow` let the caller keep the job while the card that asked is away. */
export function useRequestDigest(
  projectId: string,
  followedJobId?: string,
  onFollow?: (jobId: string) => void,
) {
  const modelKey = useModelKey();
  const client = useQueryClient();
  const ask = useAskForDigest(projectId);
  const [jobId, setJobId] = useState(followedJobId);
  const [asking, setAsking] = useState(false);
  const [problem, setProblem] = useState<GatewayProblem>();
  const [pollUntil, setPollUntil] = useState(0);
  const { data: job } = useAiJob(projectId, jobId, pollUntil);

  const endedJobId = job && job.state !== 'WAITING' && !inFlight(job) ? job.id : undefined;
  useEffect(() => {
    if (endedJobId) void client.invalidateQueries({ queryKey: keys.homeRoot });
  }, [endedJobId, client]);

  const run = async (id: string) => {
    if (!modelKey) return;
    setPollUntil(Date.now() + CLAIM_SHOWS_MS);
    try {
      await runJob(id, projectId, modelKey);
    } catch (error) {
      /* A 409 is a job somebody else took: the job says so. */
      if (!(error instanceof ApiError && error.status === 409)) {
        setProblem(describeGatewayError(error));
      }
    }
  };

  const request = async (since: HomePeriod) => {
    setAsking(true);
    setProblem(undefined);
    try {
      const stored = await ask.mutateAsync(since);
      client.setQueryData(keys.aiJob(projectId, stored.id), stored);
      setJobId(stored.id);
      onFollow?.(stored.id);
      if (stored.state === 'WAITING') await run(stored.id);
      await client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.homeRoot });
    } catch {
      /* The query client has announced it. */
    } finally {
      setAsking(false);
    }
  };

  const hasKey = modelKey !== null;
  const writing = (asking && hasKey) || inFlight(job);

  return { request, job, asking, writing, hasKey, problem };
}
