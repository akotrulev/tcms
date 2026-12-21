/**
 * The 15-minute assistant credential, one per session and project, held in memory and reused until
 * a minute before it expires. Reuse is load-bearing: the gateway keeps one MCP connection per set of
 * headers, so a new credential per call would open a new MCP session per call.
 */
import { createHash } from 'node:crypto';

import type { AssistantCredential, TcmsApi } from './api.js';

const SPARE_MS = 60_000;
const MAX_HELD = 1_000;

export type Credentials = (session: string, projectId: string | undefined) => Promise<string>;

export function createCredentials(api: TcmsApi, now: () => number): Credentials {
  const held = new Map<string, Promise<AssistantCredential>>();

  return async (session, projectId) => {
    const key = `${createHash('sha256').update(session).digest('hex')}:${projectId ?? ''}`;
    const known = held.get(key);
    if (known) {
      const credential = await known;
      if (Date.parse(credential.expiresAt) - SPARE_MS > now()) return credential.token;
      if (held.get(key) === known) held.delete(key);
    }
    let opening = held.get(key);
    if (!opening) {
      opening = api.openSession(session, projectId);
      held.set(key, opening);
      opening.catch(() => held.delete(key));
      for (const oldest of held.keys()) {
        if (held.size <= MAX_HELD) break;
        held.delete(oldest);
      }
    }
    return (await opening).token;
  };
}
