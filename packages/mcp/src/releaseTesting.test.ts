/**
 * The branches of testing a cut release over MCP (plan 043 T1) beside the acceptance tests, which
 * hold the paths through.
 */
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  attachment,
  issue,
  issueType,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseSummary,
  stack,
  testVerdict,
  testVerdictSummary,
  userRef,
  projectWorkflow,
} from '../../client/src/test/fixtures.js';
import { Picture } from './result.js';
import { TOOLS } from './tools.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester' });
const FILE_ID = '0b7c5d9e-4f1a-4c2b-9d3e-8a6f2c1b4e70';
const PNG = [0x89, 0x50, 0x4e, 0x47];

const CONTENTS = releaseContents({
  status: 'CUT',
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, testState: 'IN_TEST', startedAt: '2026-12-21T10:00:00Z' })],
  issues: [
    releaseIssue({
      key: 'ACME-1',
      areaId: CHECKOUT,
      testState: 'FAILED',
      verdict: testVerdictSummary({ result: 'FAIL', note: 'x'.repeat(600), recordedBy: MILO, fileCount: 2 }),
      tasks: [{ key: 'ACME-2', title: 'Store it', type: issueType({ id: 'it-3', name: 'Task', level: 'TASK' }), mustTest: true }],
    }),
    releaseIssue({ key: 'ACME-3', verdict: testVerdictSummary({ result: 'CLEARED', checked: null }) }),
  ],
});

function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /stacks': { status: 200, body: [stack()] },
    'GET /releases': { status: 200, body: [releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })] },
    'GET /releases/rl-1/contents': { status: 200, body: CONTENTS },
    ...extra,
  }));
}

const tool = (name: string) => TOOLS.find((candidate) => candidate.name === name)!;

async function run(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  return withApi(stub, () => tool(name).run({ ...session, callId: 'mcp-7' }, input));
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');

interface Contents {
  testing: unknown;
  passedKeys: string[];
  failedKeys: string[];
  audiences: { areas: { testState: string | null; startedAt: string | null; issues: Record<string, unknown>[] }[] }[];
}

const read = { stack: 'Backend', version: '2.4', contents: true };

describe('tcms_read_release contents', () => {
  it('cuts a long note and says so, and serves a cleared verdict as none', async () => {
    const answer = await run(routes(), 'tcms_read_release', read) as Contents;

    const areas = answer.audiences[0]!.areas;
    expect(areas[0]).toMatchObject({ testState: 'IN_TEST', startedAt: '2026-12-21T10:00:00Z' });
    expect(areas[0]!.issues[0]).toMatchObject({
      testState: 'FAILED',
      verdict: { result: 'FAIL', recordedBy: 'Milo Tester', fileCount: 2, note: 'x'.repeat(500), noteTruncated: true },
      tasks: [{ key: 'ACME-2', mustTest: true }],
    });
    // No row in `releaseAreas` for the issue with no area: no state to give.
    expect(areas[1]).toMatchObject({ testState: null, startedAt: null });
    expect(areas[1]!.issues[0]).toMatchObject({ key: 'ACME-3', verdict: null });
  });

  it('keeps the key lists of the whole release on a later page', async () => {
    const answer = await run(routes(), 'tcms_read_release', { ...read, size: 1, page: 1 }) as Contents;

    expect(answer.failedKeys).toEqual(['ACME-1']);
    expect(answer.passedKeys).toEqual([]);
  });
});

describe('tcms_write_release set-area', () => {
  it('does nothing for started false alone', async () => {
    const stub = routes();

    await expect(run(stub, 'tcms_write_release', {
      action: 'set-area', stack: 'Backend', release: '2.4', area: null, part: 1, started: false,
    })).rejects.toThrow(/'started': true/);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('tcms_write_issue mustTest', () => {
  it('is sent on create', async () => {
    const stub = routes({
      'GET /workflow': { status: 200, body: projectWorkflow() },
      'POST /issues': { status: 201, body: issue({ mustTest: true }) },
    });

    await run(stub, 'tcms_write_issue', { action: 'create', typeName: 'Story', title: 'Pay', mustTest: true });

    expect(JSON.parse(writes(stub)[0]?.body ?? 'null')).toMatchObject({ mustTest: true });
  });
});

describe('a verdict\'s files', () => {
  it('are named on the issue\'s verdicts and in the brief, and are readable by that id', async () => {
    const file = attachment({ id: FILE_ID, sizeBytes: PNG.length });
    const failed = testVerdict({ result: 'FAIL', note: 'Signed out.', attachments: [file], recordedBy: MILO });
    const stub = routes({
      'GET /issues/ACME-124': { status: 200, body: issue({ verdicts: [failed] }) },
      'GET /issues/ACME-124/agent-context': {
        status: 200, body: agentTaskContext({ issue: issue({ verdicts: [failed] }) }),
      },
      [`GET /attachments/${FILE_ID}/content`]: { status: 200, bytes: new Uint8Array(PNG) },
    });
    const row = { stack: 'Backend', version: '2.4', recordedBy: 'Milo Tester', attachments: [{ id: FILE_ID }] };

    expect(await run(stub, 'tcms_read_issue', { issue: 'ACME-124' })).toMatchObject({ verdicts: [row] });
    expect(await run(stub, 'tcms_read_issue', { issue: 'ACME-124', context: true }))
      .toMatchObject({ failedVerdict: null, issue: { verdicts: [row] } });
    expect(await run(stub, 'tcms_issue_file_read', { issue: 'ACME-124', file: FILE_ID })).toBeInstanceOf(Picture);
  });

  it('are not found under an id no list on the issue names', async () => {
    const stub = routes({ 'GET /issues/ACME-124': { status: 200, body: issue({ verdicts: [testVerdict()] }) } });

    await expect(run(stub, 'tcms_issue_file_read', { issue: 'ACME-124', file: FILE_ID }))
      .rejects.toMatchObject({ status: 404 });
  });
});
