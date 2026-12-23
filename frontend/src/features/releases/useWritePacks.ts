/**
 * Plan 044, S1 — writing sheets on the person's own key: ask for the missing entries, then run each
 * waiting job through the gateway, one claim at a time, while the page stays open. A job queued later
 * for a part asked for here (a follow-up run) is run the same way.
 *
 * The key goes to the gateway only.
 */
import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../../api/client';
import { useFollowPackWriting, usePackWriteJobs, useRequestPackWrite } from '../../api/queries';
import type { PackWriteResult } from '../../api/types';
import { describeGatewayError, type GatewayProblem } from '../../lib/describeError';
import { toast } from '../../notifications/toast';
import { runJob } from '../assistant/gatewayClient';
import { useModelKey } from '../assistant/keyStore';
import { partKey, type PartAddress } from './packView';

/** How long the job list is watched after asking: the job is queued a moment after the request. */
const QUEUEING_MS = 20_000;

export function useWritePacks(
  projectId: string,
  releaseId: string,
  { enabled }: { enabled: boolean },
) {
  const modelKey = useModelKey();
  const [pollUntil, setPollUntil] = useState(0);
  const jobs = usePackWriteJobs(projectId, releaseId, { enabled, pollUntil });
  const { data, refetch } = jobs;
  useFollowPackWriting(releaseId, data, refetch);
  const request = useRequestPackWrite(projectId, releaseId);

  /* The `subjectKey`s of the parts this person asked to have written on their key. */
  const [wanted, setWanted] = useState<ReadonlySet<string>>(new Set());
  const [needsKey, setNeedsKey] = useState(false);
  const [problem, setProblem] = useState<GatewayProblem>();
  const [claims, setClaims] = useState(0);
  const claiming = useRef(false);
  const tried = useRef(new Set<string>());

  useEffect(() => {
    if (!enabled || !modelKey || claiming.current) return;
    const next = data?.find(
      (job) =>
        job.state === 'WAITING' && wanted.has(job.subjectKey ?? '') && !tried.current.has(job.id),
    );
    if (!next) return;
    claiming.current = true;
    tried.current.add(next.id);

    const claim = async () => {
      try {
        await runJob(next.id, projectId, modelKey);
      } catch (error) {
        /* A 409 is a job somebody else took: the list says so, and the next one still runs. */
        if (!(error instanceof ApiError && error.status === 409)) {
          setWanted(new Set());
          setProblem(describeGatewayError(error));
        }
      }
      await refetch();
      claiming.current = false;
      setClaims((count) => count + 1);
    };
    void claim();
  }, [enabled, modelKey, data, wanted, claims, projectId, refetch]);

  /** One part, or with none named every part. Without a key the jobs are asked for and left waiting. */
  const write = async (address?: PartAddress) => {
    setProblem(undefined);
    setNeedsKey(modelKey === null);

    let parts: PackWriteResult['parts'];
    try {
      ({ parts } = await request.mutateAsync(address ? { ...address } : {}));
    } catch {
      /* The query client has announced it. */
      return;
    }
    setPollUntil(Date.now() + QUEUEING_MS);

    const asked = parts.map(({ areaId, part }) => partKey({ areaId: areaId ?? null, part }));
    const waiting = (data ?? [])
      .filter((job) => job.state === 'WAITING')
      .map((job) => job.subjectKey ?? '')
      .filter((key) => !address || key === partKey(address));
    if (asked.length === 0 && waiting.length === 0) {
      toast('Nothing to write', { variant: 'info' });
      return;
    }
    if (!modelKey) return;
    tried.current.clear();
    setWanted((current) => new Set([...current, ...asked, ...waiting]));
  };

  return {
    jobs,
    write: (address?: PartAddress) => void write(address),
    asking: request.isPending,
    needsKey,
    closeKeyPrompt: () => setNeedsKey(false),
    problem,
  };
}

export type WritePacks = ReturnType<typeof useWritePacks>;
