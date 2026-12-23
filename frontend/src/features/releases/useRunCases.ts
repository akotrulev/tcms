/**
 * Plan 047: a run over linked cases, for a release's version and stack, opened as soon as it exists.
 * A run refused because a case is not approved is offered again with the override.
 */
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useCreateRun } from '../../api/queries';
import type { ReleaseContents } from '../../api/types';
import { refusalText } from '../../lib/refusalText';

export interface RunRefused {
  text: string;
  /** Absent when an override would not help. */
  runAnyway?: () => void;
}

export function useRunCases(
  projectId: string,
  release: Pick<ReleaseContents, 'version' | 'stackName'>,
) {
  const navigate = useNavigate();
  const create = useCreateRun(projectId);
  const [refused, setRefused] = useState<RunRefused | null>(null);

  const start = async (subject: string, caseIds: readonly string[], override: boolean) => {
    setRefused(null);
    try {
      const run = await create.mutateAsync({
        name: `${release.version} · ${subject}`,
        releaseVersion: release.version,
        releaseStack: release.stackName,
        caseIds: [...caseIds],
        ...(override ? { overrideApprovalGate: true } : {}),
      });
      void navigate(`/projects/${projectId}/runs/${run.id}`);
    } catch (error) {
      /* The approval gate is the only 409 a create answers. */
      const gated = !override && error instanceof ApiError && error.status === 409;
      setRefused({
        text: refusalText(error),
        runAnyway: gated ? () => void start(subject, caseIds, true) : undefined,
      });
    }
  };

  return {
    /** `subject` names the run after the version: an issue's key or an area. */
    run: (subject: string, caseIds: readonly string[]) => void start(subject, caseIds, false),
    starting: create.isPending,
    refused,
  };
}
