/**
 * Plan 048 — asks for a refinement of an issue and runs the job on the person's own key. With no key the
 * job is left waiting.
 *
 * The key goes to the gateway only.
 */
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { ApiError } from '../../api/client';
import { useAskForRefinement } from '../../api/queries';
import { keys } from '../../api/queries/keys';
import { describeGatewayError, type GatewayProblem } from '../../lib/describeError';
import { runJob } from '../assistant/gatewayClient';
import { useModelKey } from '../assistant/keyStore';

/** How long the job list is watched after a claim, which it may not show yet. */
const CLAIM_SHOWS_MS = 20_000;

export function useRequestRefinement(projectId: string) {
  const modelKey = useModelKey();
  const client = useQueryClient();
  const ask = useAskForRefinement(projectId);
  const [asking, setAsking] = useState(false);
  const [problem, setProblem] = useState<GatewayProblem>();
  const [pollUntil, setPollUntil] = useState(0);

  const run = async (jobId: string) => {
    if (!modelKey) return;
    setPollUntil(Date.now() + CLAIM_SHOWS_MS);
    try {
      await runJob(jobId, projectId, modelKey);
    } catch (error) {
      /* A 409 is a job somebody else took: the list says so. */
      if (!(error instanceof ApiError && error.status === 409)) {
        setProblem(describeGatewayError(error));
      }
    }
    await client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
  };

  /** True when the server took the request, whatever became of the run. */
  const request = async (issueKey: string, note?: string): Promise<boolean> => {
    setAsking(true);
    setProblem(undefined);
    try {
      const { jobId } = await ask.mutateAsync({ issueKey, note });
      await run(jobId);
      return true;
    } catch {
      /* The query client has announced it. */
      return false;
    } finally {
      setAsking(false);
    }
  };

  return { request, asking, problem, pollUntil };
}
