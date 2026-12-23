/**
 * The `curl` line that sends a file through an upload link, for the tools of a server that cannot
 * read the caller's disk (plan 035; a project's link since plan 045).
 */
import { contentTypeOf } from '@tcms/client';

import { InputError, str } from './input.js';
import type { Session } from './session.js';

/** One shell word, whatever it holds. */
function quoted(value: string): string {
  return `'${value.replace(/'/g, `'\\''`)}'`;
}

/** `X-Filename`: percent-encoded UTF-8 (plan 035 D15). The quote is encoded too — it is in a shell. */
function headerName(filename: string): string {
  return encodeURIComponent(filename).replace(/'/g, '%27');
}

/** `filename` and `contentType` as they may go into the line. */
export function linkArguments(input: Record<string, unknown>): {
  filename: string | undefined;
  contentType: string | undefined;
} {
  const filename = str(input, 'filename');
  const contentType = str(input, 'contentType');
  // A control character would put a second line into the curl command.
  // eslint-disable-next-line no-control-regex
  if (filename !== undefined && (/[/\\\u0000-\u001f]/.test(filename) || filename === '')) {
    throw new InputError('`filename` is the file\'s name alone, not a path.');
  }
  if (contentType !== undefined && !/^[\w.+-]+\/[\w.+-]+$/.test(contentType)) {
    throw new InputError('`contentType` is a media type, such as image/png.');
  }
  return { filename, contentType };
}

/**
 * The `curl` line for an upload link. `Content-Type` is not optional: without it `--data-binary`
 * declares `application/x-www-form-urlencoded` and the file is stored under that type.
 */
export function curlLine(
  url: string,
  filename: string | undefined,
  contentType: string | undefined,
): string {
  const path = filename === undefined ? '<path to the file>' : quoted(filename);
  const name = filename === undefined ? '<percent-encoded file name>' : headerName(filename);
  const type = contentType
    ?? (filename === undefined ? '<its content type>' : contentTypeOf(filename));
  return `curl -X PUT --data-binary @${path} -H 'X-Filename: ${name}' `
    + `-H 'Content-Type: ${type}' ${quoted(url)}`;
}

/**
 * A one-time link for one file of the project, and the `curl` line that sends it. `then` is the call
 * that claims the draft the line answers.
 */
export async function projectUploadLink(
  session: Session,
  input: Record<string, unknown>,
  then: string,
): Promise<unknown> {
  const { filename, contentType } = linkArguments(input);
  const link = await session.client.POST('/projects/{projectId}/upload-links', {
    params: { path: { projectId: session.projectId() } }, tcms: session.request,
  });
  return {
    url: link.url,
    expiresAt: link.expiresAt,
    curl: curlLine(link.url, filename, contentType),
    next: `Run the curl line where the file is, then ${then} and \`draftIds: [<the id it answers>]\`. `
      + 'The link takes one file, until `expiresAt`, and is a secret: put it nowhere else. A file '
      + 'over 100 MB, or a nearly full disk, may show only a closed connection: no id means it was '
      + 'not stored. Get a new link before trying again.',
  };
}
