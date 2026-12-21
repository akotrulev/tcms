/**
 * Who is asking, and the custody bridge for an outside assistant (spec `## Data flow`).
 */
import type { Principal } from '@akotrulev/core';
import type { CustodyIdentityBridge } from '@akotrulev/oauth';

import type { TcmsApi } from './api.js';

export const PROJECT_HEADER = 'x-tcms-project';

/**
 * The routes on which a signed-in person is `<userId>:<projectId>`. Consent and the grants list are
 * not among them: a grant belongs to the person, and a custody proof must name the same principal.
 */
const PROJECT_ROUTES = /^\/api\/(chat(\/key-test)?|tools(\/preferences)?)$/;

/**
 * The web session's bearer. An API token (`tcms_`) and the in-app credential (`at+assist`) are not
 * sessions; the API decides what a bearer may do, and this keeps them off the session's routes.
 */
export function sessionBearer(request: Request): string | null {
  const bearer = /^Bearer\s+(\S+)$/i.exec(request.headers.get('authorization') ?? '')?.[1];
  if (!bearer || bearer.startsWith('tcms_')) return null;
  return jwtType(bearer) === 'at+assist' ? null : bearer;
}

function jwtType(token: string): unknown {
  try {
    const header = JSON.parse(Buffer.from(token.split('.')[0] ?? '', 'base64url').toString('utf8')) as { typ?: unknown };
    return header.typ;
  } catch {
    return undefined;
  }
}

export const projectOf = (principalId: string): string | undefined => principalId.split(':')[1];

export function createIdentity(api: TcmsApi): CustodyIdentityBridge {
  const seen = new WeakMap<Request, Promise<Principal | null>>();

  async function who(request: Request): Promise<Principal | null> {
    const bearer = sessionBearer(request);
    if (!bearer) return null;
    const me = await api.me(bearer);
    if (!me) return null;
    const project = PROJECT_ROUTES.test(new URL(request.url).pathname) ? request.headers.get(PROJECT_HEADER) : null;
    return { kind: 'user', id: project ? `${me.id}:${project}` : me.id };
  }

  return {
    shape: 'custody',
    identify: (request) => {
      let answer = seen.get(request);
      if (!answer) seen.set(request, (answer = who(request)));
      return answer;
    },
    // Only an assistant token answers `current` with 200: a session, a CI credential and the in-app
    // credential are refused there, so none of them can ever be held for an outside assistant (AC23).
    prove: async (proof) => {
      if (typeof proof !== 'string' || proof === '') return 'rejected';
      if (!(await api.currentAssistant(proof))) return 'rejected';
      const me = await api.me(proof);
      return me ? { principalId: me.id } : 'rejected';
    },
    // An assistant token cannot be renewed: when the API refuses it, the connection is over.
    refresh: () => Promise.resolve('rejected'),
    revoke: async (token) => {
      await api.revokeCurrentAssistant(String(token));
    },
  };
}
