/**
 * The `curl` line that sends a file through an upload link, for the tools of a server that cannot
 * read the caller's disk (plan 035; a project's link since plan 045).
 */
import { contentTypeOf } from '@tcms/client';

import { InputError, str } from './input.js';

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
