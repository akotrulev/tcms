/**
 * What every upload control in this product agrees about, in one place.
 *
 * There are four owners of an `attachment` row now — an execution's evidence (§67), a case, a
 * documentation page and a `FILE` artifact (#49) — and exactly **one** server-side limit behind all
 * of them: `StorageOptions.MaxFileBytes`, which each of the four upload endpoints applies through
 * `WithUploadLimits` (`UploadLimits.cs`). Four constants named after four owners would be four copies
 * of one deployment setting, free to drift the day somebody raises it.
 */
import { formatBytes } from './format';

/**
 * The instance's upload ceiling, mirroring the default of `StorageOptions.MaxFileBytes` (100 MiB, in
 * `StorageOptions.cs`; `MaxRequestBytes` is 105 MiB so the multipart envelope has room).
 *
 * **Checked client-side as copy, not as security.** The server is the gate and answers **413**. This
 * exists so the user learns before pushing 100 MB over a slow link.
 */
export const MAX_UPLOAD_BYTES = 100 * 1024 * 1024;

/**
 * The ceiling as the product words it. A literal, because `formatBytes` is decimal and prints the
 * 100 MiB above as "105 MB".
 */
export const UPLOAD_LIMIT_LABEL = '100 MB';

export const TOO_LARGE_SENTENCE = `Files can be up to ${UPLOAD_LIMIT_LABEL}`;

/**
 * Why this file cannot be uploaded, or `null` when it can.
 *
 * An **empty** file is refused too, and it is a genuinely separate failure: all the upload endpoints
 * answer a zero-byte part with a `400`, so refusing it here says so before the round trip.
 */
export function uploadRefusal(file: { name: string; size: number }): string | null {
  if (file.size === 0) {
    return `${file.name} is empty. Pick a file with something in it.`;
  }
  if (file.size > MAX_UPLOAD_BYTES) {
    return `${file.name} is ${formatBytes(file.size)}. ${TOO_LARGE_SENTENCE}.`;
  }
  return null;
}

/** The reference a Markdown text names a stored file by: `![name](attachment:<id>)`. */
export const ATTACHMENT_SCHEME = 'attachment:';

/** A file name as Markdown alt text, where a bracket would end it early. */
export function altText(filename: string): string {
  return filename.replace(/[\\[\]]/g, '\\$&');
}

export function attachmentReference(file: { id: string; filename: string }): string {
  return `![${altText(file.filename)}](${ATTACHMENT_SCHEME}${file.id})`;
}

export function isReferenced(text: string, attachmentId: string): boolean {
  return text.includes(`${ATTACHMENT_SCHEME}${attachmentId}`);
}

const PICTURE_TYPES = new Set(['image/png', 'image/jpeg', 'image/gif', 'image/webp']);
const VIDEO_TYPES = new Set(['video/mp4', 'video/webm']);
const RUNNABLE_TYPES = new Set([
  'text/html',
  'image/svg+xml',
  'application/xml',
  'text/xml',
  'application/xhtml+xml',
]);
const RUNNABLE_NAME = /\.(html|htm|svg|xml|xhtml)$/i;

/** The declared content type without its parameters, lower-cased. */
export function mediaType(contentType: string): string {
  return contentType.split(';')[0].trim().toLowerCase();
}

export type FileKind = 'image' | 'video' | 'file';

/**
 * How a stored file is shown. Anything that could run as a document, by its declared type **or** its
 * name, is a plain file: it is saved and never put into a tag, a frame or a navigation, because an
 * object URL carries this app's origin. The server's `DispositionOf` draws the same line.
 */
export function fileKind(file: { contentType: string; filename: string }): FileKind {
  const type = mediaType(file.contentType);
  if (RUNNABLE_TYPES.has(type) || RUNNABLE_NAME.test(file.filename)) return 'file';
  if (PICTURE_TYPES.has(type)) return 'image';
  return VIDEO_TYPES.has(type) ? 'video' : 'file';
}

/** `YYYY-MM-DD-HHmmss` on the reader's own clock, which `toISOString` would not give. */
function localStamp(at: Date): string {
  const two = (part: number) => String(part).padStart(2, '0');
  const date = `${at.getFullYear()}-${two(at.getMonth() + 1)}-${two(at.getDate())}`;
  return `${date}-${two(at.getHours())}${two(at.getMinutes())}${two(at.getSeconds())}`;
}

/**
 * A pasted bitmap under a name that says when it was taken. Every browser calls one `image.png`; a
 * file that arrives with a name of its own keeps it.
 */
export function namedForPaste(file: File): File {
  if (!file.type.startsWith('image/') || !/^(image\.[a-z]+)?$/i.test(file.name)) return file;
  const extension = file.type.slice('image/'.length) || 'png';
  return new File([file], `screenshot-${localStamp(new Date())}.${extension}`, {
    type: file.type,
  });
}
