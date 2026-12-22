/**
 * Issue needs over MCP — the branches plan 042 T1 wrote, beside the acceptance tests
 * (`issueNeeds.acceptance.test.ts`), which hold the criteria.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { ElicitRequestSchema } from '@modelcontextprotocol/sdk/types.js';
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  issue,
  needLink,
  releaseContents,
  releaseIssue,
  releaseSummary,
  stack,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const API_END = needLink({ key: 'ACME-125', stack: { id: 'a5000000-0000-4000-8000-000000000001', name: 'Backend' } });
const ROW = {
  key: 'ACME-125',
  title: 'Remember the session on the server',
  stack: 'Backend',
  status: API_END.status.name,
  stage: 'OPEN',
  version: '2.4',
  mergeWaiting: null,
  behind: false,
  failed: false,
};

/** A host that can ask, whose person answers `confirm`. */
async function connect(stub: Api, confirm = true): Promise<Client> {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: { elicitation: {} } });
  client.setRequestHandler(ElicitRequestSchema, () => ({ action: 'accept' as const, content: { confirm } }));
  await Promise.all([
    buildServer(session).connect(serverSide as Parameters<ReturnType<typeof buildServer>['connect']>[0]),
    client.connect(clientSide as Parameters<typeof client.connect>[0]),
  ]);
  return client;
}

async function call(routes: Record<string, Answer>, name: string, input: Record<string, unknown>, confirm = true) {
  const stub = api(agentRoutes(routes));
  const client = await connect(stub, confirm);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  return {
    failed: result.isError === true,
    text: JSON.stringify(result.content),
    data: (result.structuredContent as { data?: Record<string, unknown> } | undefined)?.data,
    writes: stub.sent.filter((request) => request.method !== 'GET'),
  };
}

describe('tcms_write_issue need and unneed', () => {
  it('says "removed" when the person says no, and sends nothing', async () => {
    const answer = await call({}, 'tcms_write_issue', { action: 'unneed', issue: 'ACME-124', needs: 'ACME-125' }, false);

    expect(answer.failed).toBe(false);
    expect(answer.text).toContain('nothing was removed');
    expect(answer.writes).toHaveLength(0);
  });

  it.each([
    ['need', { issue: 'ACME-124' }, "'needs' is required"],
    ['need', { issue: 'ACME-124', needs: '..' }, 'takes an issue key'],
    ['unneed', { issue: 'ACME-124', needs: '..' }, 'takes an issue key'],
    ['need', { issue: 'ACME', needs: 'ACME-125' }, 'takes an issue key'],
  ])('refuses %s with %o before any request', async (action, input, said) => {
    const answer = await call({}, 'tcms_write_issue', { action, ...input });

    expect(answer.failed, answer.text).toBe(true);
    expect(answer.text).toContain(said);
    expect(answer.writes).toHaveLength(0);
  });

  it('passes the server\'s refusal of a pair through', async () => {
    const answer = await call({
      'PUT /issues/ACME-124/needs/ACME-125': {
        status: 422,
        body: { type: 'need-same-stack', title: 'Refused', status: 422, detail: 'Both issues are Backend.' },
      },
    }, 'tcms_write_issue', { action: 'need', issue: 'ACME-124', needs: 'ACME-125' });

    expect(answer.failed).toBe(true);
    expect(answer.text).toContain('Both issues are Backend.');
  });
});

describe('where needs are read', () => {
  it('names the other end without ids, and a stack that was cleared as null', async () => {
    const answer = await call({
      'GET /issues/ACME-124': {
        status: 200,
        body: issue({ needs: [API_END], neededBy: [needLink({ key: 'ACME-130', stack: null })] }),
      },
    }, 'tcms_read_issue', { issue: 'ACME-124' });

    expect(answer.data?.['needs']).toEqual([ROW]);
    expect(answer.data?.['neededBy']).toMatchObject([{ key: 'ACME-130', stack: null }]);
  });

  it('gives the task brief the same rows', async () => {
    const answer = await call({
      'GET /issues/ACME-124/agent-context': {
        status: 200,
        body: agentTaskContext({ issue: issue({ needs: [API_END] }), needs: [API_END] }),
      },
    }, 'tcms_read_issue', { issue: 'ACME-124', context: true });

    expect(answer.data).toMatchObject({ needs: [ROW], issue: { needs: [ROW] } });
  });

  it('shows what a release\'s issues and their tasks need', async () => {
    const contents = releaseContents({
      status: 'CUT',
      issues: [releaseIssue({
        needs: [API_END],
        tasks: [{ key: 'ACME-126', title: 'Wire it', type: releaseIssue().type, needs: [API_END] }],
      })],
    });
    const released = releaseSummary({ status: 'CUT' });

    const answer = await call({
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [released] },
      [`GET /releases/${released.id}/contents`]: { status: 200, body: contents },
    }, 'tcms_read_release', { stack: stack().name, version: released.version, contents: true });

    expect(answer.failed, answer.text).toBe(false);
    expect(answer.data).toMatchObject({
      audiences: [{ areas: [{ issues: [{ needs: [ROW], tasks: [{ key: 'ACME-126', needs: [ROW] }] }] }] }],
    });
  });
});
