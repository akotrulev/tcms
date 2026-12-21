/** An outside assistant: register, consent, token, tool call (plan 039 T2, test plan §10.9). */
import { createAesGcmSealer } from '@akotrulev/memory';
import { afterAll, beforeAll, beforeEach, describe, expect, it } from 'vitest';

import TOOLS from './tools.generated.json' with { type: 'json' };
import {
  authorize,
  connect,
  consent,
  mcp,
  mintToken,
  pendingRequest,
  pkce,
  PUBLIC,
  REDIRECT,
  register,
  startRig,
  tokenRequest,
  type Rig,
} from './test/rig.js';
import { ANA, BO, PROJECT_A, PROJECT_B } from './test/stubTcms.js';

let rig: Rig;
beforeAll(async () => {
  rig = await startRig();
});
afterAll(() => rig.close());
beforeEach(() => {
  rig.clock.advance(60_000);
  rig.api.seen.length = 0;
});

interface Grant {
  id: string;
  clientName: string;
  grantScopes: string[];
  lastUsedAt: string | null;
  status: string;
  projectId: string | null;
}

async function grantsOf(session: string, gateway = rig.gateway): Promise<Grant[]> {
  const response = await gateway.fetch(
    new Request(`${PUBLIC}/api/grants`, { headers: { authorization: `Bearer ${session}` } }),
  );
  return (await response.json()) as Grant[];
}

async function removeAll(session: string) {
  for (const grant of await grantsOf(session)) await revoke(session, grant.id);
}

const revoke = (session: string, id: string) =>
  rig.gateway.fetch(
    new Request(`${PUBLIC}/api/grants/${id}`, {
      method: 'DELETE',
      headers: { authorization: `Bearer ${session}`, origin: PUBLIC },
    }),
  );

const writes = () => rig.api.seen.filter((r) => r.method !== 'GET');
const create = { name: 'tcms_write_suite', arguments: { action: 'create', name: 'Smoke' } };

describe('connecting', () => {
  it('TP-137 AC21 registers, asks the person, exchanges a code and calls a tool with their assistant token', async () => {
    const pending = await pendingRequest(rig, 'read write', 'Claude Desktop');
    expect(pending.location.origin + pending.location.pathname).toBe(`${PUBLIC}/assistant/consent`);
    const shown = await consent(rig, `/api/authorizations/${pending.requestId}`, 'sess-ana');
    expect(await shown.json()).toMatchObject({ clientName: 'Claude Desktop', redirectHost: new URL(REDIRECT).host });

    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    expect(granted.back.searchParams.get('state')).toBe('xyz');
    rig.api.seen.length = 0;
    const called = await mcp(rig, granted.access_token, 'tools/call', create);
    expect(called.status).toBe(200);
    expect(called.result?.isError).not.toBe(true);
    const sent = rig.api.seen.find((r) => r.method === 'POST');
    expect(sent).toMatchObject({ path: `/projects/${PROJECT_A}/suites`, bearer: granted.assistantToken });
  });

  it('TP-138 AC23 gives the client neither the session nor the assistant token', async () => {
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    for (const given of [granted.access_token, granted.refresh_token]) {
      const decoded = Buffer.from(given, 'base64url').toString('utf8');
      for (const secret of ['sess-ana', granted.assistantToken]) {
        expect(given).not.toContain(secret);
        expect(secret).not.toContain(given);
        expect(decoded).not.toContain(secret);
      }
    }
  });

  it.each([
    ['a session', () => 'sess-ana'],
    ['a CI credential', () => held('ci-1', { kind: 'ci' })],
    ['the in-app credential', () => held('cred-x', { kind: 'credential' })],
    ['an expired token', () => held('tcms_expired', { kind: 'token', expiresAt: rig.clock.now() - 1 })],
    ['a revoked token', () => held('tcms_revoked', { kind: 'token', revoked: true })],
    ['somebody else’s token', () => mintToken(rig, PROJECT_B, BO)],
    ['not a string', () => ({ accessToken: 'sess-ana' })],
  ])('TP-139 AC23 refuses %s as the proof and seals nothing', async (_what, proof) => {
    await removeAll('sess-ana');
    const pending = await pendingRequest(rig);
    const answer = await consent(rig, `/api/authorizations/${pending.requestId}/approve`, 'sess-ana', {
      scopes: ['read'],
      identityProof: proof(),
    });
    expect(answer.status).toBe(403);
    expect(await grantsOf('sess-ana')).toEqual([]);
  });

  it('TP-139 AC23 does not take an assistant token or the in-app credential as the signed-in person', async () => {
    const pending = await pendingRequest(rig);
    for (const bearer of [mintToken(rig, PROJECT_A, ANA), `${Buffer.from('{"typ":"at+assist"}').toString('base64url')}.a.b`]) {
      expect((await consent(rig, `/api/authorizations/${pending.requestId}`, bearer)).status).toBe(401);
    }
  });
});

function held(bearer: string, extra: { kind: 'ci' | 'credential' | 'token'; expiresAt?: number; revoked?: boolean }) {
  rig.api.bearers.set(bearer, { userId: ANA, ...extra });
  return bearer;
}

describe('what a grant may do', () => {
  it('TP-140 AC21 a read grant reads, and is refused every write tool', async () => {
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA, scopes: ['read'] });
    const listed = (await mcp(rig, granted.access_token, 'tools/list')).result?.tools?.map((t) => t.name) ?? [];
    const writeTools = TOOLS.filter((t) => t.write).map((t) => t.name);
    expect(listed.filter((name) => writeTools.includes(name))).toEqual([]);
    expect(listed).toContain('tcms_whoami');
    rig.api.seen.length = 0;
    for (const name of writeTools) {
      rig.clock.advance(1_000);
      const answer = await mcp(rig, granted.access_token, 'tools/call', { name, arguments: {} });
      expect(answer.status === 403 || answer.result?.isError === true, name).toBe(true);
    }
    expect(writes()).toEqual([]);
    expect((await mcp(rig, granted.access_token, 'tools/call', { name: 'tcms_whoami', arguments: {} })).status).toBe(200);
  });

  it('TP-140 AC21 answers insufficient_scope, and a write grant passes the write on', async () => {
    const read = await connect(rig, { project: PROJECT_A, userId: ANA, scopes: ['read'] });
    const refused = await mcp(rig, read.access_token, 'tools/call', create);
    expect(refused.status).toBe(403);
    expect(writes()).toEqual([]);
    const write = await connect(rig, { project: PROJECT_A, userId: ANA });
    rig.api.seen.length = 0;
    await mcp(rig, write.access_token, 'tools/call', create);
    expect(writes()).toHaveLength(1);
  });

  it.each(TOOLS.filter((t) => t.deletes).map((t) => t.name))('TP-127 AC6 %s cannot delete from outside', async (name) => {
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    const { mcpTools } = await import('./test/rig.js');
    const tool = (await mcpTools()).find((candidate) => candidate.name === name)!;
    rig.api.seen.length = 0;
    for (const arm of tool.arms!.filter((a) => a.kind === 'delete')) {
      rig.clock.advance(1_000);
      const args = Object.fromEntries(
        (tool.inputSchema.required ?? []).map((field) => [field, field === 'action' ? arm.action : 'TS-1']),
      );
      const answer = await mcp(rig, granted.access_token, 'tools/call', { name, arguments: args });
      expect(answer.result?.isError, `${name} ${arm.action}`).toBe(true);
      expect(answer.text).toContain('cannot ask for confirmation');
    }
    expect(writes()).toEqual([]);
  });

  it('TP-141 AC21 AC7 works in its one project only', async () => {
    await removeAll('sess-ana');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    rig.api.seen.length = 0;
    await mcp(rig, granted.access_token, 'tools/call', create);
    const paths = rig.api.seen.map((r) => r.path).filter((p) => p.startsWith('/projects/'));
    expect(paths.every((p) => p.startsWith(`/projects/${PROJECT_A}/`))).toBe(true);
    const elsewhere = await fetch(`${rig.api.origin}/api/v1/projects/${PROJECT_B}/suites`, {
      headers: { authorization: `Bearer ${granted.assistantToken}` },
    });
    expect(elsewhere.status).toBe(404);
    expect((await grantsOf('sess-ana')).map((g) => g.projectId)).toEqual([PROJECT_A]);
  });
});

describe('redirects and refusals', () => {
  it('TP-142 AC21 refuses an unregistered redirect and script or data URIs, and needs PKCE', async () => {
    const client = (await (await register(rig)).json()) as { client_id: string };
    const { challenge } = pkce();
    const base = {
      response_type: 'code',
      client_id: client.client_id,
      redirect_uri: REDIRECT,
      code_challenge: challenge,
      code_challenge_method: 'S256',
      state: 'keep-me',
    };
    const good = await authorize(rig, base);
    expect(good.status).toBe(302);

    const other = await authorize(rig, { ...base, redirect_uri: 'https://evil.example/cb' });
    expect(other.status).toBe(400);
    expect(other.headers.get('location')).toBeNull();

    for (const bad of ['javascript:alert(1)', 'data:text/html,x']) {
      expect((await register(rig, [bad])).status, bad).toBe(400);
    }

    const noPkce = await authorize(rig, { ...base, code_challenge: '' });
    const back = new URL(noPkce.headers.get('location')!);
    expect(back.searchParams.get('error')).toBe('invalid_request');
    expect(back.searchParams.get('state')).toBe('keep-me');
  });

  it('TP-143 AC21 deny goes back with access_denied and grants nothing; an unknown request is 404', async () => {
    await removeAll('sess-ana');
    const pending = await pendingRequest(rig);
    const denied = await consent(rig, `/api/authorizations/${pending.requestId}/deny`, 'sess-ana', {});
    const back = new URL(((await denied.json()) as { redirectTo: string }).redirectTo);
    expect([back.searchParams.get('error'), back.searchParams.get('state')]).toEqual(['access_denied', 'xyz']);
    expect(await grantsOf('sess-ana')).toEqual([]);
    expect((await consent(rig, '/api/authorizations/unknown', 'sess-ana')).status).toBe(404);
    rig.clock.advance(11 * 60_000);
    const late = await pendingRequest(rig);
    rig.clock.advance(11 * 60_000);
    expect((await consent(rig, `/api/authorizations/${late.requestId}`, 'sess-ana')).status).toBe(404);
  });

  it('TP-144 AC21 AC23 lasts 90 days and no longer', async () => {
    const day = 86_400_000;
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    const unused = await connect(rig, { project: PROJECT_A, userId: ANA });
    const refresh = (refreshToken: string, clientId: string) =>
      tokenRequest(rig, { grant_type: 'refresh_token', client_id: clientId, refresh_token: refreshToken });

    rig.clock.advance(89 * day);
    const at89 = await refresh(granted.refresh_token, granted.clientId);
    expect(at89.status).toBe(200);
    const pair = (await at89.json()) as { access_token: string; refresh_token: string };
    expect((await mcp(rig, pair.access_token, 'tools/call', create)).result?.isError).not.toBe(true);

    rig.clock.advance(day);
    expect((await refresh(unused.refresh_token, unused.clientId)).status).toBe(400);
    const at90 = await refresh(pair.refresh_token, granted.clientId);
    const after = (await at90.json()) as { access_token: string };
    rig.api.seen.length = 0;
    const refused = await mcp(rig, after.access_token, 'tools/call', create);
    expect(refused.text).toContain('reauth_required');
    expect(writes()).toEqual([]);
  });
});

describe('revoking and listing', () => {
  it('TP-145 AC22 revoking the connection revokes the token and stops the next call', async () => {
    await removeAll('sess-ana');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    const [grant] = await grantsOf('sess-ana');
    rig.api.seen.length = 0;
    expect((await revoke('sess-ana', grant!.id)).status).toBe(204);
    expect(rig.api.seen).toContainEqual({ method: 'DELETE', path: '/me/assistants/current', bearer: granted.assistantToken });
    expect((await mcp(rig, granted.access_token, 'tools/call', create)).status).toBe(401);
  });

  it('TP-145 AC22 a token revoked in the app stops the next call, and the connection says so', async () => {
    await removeAll('sess-ana');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    await mcp(rig, granted.access_token, 'tools/call', create);
    rig.api.bearers.get(granted.assistantToken)!.revoked = true;
    rig.api.seen.length = 0;
    const refused = await mcp(rig, granted.access_token, 'tools/call', create);
    expect(refused.text).toContain('reauth_required');
    expect(writes()).toEqual([]);
    expect((await grantsOf('sess-ana')).map((g) => g.status)).toEqual(['reauth_required']);
  });

  it('TP-145 AC22 marks a revoked connection when it is listed before it is used', async () => {
    await removeAll('sess-ana');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    rig.api.bearers.get(granted.assistantToken)!.revoked = true;
    expect(await grantsOf('sess-ana')).toMatchObject([{ status: 'reauth_required', projectId: null }]);
  });

  it('TP-146 AC22 AC7 lists only the person’s own, with name, project, scopes and last use', async () => {
    await removeAll('sess-ana');
    await removeAll('sess-bo');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA, scopes: ['read'] });
    await connect(rig, { project: PROJECT_B, userId: BO, session: 'sess-bo' });
    await mcp(rig, granted.access_token, 'tools/call', { name: 'tcms_whoami', arguments: {} });
    const mine = await grantsOf('sess-ana');
    expect(mine).toMatchObject([{ clientName: 'Claude', grantScopes: ['read'], projectId: PROJECT_A, status: 'active' }]);
    expect(mine[0]!.lastUsedAt).not.toBeNull();
    expect((await grantsOf('sess-bo')).map((g) => g.projectId)).toEqual([PROJECT_B]);
    const [his] = await grantsOf('sess-bo');
    expect((await revoke('sess-ana', his!.id)).status).toBe(404);
    expect((await rig.gateway.fetch(new Request(`${PUBLIC}/api/grants`))).status).toBe(401);
  });

  it('TP-147 AC23 holds the assistant token sealed under the gateway’s key only', async () => {
    await removeAll('sess-ana');
    const granted = await connect(rig, { project: PROJECT_A, userId: ANA });
    const [grant] = await grantsOf('sess-ana');
    const sealed = (await rig.backend.oauth.grants.getSealedCredentials(grant!.id))!;
    expect(sealed).not.toContain(granted.assistantToken);
    expect(Buffer.from(sealed.split('.')[1]!, 'base64url').toString('latin1')).not.toContain(granted.assistantToken);
    const context = { scope: { tenantId: null, principalId: grant!.id }, kind: 'credential' as const };
    await expect(createAesGcmSealer({ key: new Uint8Array(32) }).open(sealed, context)).rejects.toThrow();
    const rekeyed = rig.again({ sealerKey: new Uint8Array(32) });
    expect((await grantsOf('sess-ana', rekeyed)).map((g) => g.projectId)).toEqual([null]);
  });
});
