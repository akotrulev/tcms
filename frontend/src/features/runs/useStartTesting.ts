/**
 * Plan 051: the one way to start or continue testing a story of an open release, before its cut. The
 * story's unfinished run is continued where it holds a case still to run; otherwise a run of the cases
 * to run is made for the release's version and stack. Either way the runner opens on the first case
 * without a result.
 */
import { useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { ApiError, newIntentKey } from '../../api/client';
import { releaseProofQueryOptions, runQueryOptions, useCreateRunAcross } from '../../api/queries';
import type {
  ProofCase,
  ProofIssue,
  ReleaseProof,
  TestExecutionSummary,
  TodayItem,
} from '../../api/types';
import { isRunClosed } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { orderedQueue } from './queueOrder';

export interface RunnerTarget {
  projectId: string;
  runId: string;
  executionId: string;
  /** The in-app address the runner returns to. */
  from?: string;
}

export function runnerAddress({ projectId, runId, executionId, from }: RunnerTarget): string {
  const back = from ? `&from=${encodeURIComponent(from)}` : '';
  return `/projects/${projectId}/runs/${runId}/executions/${executionId}?mode=focus${back}`;
}

/** The linked cases that still need running: every one without a pass that counts for the release. */
export function casesToRun(issue: ProofIssue): ProofCase[] {
  return issue.cases.filter((linked) => linked.outcome !== 'PASSED');
}

export type StartTestingInput = ({ proof: ReleaseProof; issue: ProofIssue } | { item: TodayItem }) & {
  /** The in-app address the runner returns to. */
  from: string;
  /** Run exactly these in a new run, whatever is open: "Run again". */
  caseIds?: readonly string[];
};

export interface StartRefused {
  /** The story it is about, for a screen that lists several. */
  issueKey: string;
  text: string;
  /** Absent when an override would not help. */
  runAnyway?: () => void;
}

export interface StartTesting {
  start: (input: StartTestingInput) => void;
  starting: boolean;
  refused: StartRefused | null;
}

const WITHOUT_RESULT = new Set(['UNTESTED', 'RETEST', 'WIP']);

function firstWithoutResult(executions: TestExecutionSummary[], caseIds: readonly string[]) {
  const wanted = new Set(caseIds);
  return orderedQueue(executions).find(
    (row) => wanted.has(row.caseId) && (!row.status || WITHOUT_RESULT.has(row.status.kind)),
  );
}

export function useStartTesting(): StartTesting {
  const navigate = useNavigate();
  const client = useQueryClient();
  const create = useCreateRunAcross();
  const intentKeys = useRef(new Map<string, string>());
  const [starting, setStarting] = useState(false);
  const [refused, setRefused] = useState<StartRefused | null>(null);

  const storyOf = async (input: StartTestingInput) => {
    if (!('item' in input)) return input;
    const { releaseId, issueKey } = input.item;
    if (!releaseId) return undefined;
    const proof = await client.fetchQuery(releaseProofQueryOptions(releaseId));
    const issue = proof.issues.find((row) => row.key === issueKey);
    return issue && { proof, issue };
  };

  const readRun = async (projectId: string, runId: string) => {
    const run = await client.fetchQuery({ ...runQueryOptions(projectId, runId), staleTime: 0 });
    if (!Array.isArray(run?.executions)) {
      throw new ApiError(502, 'The answer about the run was not understood.');
    }
    return run;
  };

  const attempt = async (input: StartTestingInput, override: boolean) => {
    const issueKey = ('item' in input ? input.item.issueKey : input.issue.key) ?? '';
    setRefused(null);
    setStarting(true);
    try {
      const story = await storyOf(input);
      if (!story) {
        setRefused({ issueKey, text: 'This story is no longer in its release.' });
        return;
      }
      const { proof, issue } = story;
      const { projectId } = proof;
      const caseIds = input.caseIds ?? casesToRun(issue).map((linked) => linked.caseId);
      const open = ('item' in input ? input.item.testRunId : null) ?? issue.openRun?.runId;
      const openRunId = input.caseIds ? undefined : open;

      if (openRunId) {
        const run = await readRun(projectId, openRunId);
        const next = isRunClosed(run.status) ? undefined : firstWithoutResult(run.executions, caseIds);
        if (next) {
          void navigate(
            runnerAddress({ projectId, runId: openRunId, executionId: next.id, from: input.from }),
          );
          return;
        }
      }
      if (caseIds.length === 0) {
        setRefused({ issueKey, text: 'No case of this story is left to run.' });
        return;
      }

      const intent = [proof.releaseId, override, ...caseIds].join();
      const idempotencyKey = intentKeys.current.get(intent) ?? newIntentKey();
      intentKeys.current.set(intent, idempotencyKey);
      const created = await create.mutateAsync({
        projectId,
        idempotencyKey,
        input: {
          name: `${proof.version} · ${issue.key}`,
          releaseVersion: proof.version,
          releaseStack: proof.stackName,
          caseIds: [...caseIds],
          ...(override ? { overrideApprovalGate: true } : {}),
        },
      });
      const run = await readRun(projectId, created.id);
      const first = firstWithoutResult(run.executions, caseIds);
      intentKeys.current.delete(intent);
      void navigate(
        first
          ? runnerAddress({ projectId, runId: created.id, executionId: first.id, from: input.from })
          : `/projects/${projectId}/runs/${created.id}`,
      );
    } catch (error) {
      /* The approval gate is the only 409 among these calls. */
      const gated = !override && error instanceof ApiError && error.status === 409;
      setRefused({
        issueKey,
        text: refusalText(error),
        runAnyway: gated ? () => void attempt(input, true) : undefined,
      });
    } finally {
      setStarting(false);
    }
  };

  return { start: (input) => void attempt(input, false), starting, refused };
}
