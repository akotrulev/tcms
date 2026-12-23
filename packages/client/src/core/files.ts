/**
 * The files of an issue (plan 035) — what both adapters do with bytes, once.
 *
 * ## Nothing is held in memory on the way out
 *
 * `fs.openAsBlob` hands the multipart encoder a lazy `Blob`, and `http.ts` forwards the encoded
 * body as a stream, so a 100 MB recording is read from disk as it is sent.
 *
 * ## Every path is checked before the first byte is sent
 *
 * A missing second file must not leave the first one uploaded. `openAsBlob` is not that check on
 * its own: it accepts a directory and only fails when the body is read, halfway through a request.
 *
 * ## The content type is the sender's to state
 *
 * `openAsBlob` gives none, and the server stores what it is told. Without {@link contentTypeOf}
 * every screenshot would be `application/octet-stream`: no picture in the web app and none over MCP.
 */
import { constants, openAsBlob } from 'node:fs';
import { access, stat } from 'node:fs/promises';
import { basename, extname } from 'node:path';

import type { TcmsClient } from '../client.js';
import { TcmsApiError, TcmsClientError, TcmsTimeoutError } from '../errors.js';
import type { TcmsRequestOptions } from '../http.js';
import { TIMEOUTS } from '../budgets.js';
import type { components } from '../schema.js';
import { isUuid } from './identifiers.js';

type Attachment = components['schemas']['Attachment'];
type Issue = components['schemas']['Issue'];
type IssueComment = components['schemas']['IssueComment'];

/** `AttachDraftsInput.draftIds` — one claim takes at most this many. */
export const MAX_DRAFTS_PER_CLAIM = 20;

/** The refusal rules of plan 035 §2, for a 403 whose cause the key alone would misstate. */
export const COMMENT_EDIT_RULE =
  "only the comment's author may edit it, and editing needs `issue:write`. Ask the author, or add "
  + 'a comment of your own.';
export const COMMENT_DELETE_RULE =
  'deleting your own comment needs `project:contribute`; somebody else\'s needs `project:settings`, '
  + 'which a project Manager holds.';
export const FILE_REMOVE_RULE =
  'removing a file you uploaded needs `project:contribute`; somebody else\'s needs '
  + '`project:settings`, which a project Manager holds.';

const CONTENT_TYPES: Readonly<Record<string, string>> = {
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.gif': 'image/gif',
  '.webp': 'image/webp',
  '.svg': 'image/svg+xml',
  '.mp4': 'video/mp4',
  '.mov': 'video/quicktime',
  '.webm': 'video/webm',
  '.pdf': 'application/pdf',
  '.txt': 'text/plain',
  '.log': 'text/plain',
  '.md': 'text/markdown',
  '.csv': 'text/csv',
  '.html': 'text/html',
  '.htm': 'text/html',
  '.xml': 'application/xml',
  '.json': 'application/json',
  '.har': 'application/json',
  '.zip': 'application/zip',
  '.gz': 'application/gzip',
};

export function contentTypeOf(filename: string): string {
  return CONTENT_TYPES[extname(filename).toLowerCase()] ?? 'application/octet-stream';
}

export interface LocalFile {
  blob: Blob;
  /** The last path segment — what the server is told the file is called. */
  name: string;
}

/** Opens every path, or refuses naming the first that cannot be sent. Sends nothing. */
export async function openLocalFiles(paths: readonly string[]): Promise<LocalFile[]> {
  return Promise.all(paths.map(async (path) => {
    let size: number;
    let isFile: boolean;
    try {
      const found = await stat(path);
      size = found.size;
      isFile = found.isFile();
      await access(path, constants.R_OK);
    } catch (error) {
      throw new TcmsClientError(
        `Could not read '${path}', so nothing was sent: `
          + (error instanceof Error ? error.message : String(error)),
      );
    }
    if (!isFile) throw new TcmsClientError(`'${path}' is not a file, so nothing was sent.`);
    if (size === 0) throw new TcmsClientError(`'${path}' is empty, so nothing was sent.`);

    const name = basename(path);
    return { name, blob: await openAsBlob(path, { type: contentTypeOf(name) }) };
  }));
}

/** An id that is about to become a path segment — `..` there would address another resource. */
export function requireFileId(value: string, what: 'file' | 'comment' | 'draft'): string {
  if (!isUuid(value)) {
    throw new TcmsClientError(`'${value}' is not a ${what} id. A ${what} id is a UUID.`);
  }
  return value;
}

async function uploadDraft(
  client: TcmsClient,
  projectId: string,
  file: LocalFile,
  request: TcmsRequestOptions,
): Promise<Attachment> {
  const form = new FormData();
  form.append('file', file.blob, file.name);
  let draft: Attachment | undefined;
  try {
    draft = await client.POST('/projects/{projectId}/uploads', {
      params: { path: { projectId } },
      // The contract types a multipart part as a string; the wire takes the form.
      body: form as unknown as { file: string },
      tcms: { ...request, timeoutClass: 'transfer' },
    });
  } catch (error) {
    // The server refuses a large or an unwanted body before reading it, and the client then sees a
    // closed connection rather than the status.
    if (error instanceof TypeError) {
      throw new Error(
        `The connection closed while sending '${file.name}', so it was not attached. The server `
          + 'may have refused it: a file may be 100 MB, and uploads stop when its disk is nearly '
          + 'full.',
        { cause: error },
      );
    }
    throw error;
  }
  // A proxy that cuts a slow upload off answers 200 with nothing in it: Caddy does.
  if (!draft) {
    throw new Error(
      `'${file.name}' was not attached: the server answered without storing it, as a proxy does `
        + 'when it cuts a slow upload off. Send it again over a faster connection.',
    );
  }
  return draft;
}

/** One draft per file, one at a time. An unclaimed draft is swept after 24 hours. */
export async function uploadDrafts(
  client: TcmsClient,
  projectId: string,
  files: readonly LocalFile[],
  request: TcmsRequestOptions,
): Promise<Attachment[]> {
  const drafts: Attachment[] = [];
  for (const file of files) drafts.push(await uploadDraft(client, projectId, file, request));
  return drafts;
}

/**
 * Drafts for `paths`, beside the draft ids the caller already named, for a record that claims them as
 * it is saved. More than `max` of the two together is refused, and every path is opened before the
 * first byte is sent. `already` is taken as given: its ids are the caller's to check.
 */
export async function draftsBeside(
  client: TcmsClient,
  projectId: () => Promise<string> | string,
  paths: readonly string[],
  already: readonly string[],
  limit: { max: number; refusal: string },
  request: TcmsRequestOptions,
): Promise<string[]> {
  if (paths.length + already.length > limit.max) throw new TcmsClientError(limit.refusal);
  if (paths.length === 0) return [...already];
  const files = await openLocalFiles(paths);
  const drafts = await uploadDrafts(client, await projectId(), files, request);
  return [...already, ...drafts.map((draft) => draft.id)];
}

/**
 * Attaches drafts by id — all or nothing, so a repeat of a call that succeeded is a 409 too. The
 * refusal says so, because the natural reading of it is "send again".
 */
export async function claimDrafts(
  client: TcmsClient,
  key: string,
  draftIds: readonly string[],
  request: TcmsRequestOptions,
): Promise<Issue> {
  if (draftIds.length === 0 || draftIds.length > MAX_DRAFTS_PER_CLAIM) {
    throw new TcmsClientError(`Attach 1 to ${MAX_DRAFTS_PER_CLAIM} files at a time.`);
  }
  for (const id of draftIds) requireFileId(id, 'draft');

  try {
    return await client.POST('/issues/{key}/attachments', {
      params: { path: { key } },
      body: { draftIds: [...draftIds] },
      tcms: request,
    });
  } catch (error) {
    if (error instanceof TcmsApiError && error.type === 'not-your-draft') {
      throw new TcmsApiError({
        ...error,
        detail: `${error.detail} Nothing was attached. If this repeats a call that succeeded, the `
          + 'files are already on the issue: list its files before sending anything again.',
      });
    }
    throw error;
  }
}

/** Uploads the paths and puts them on the issue, in the issue's own project. */
export async function attachFiles(
  client: TcmsClient,
  key: string,
  paths: readonly string[],
  request: TcmsRequestOptions,
): Promise<{ issue: Issue; attached: Attachment[] }> {
  if (paths.length === 0 || paths.length > MAX_DRAFTS_PER_CLAIM) {
    throw new TcmsClientError(`Attach 1 to ${MAX_DRAFTS_PER_CLAIM} files at a time.`);
  }
  const files = await openLocalFiles(paths);
  const issue = await client.GET('/issues/{key}', { params: { path: { key } }, tcms: request });
  const drafts = await uploadDrafts(client, issue.projectId, files, request);
  const after = await claimDrafts(client, key, drafts.map((draft) => draft.id), request);
  const sent = new Set(drafts.map((draft) => draft.id));
  return { issue: after, attached: after.attachments.filter((file) => sent.has(file.id)) };
}

/** `![name](attachment:<id>)` — the one reference form the server and the web app read. */
export function referenceTo(file: Pick<Attachment, 'id' | 'filename'>): string {
  const label = file.filename.replace(/[\r\n]+/g, ' ').replace(/[\\[\]]/g, '\\$&');
  return `![${label}](attachment:${file.id})`;
}

/**
 * The comment body with its files uploaded and named at the end. Saving it claims them.
 *
 * With no path the text is returned as it is and nothing is read.
 */
export async function bodyWithFiles(
  client: TcmsClient,
  key: string,
  body: string,
  paths: readonly string[],
  request: TcmsRequestOptions,
): Promise<string> {
  if (paths.length === 0) return body;
  const files = await openLocalFiles(paths);
  const issue = await client.GET('/issues/{key}', { params: { path: { key } }, tcms: request });
  const drafts = await uploadDrafts(client, issue.projectId, files, request);
  return `${body}\n\n${drafts.map(referenceTo).join('\n')}`;
}

export async function editComment(
  client: TcmsClient,
  key: string,
  commentId: string,
  body: string,
  request: TcmsRequestOptions,
): Promise<IssueComment> {
  return client.PATCH('/issues/{key}/comments/{commentId}', {
    params: { path: { key, commentId: requireFileId(commentId, 'comment') } },
    body: { body },
    tcms: request,
  });
}

export async function deleteComment(
  client: TcmsClient,
  key: string,
  commentId: string,
  request: TcmsRequestOptions,
): Promise<void> {
  await client.DELETE('/issues/{key}/comments/{commentId}', {
    params: { path: { key, commentId: requireFileId(commentId, 'comment') } },
    tcms: request,
  });
}

export async function removeFile(
  client: TcmsClient,
  key: string,
  fileId: string,
  request: TcmsRequestOptions,
): Promise<void> {
  await client.DELETE('/issues/{key}/attachments/{attachmentId}', {
    params: { path: { key, attachmentId: requireFileId(fileId, 'file') } },
    tcms: request,
  });
}

/**
 * One file of the issue, of its comments or of a verdict on it, or the 404 the content route would
 * give. A verdict's files are served on the issue's path and are not in `attachments` (plan 043).
 */
export async function fileOf(
  client: TcmsClient,
  key: string,
  fileId: string,
  request: TcmsRequestOptions,
): Promise<Attachment> {
  requireFileId(fileId, 'file');
  const issue = await client.GET('/issues/{key}', { params: { path: { key } }, tcms: request });
  const found = [...issue.attachments, ...issue.verdicts.flatMap((verdict) => verdict.attachments)]
    .find((file) => file.id === fileId.toLowerCase());
  if (!found) {
    throw new TcmsApiError({
      status: 404,
      detail: `${key} has no file ${fileId}.`,
      method: 'GET',
      path: `/issues/${key}/attachments/${fileId}`,
    });
  }
  return found;
}

/** The bytes, as a stream. The deadline covers reading it, not only the first answer. */
export async function downloadFile(
  client: TcmsClient,
  key: string,
  fileId: string,
  request: TcmsRequestOptions,
): Promise<ReadableStream<Uint8Array>> {
  const stream = await client.GET('/issues/{key}/attachments/{attachmentId}/content', {
    params: { path: { key, attachmentId: requireFileId(fileId, 'file') } },
    parseAs: 'stream',
    headers: { Accept: '*/*' },
    tcms: { ...request, timeoutClass: 'transfer' },
  });
  // A zero-length answer has no stream at all.
  return (stream as ReadableStream<Uint8Array> | null | undefined)
    ?? new ReadableStream({ start: (controller) => { controller.close(); } });
}

/** A body that ran past the deadline halfway, said the way a request that did is said. */
export function transferFailure(
  error: unknown,
  key: string,
  fileId: string,
  request: TcmsRequestOptions,
): unknown {
  if (error instanceof Error || error instanceof DOMException) {
    if (error.name === 'TimeoutError') {
      return new TcmsTimeoutError(
        'GET',
        `/issues/${key}/attachments/${fileId}/content`,
        request.timeoutMs ?? TIMEOUTS.transfer,
      );
    }
  }
  return error;
}
