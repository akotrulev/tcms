/**
 * Findings (plan 046): what a run found, kept in the cut release as a report until a person checks it.
 *
 * Every write is `meta.handled`: a refusal is shown beside what asked for it. Refused or not, the release
 * and the lists are read again, so `finding-changed` shows the other change.
 */
import {
  useMutation,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { TIMEOUTS, api, qs } from '../client';
import type {
  Finding,
  FindingAssign,
  FindingClosure,
  FindingFilters,
  FindingInput,
  FindingLog,
  FindingNote,
  FindingNoteInput,
  FindingSummaryPage,
  FindingUpdate,
  SimilarToFinding,
} from '../types';
import { base, keys } from './keys';
import { invalidateReleaseReaders } from './releases';

export function useFindings(
  projectId: string,
  filters: FindingFilters,
  { enabled = true }: { enabled?: boolean } = {},
): UseQueryResult<FindingSummaryPage> {
  return useQuery({
    queryKey: keys.findings(projectId, filters),
    queryFn: ({ signal }) =>
      api.get<FindingSummaryPage>(`${base(projectId)}/findings${qs(filters)}`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: enabled && projectId !== '',
  });
}

export function useFinding(releaseId: string, findingId: string): UseQueryResult<Finding> {
  return useQuery({
    queryKey: keys.finding(releaseId, findingId),
    queryFn: ({ signal }) =>
      api.get<Finding>(findingUrl(releaseId, findingId), {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
    enabled: releaseId !== '' && findingId !== '',
  });
}

export function useSimilarToFinding(
  releaseId: string,
  findingId: string,
): UseQueryResult<SimilarToFinding> {
  return useQuery({
    queryKey: keys.similarToFinding(releaseId, findingId),
    queryFn: ({ signal }) =>
      api.get<SimilarToFinding>(`${findingUrl(releaseId, findingId)}/similar`, {
        signal,
        timeoutMs: TIMEOUTS.interactive,
      }),
  });
}

/**
 * **Verify and log.** It writes an issue, a comment or a failed verdict, so the issue pages, the lists
 * and the board are read again with the release.
 */
export function useLogFinding(projectId: string, releaseId: string, findingId: string) {
  const client = useQueryClient();
  const sweep = useSweep(projectId, releaseId);
  return useMutation({
    mutationFn: (input: FindingLog) =>
      api.post<Finding>(`${findingUrl(releaseId, findingId)}/log`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSuccess: (saved) => client.setQueryData(keys.finding(releaseId, saved.id), saved),
    onSettled: () => {
      sweep();
      invalidateReleaseReaders(client, projectId);
      void client.invalidateQueries({ queryKey: keys.issueRoot });
      void client.invalidateQueries({ queryKey: keys.issuesRoot(projectId) });
      void client.invalidateQueries({ queryKey: keys.boardCardsRoot });
    },
  });
}

/** `intentKey` is one per finding being written, so a save pressed again after a timeout makes no second one. */
export function useCreateFinding(projectId: string, releaseId: string) {
  return useFindingWrite(
    projectId,
    releaseId,
    ({ input, intentKey }: { input: FindingInput; intentKey: string }) =>
      api.post<Finding>(`/releases/${releaseId}/findings`, input, {
        idempotencyKey: intentKey,
        timeoutMs: TIMEOUTS.interactive,
      }),
  );
}

/** Replaces the whole report: a member left out is cleared. */
export function useUpdateFinding(projectId: string, releaseId: string, findingId: string) {
  return useFindingWrite(projectId, releaseId, (input: FindingUpdate) =>
    api.put<Finding>(findingUrl(releaseId, findingId), input, { timeoutMs: TIMEOUTS.interactive }),
  );
}

export function useAssignFinding(projectId: string, releaseId: string, findingId: string) {
  return useFindingWrite(projectId, releaseId, (input: FindingAssign) =>
    api.put<Finding>(`${findingUrl(releaseId, findingId)}/owner`, input, {
      timeoutMs: TIMEOUTS.interactive,
    }),
  );
}

export function useCloseFinding(projectId: string, releaseId: string, findingId: string) {
  return useFindingWrite(projectId, releaseId, (input: FindingClosure) =>
    api.put<Finding>(`${findingUrl(releaseId, findingId)}/closure`, input, {
      timeoutMs: TIMEOUTS.interactive,
    }),
  );
}

export function useReopenFinding(projectId: string, releaseId: string, findingId: string) {
  return useFindingWrite(projectId, releaseId, (rowVersion: number) =>
    api.del<Finding>(`${findingUrl(releaseId, findingId)}/closure${qs({ rowVersion })}`, {
      timeoutMs: TIMEOUTS.interactive,
    }),
  );
}

export function useAddFindingNote(projectId: string, releaseId: string, findingId: string) {
  const sweep = useSweep(projectId, releaseId);
  return useMutation({
    mutationFn: (input: FindingNoteInput) =>
      api.post<FindingNote>(`${findingUrl(releaseId, findingId)}/notes`, input, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    meta: { handled: true },
    onSettled: sweep,
  });
}

export function useRemoveFindingFile(projectId: string, releaseId: string, findingId: string) {
  const sweep = useSweep(projectId, releaseId);
  return useMutation({
    mutationFn: (attachmentId: string) =>
      api.del<void>(`${findingUrl(releaseId, findingId)}/attachments/${attachmentId}`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onSettled: sweep,
  });
}

const findingUrl = (releaseId: string, findingId: string) =>
  `/releases/${releaseId}/findings/${findingId}`;

/** The finding, the release's marks, the run's findings and every list of the project. */
function useSweep(projectId: string, releaseId: string) {
  const client = useQueryClient();
  return () => {
    void client.invalidateQueries({ queryKey: keys.release(releaseId) });
    void client.invalidateQueries({ queryKey: keys.findingsRoot(projectId) });
  };
}

function useFindingWrite<Variables>(
  projectId: string,
  releaseId: string,
  send: (variables: Variables) => Promise<Finding>,
) {
  const client = useQueryClient();
  const sweep = useSweep(projectId, releaseId);
  return useMutation({
    mutationFn: send,
    meta: { handled: true },
    onSuccess: (saved) => client.setQueryData(keys.finding(releaseId, saved.id), saved),
    onSettled: sweep,
  });
}
