/**
 * Where `issue file-get` writes, and how.
 *
 * ## The served name is somebody else's input
 *
 * A file's name was chosen by whoever uploaded it. It is reduced to one plain path segment, so it
 * cannot climb out of the folder or land as a hidden file, and a name taken from the server never
 * overwrites a file that is already there: `package.json` is a legal name for an upload. A path the
 * caller typed with `--out` is theirs, and is overwritten as a shell redirect would.
 *
 * The bytes go to a temporary file first, so a download that dies halfway leaves nothing behind and
 * spoils nothing that was there.
 */
import { randomUUID } from 'node:crypto';
import { createWriteStream } from 'node:fs';
import { lstat, rename, rm, stat } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import { Readable } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import type { ReadableStream as NodeReadableStream } from 'node:stream/web';

import { UsageError } from './context.js';

export interface Destination {
  path: string;
}

export function safeFileName(served: string, fallback: string): string {
  const last = served.split(/[/\\]/).pop() ?? '';
  // eslint-disable-next-line no-control-regex -- control characters are exactly what is removed
  const clean = last.replace(/[\u0000-\u001f\u007f]/g, '').replace(/^\.+/, '_');
  return clean === '' || clean === '_' ? fallback : clean;
}

/** Decided before the download, so a refusal costs no transfer. */
export async function destinationOf(
  out: string | undefined,
  file: { id: string; filename: string },
): Promise<Destination> {
  if (out !== undefined && out !== '') {
    const found = await stat(out).catch(() => undefined);
    if (!found?.isDirectory()) {
      const folder = await stat(dirname(out)).catch(() => undefined);
      if (!folder?.isDirectory()) throw new UsageError(`There is no folder '${dirname(out)}'.`);
      return { path: out };
    }
  }

  const name = safeFileName(file.filename, file.id);
  const path = out ? join(out, name) : name;
  if (await lstat(path).catch(() => undefined)) {
    throw new UsageError(`'${path}' is already there. Pass --out with another path.`);
  }
  return { path };
}

export async function save(
  bytes: ReadableStream<Uint8Array>,
  destination: Destination,
): Promise<void> {
  const temporary = join(dirname(destination.path), `.${basename(destination.path)}.${randomUUID()}.part`);
  try {
    await pipeline(
      Readable.fromWeb(bytes as unknown as NodeReadableStream<Uint8Array>),
      createWriteStream(temporary, { flags: 'wx' }),
    );
    await rename(temporary, destination.path);
  } catch (error) {
    await rm(temporary, { force: true });
    throw error;
  }
}
