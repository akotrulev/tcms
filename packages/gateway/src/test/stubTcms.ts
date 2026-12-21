/**
 * The TCMS API the gateway and the MCP server are run against: two people, two projects, sessions,
 * assistant tokens and the in-app credential, answering the way the spec's `## API surface` says.
 */
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';

export const ANA = '0198c000-0000-7000-8000-00000000000a';
export const BO = '0198c000-0000-7000-8000-00000000000b';
export const PROJECT_A = '0198c000-0000-7000-8000-0000000000a1';
export const PROJECT_B = '0198c000-0000-7000-8000-0000000000b2';
export const SECRET = 'stub-gateway-secret-000000000000000000';

const PEOPLE: Record<string, { name: string; projects: string[] }> = {
  [ANA]: { name: 'Ana Admin', projects: [PROJECT_A, PROJECT_B] },
  [BO]: { name: 'Bo Member', projects: [PROJECT_B] },
};
const PROJECTS: Record<string, { id: string; key: string; name: string }> = {
  [PROJECT_A]: { id: PROJECT_A, key: 'ACME', name: 'Acme' },
  [PROJECT_B]: { id: PROJECT_B, key: 'PAY', name: 'Payments' },
};

export interface Held {
  kind: 'session' | 'token' | 'credential' | 'ci';
  userId: string;
  projectId?: string | undefined;
  expiresAt?: number | undefined;
  revoked?: boolean;
}

export interface SeenRequest {
  method: string;
  path: string;
  bearer: string;
}

export interface StubTcms {
  origin: string;
  seen: SeenRequest[];
  bearers: Map<string, Held>;
  /** Overrides the next answer to the model list (a 404 while AI is off). */
  modelsStatus: number[];
  close(): Promise<void>;
}

export async function startStubTcms(now: () => number, permissions: () => string[]): Promise<StubTcms> {
  const bearers = new Map<string, Held>([
    ['sess-ana', { kind: 'session', userId: ANA }],
    ['sess-bo', { kind: 'session', userId: BO }],
  ]);
  const seen: SeenRequest[] = [];
  const modelsStatus: number[] = [];
  let issued = 0;

  const live = (bearer: string): Held | undefined => {
    const held = bearers.get(bearer);
    if (!held || held.revoked || (held.expiresAt !== undefined && held.expiresAt <= now())) return undefined;
    return held;
  };
  const visible = (held: Held) => (held.projectId ? [held.projectId] : (PEOPLE[held.userId]?.projects ?? []));

  const server = createServer((req, res) => {
    void (async () => {
      const path = new URL(req.url ?? '/', 'http://stub').pathname.replace(/^\/api\/v1/, '');
      const method = req.method ?? 'GET';
      const bearer = req.headers.authorization?.replace(/^Bearer /, '') ?? '';
      seen.push({ method, path, bearer });
      const chunks: Buffer[] = [];
      for await (const chunk of req) chunks.push(chunk as Buffer);
      const body = chunks.length ? (JSON.parse(Buffer.concat(chunks).toString('utf8')) as Record<string, unknown>) : {};
      const send = (status: number, value?: unknown) => {
        res.writeHead(status, { 'content-type': 'application/json' });
        res.end(value === undefined ? undefined : JSON.stringify(value));
      };

      if (path === '/assist/gateway/models') {
        if (bearer !== SECRET) return send(401);
        const forced = modelsStatus.shift();
        if (forced) return send(forced);
        return send(200, [
          { provider: 'anthropic', id: 'claude-sonnet-5-5', label: 'Claude Sonnet 5.5' },
          { provider: 'openai', id: 'gpt-6.2-sol', label: 'GPT' },
        ]);
      }
      const held = live(bearer);
      if (!held) return send(401, { title: 'Unauthorized', status: 401 });

      if (path === '/me') {
        const person = PEOPLE[held.userId];
        return send(200, { id: held.userId, displayName: person?.name, email: `${held.userId}@acme.test`, isSystemAdmin: false });
      }
      if (path === '/me/permissions') return send(200, { permissions: permissions().map((key) => ({ key, qualifier: 'ALL' })) });
      if (path === '/projects') return send(200, visible(held).map((id) => PROJECTS[id]));
      if (path === '/assist/sessions') {
        if (held.kind !== 'session') return send(403);
        const projectId = body['projectId'] as string | undefined;
        if (projectId && !visible(held).includes(projectId)) return send(404);
        const token = `assist-credential-${++issued}`;
        const expiresAt = now() + 15 * 60_000;
        bearers.set(token, { kind: 'credential', userId: held.userId, projectId, expiresAt });
        return send(200, { token, expiresAt: new Date(expiresAt).toISOString() });
      }
      if (path === '/me/assistants/current') {
        if (held.kind !== 'token') return send(403);
        if (method === 'DELETE') {
          held.revoked = true;
          return send(204);
        }
        return send(200, { tokenId: bearer, name: 'Claude · Ana · x1y2', projectId: held.projectId ?? null });
      }
      const project = /^\/projects\/([^/]+)/.exec(path)?.[1];
      if (project && !visible(held).includes(project)) return send(404, { title: 'Not found', status: 404 });
      if (method === 'GET') return send(200, []);
      return send(201, { id: '0198c000-0000-7000-8000-0000000000ff', key: 'TS-1', name: 'Smoke', lockVersion: 0 });
    })();
  });
  await new Promise<void>((resolve) => server.listen(0, '127.0.0.1', resolve));
  return {
    origin: `http://127.0.0.1:${(server.address() as AddressInfo).port}`,
    seen,
    bearers,
    modelsStatus,
    close: () => new Promise((resolve) => server.close(() => resolve())),
  };
}
