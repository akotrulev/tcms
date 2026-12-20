/** Stored files: a draft upload, an issue's file removal, and the bytes a screen has to render. */
import {
  useMutation,
  useQuery,
  useQueryClient,
  type UseQueryResult,
} from '@tanstack/react-query';
import { useCallback } from 'react';
import { TIMEOUTS, api, fetchArtifact } from '../client';
import type { Attachment, Issue, IssueComment } from '../types';
import { keys } from './keys';

export interface DraftUpload {
  file: File;
  signal: AbortSignal;
  onProgress: (fraction: number) => void;
}

/**
 * Stores a file as a draft of this project. No issue holds it until a save names it, and one that no
 * save names is swept after a day.
 *
 * `meta.handled`: the editor says why beside the file that failed. `networkMode: 'always'`: the
 * default pauses a mutation while the browser is offline, which leaves a progress bar at nothing
 * with no reason given, where an attempt fails and offers a retry.
 */
export function useUploadDraft(projectId: string) {
  return useMutation({
    mutationFn: ({ file, signal, onProgress }: DraftUpload) => {
      const form = new FormData();
      form.append('file', file);
      return api.upload<Attachment>(`/projects/${projectId}/uploads`, form, { signal, onProgress });
    },
    meta: { handled: true },
    networkMode: 'always',
  });
}

/**
 * Removes one file from an issue or one of its comments.
 *
 * The issue and the comment holding it drop it at once and take it back if the server refuses. A
 * refusal raises the usual notification, so there is nothing to handle here.
 */
export function useRemoveIssueFile(issueKey: string) {
  const client = useQueryClient();
  const queryKey = keys.issue(issueKey);
  const commentsKey = keys.issueComments(issueKey);
  return useMutation({
    mutationFn: (attachmentId: string) =>
      api.del<void>(`/issues/${encodeURIComponent(issueKey)}/attachments/${attachmentId}`, {
        timeoutMs: TIMEOUTS.interactive,
      }),
    onMutate: async (attachmentId) => {
      await client.cancelQueries({ queryKey, exact: true });
      await client.cancelQueries({ queryKey: commentsKey, exact: true });
      const without = (files: Attachment[]) => files.filter((file) => file.id !== attachmentId);
      const previous = client.getQueryData<Issue>(queryKey);
      if (previous) {
        client.setQueryData<Issue>(queryKey, {
          ...previous,
          attachments: without(previous.attachments),
        });
      }
      const previousComments = client.getQueryData<IssueComment[]>(commentsKey);
      client.setQueryData<IssueComment[]>(commentsKey, (rows) =>
        rows?.map((row) => ({ ...row, attachments: without(row.attachments) })),
      );
      return { previous, previousComments };
    },
    onError: (_error, _attachmentId, context) => {
      if (context?.previous) client.setQueryData(queryKey, context.previous);
      if (context?.previousComments) client.setQueryData(commentsKey, context.previousComments);
    },
    // The issue's key is the prefix its comments are cached under, so both are read again.
    onSettled: () => client.invalidateQueries({ queryKey }),
  });
}

/**
 * A file's **bytes**, for a surface that has to render them rather than offer them.
 *
 * ## Why this is not an `<img src>`
 *
 * The session is a bearer token this client sets per request and there is no cookie anywhere, so a
 * browser-initiated request to an `/api/v1/…` URL carries **no credential** and answers **401**. An
 * `<img src={attachment.url}>` renders as a broken image with nothing failing in any gate.
 * `fetchArtifact` is the guarded, budgeted, credential-carrying read.
 *
 * ## The cached value is the `Blob`, never an object URL
 *
 * An object URL is a **lifetime**, not a value: whoever creates one must revoke it, and a revoked URL
 * sitting in a query cache is a broken image on the next mount that reads it. So the cache holds the
 * blob and the component derives a URL from it (`useObjectUrl`). Two places showing one file share a
 * single download.
 *
 * `staleTime: Infinity` because these bytes cannot change: an attachment is never rewritten, only
 * hard-deleted. `enabled` defers the read until the file is near the screen or asked for.
 */
export function useAttachmentBlob(url: string | undefined, enabled = true): UseQueryResult<Blob> {
  return useQuery({
    queryKey: keys.attachmentBlob(url ?? ''),
    queryFn: ({ signal }) => fetchArtifact(url ?? '', { signal }).then((result) => result.blob),
    enabled: !!url && enabled,
    staleTime: Infinity,
  });
}

/** Stops a read of a file's bytes that is still arriving. */
export function useCancelAttachmentBlob(): (url: string) => void {
  const client = useQueryClient();
  return useCallback(
    (url: string) => void client.cancelQueries({ queryKey: keys.attachmentBlob(url), exact: true }),
    [client],
  );
}
