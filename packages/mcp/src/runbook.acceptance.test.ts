/**
 * Acceptance tests for runbooks and runbook runs over MCP — AC20 and AC7's upload paths of
 * `docs/specs/2026-12-20-runbooks-and-runs-design.md` (and `## API surface`, "Consumers"), rows
 * TP-074 to TP-078 of `docs/test-plans/045-runbooks-and-runs.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals. A tool names a release by its id, and an area by its name.
 * An answer is matched by what it holds, not by how it is wrapped.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  carriedCheck,
  dimension,
  release,
  releaseArea,
  releaseContents,
  releaseRef,
  releaseSummary,
  runbook,
  runbookNotes,
  runbookRun,
  runbookTest,
  runIssue,
  runResult,
  runSummary,
  stack,
  uploadLink,
  userRef,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { PROJECT, agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const RELEASE = 'c4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const RUN = 'd4500000-0000-4000-8000-000000000001';
const EARLIER_RUN = 'd4500000-0000-4000-8000-000000000002';
const TEST = 'd4500000-0000-4000-8000-000000000011';
const DRAFT = 'd4500000-0000-4000-8000-000000000021';
const NOTES_REVISION = 'd4500000-0000-4000-8000-000000000031';
const TEST_REVISION = 'd4500000-0000-4000-8000-000000000032';
const LINK = 'https://tcms.acme.test/api/v1/upload-links/secret';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const NORA = userRef({ id: 'b1000000-0000-4000-8000-000000000003', displayName: 'Nora Tester', email: 'nora@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';
const FINISHED_AT = '2026-12-22T15:30:00Z';

const CUT = { id: RELEASE, version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA } as const;

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
  }),
];

/** Backend with `2.4` cut, Payments in two parts, and `2.5` open. */
function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-2', version: '2.5' }), releaseSummary(CUT)],
    },
    [`GET /releases/${RELEASE}`]: { status: 200, body: release(CUT) },
    [`GET /releases/${RELEASE}/contents`]: {
      status: 200,
      body: releaseContents({
        releaseId: RELEASE,
        status: 'CUT',
        cutAt: CUT_AT,
        cutBy: MARA,
        areas: [{ id: PAYMENTS, name: 'Payments' }],
        releaseAreas: [releaseArea({ areaId: PAYMENTS, part: 2 })],
      }),
    },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    ...extra,
  }));
}

/**
 * Calls one tool through the server. `localFiles` is the stdio transport, which reads paths on this
 * machine; `false` is `--http`, which cannot.
 */
async function call(stub: Api, name: string, input: Record<string, unknown>, localFiles = true) {
  const session = await sessionWith(stub, undefined, localFiles);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  const content = result.content as { type: string; text?: string }[];
  return { failed: result.isError === true, text: content[0]?.text ?? '' };
}

/** A call that succeeds, and its answer as JSON. */
async function answered(stub: Api, name: string, input: Record<string, unknown>, localFiles = true): Promise<unknown> {
  const result = await call(stub, name, input, localFiles);
  expect(result.failed, result.text).toBe(false);
  return JSON.parse(result.text);
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

/** The query of the one request with `method` whose path ends with `suffix`. */
function queryOf(stub: Api, suffix: string, method = 'GET'): URLSearchParams {
  const found = stub.sent.filter((request) => request.method === method && request.path.endsWith(suffix));
  expect(found.map((request) => request.path), `one ${method} of ${suffix}`).toHaveLength(1);
  return new URLSearchParams(found[0]?.search);
}

/** The JSON body of the last write to a path ending `suffix`, and the method it was sent with. */
function sent(stub: Api, suffix: string): { method: string; body: unknown } {
  const request = stub.write(suffix);
  return { method: request.method, body: JSON.parse(request.body ?? 'null') as unknown };
}

/** Every value of a tool's answer, however deep. */
function valuesOf(value: unknown): unknown[] {
  const below = value !== null && typeof value === 'object' ? Object.values(value).flatMap(valuesOf) : [];
  return [value, ...below];
}

describe('AC20 TP-074: tcms_read_runbook view runbook', () => {
  it('returns the area\'s notes and tests, writing nothing', async () => {
    const stub = routes({
      'GET /runbook': {
        status: 200,
        body: runbook({
          areaId: PAYMENTS,
          areaName: 'Payments',
          notes: runbookNotes({ revisionId: NOTES_REVISION, body: 'Pay with the sandbox card 4242.' }),
          tests: [
            runbookTest({
              id: TEST,
              key: 'T1',
              revisionId: TEST_REVISION,
              title: 'Refund list shows today',
              body: 'Refund an order, then open Refunds. Expect the refund at the top.',
              carries: [carriedCheck({ issueKey: 'ACME-103' })],
            }),
          ],
        }),
      },
    });

    const answer = await answered(stub, 'tcms_read_runbook', { view: 'runbook', area: 'Payments' });

    for (const held of [
      'Pay with the sandbox card 4242.',
      'Refund list shows today',
      'Refund an order, then open Refunds. Expect the refund at the top.',
      // What a save and a result name: the ids and the revisions read.
      TEST,
      TEST_REVISION,
      NOTES_REVISION,
      'T1',
      'ACME-103',
    ]) {
      expect(valuesOf(answer)).toContain(held);
    }
    expect(queryOf(stub, `/projects/${PROJECT.id}/runbook`).get('areaId')).toBe(PAYMENTS);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC20 TP-075: tcms_read_runbook view runs and view run', () => {
  it('returns a part\'s runs, and one run with its results and issues', async () => {
    const list = routes({
      [`GET /releases/${RELEASE}/runbook-runs`]: {
        status: 200,
        body: [
          runSummary({
            id: RUN,
            number: 2,
            areaId: PAYMENTS,
            part: 2,
            status: 'FINISHED',
            startedBy: NORA,
            build: '2.4.0+318',
            finishedAt: FINISHED_AT,
          }),
          runSummary({ id: EARLIER_RUN, number: 1, areaId: PAYMENTS, part: 2, status: 'ABANDONED', build: '2.4.0+297' }),
        ],
      },
    });

    const runs = await answered(list, 'tcms_read_runbook', { view: 'runs', release: RELEASE, area: 'Payments', part: 2 });

    for (const held of [RUN, EARLIER_RUN, '2.4.0+318', '2.4.0+297', 'FINISHED', 'ABANDONED']) {
      expect(valuesOf(runs)).toContain(held);
    }
    const query = queryOf(list, `/releases/${RELEASE}/runbook-runs`);
    expect(query.get('areaId')).toBe(PAYMENTS);
    expect(query.get('part')).toBe('2');
    expect(writes(list)).toHaveLength(0);

    const one = routes({
      [`GET /releases/${RELEASE}/runbook-runs/${RUN}`]: {
        status: 200,
        body: runbookRun({
          id: RUN,
          releaseId: RELEASE,
          areaId: PAYMENTS,
          part: 2,
          status: 'FINISHED',
          finishedAt: FINISHED_AT,
          results: [runResult({ testId: TEST, outcome: 'FAILED', observed: 'The export is empty.' })],
          issues: [runIssue({ key: 'ACME-103', result: 'FAIL', waiting: 'FAILED', recorded: false })],
        }),
      },
    });

    const read = await answered(one, 'tcms_read_runbook', { view: 'run', release: RELEASE, runId: RUN });

    for (const held of ['The export is empty.', 'ACME-103', 'FAIL', TEST]) {
      expect(valuesOf(read)).toContain(held);
    }
    expect(writes(one)).toHaveLength(0);
  });
});

describe('AC20 TP-076: tcms_write_runbook save-notes and save-test', () => {
  it('sends the notes, a changed test and a new test, each as the call gave it', async () => {
    const stub = routes({
      'PUT /runbook/notes': {
        status: 200,
        body: runbookNotes({ body: 'Refunds settle after one minute.', byAssistant: true }),
      },
      [`PUT /runbook-tests/${TEST}`]: { status: 200, body: runbookTest({ id: TEST, everyRun: true }) },
      'POST /runbook/tests': {
        status: 201,
        body: runbookTest({ id: 'd4500000-0000-4000-8000-000000000012', key: 'T2' }),
      },
    });

    await answered(stub, 'tcms_write_runbook', {
      action: 'save-notes',
      area: 'Payments',
      body: 'Refunds settle after one minute.',
      replaces: NOTES_REVISION,
    });

    const changed = {
      title: 'Refund list shows today',
      body: 'Refund an order, then open Refunds. Expect the refund at the top.',
      carries: [{ issueKey: 'ACME-103', checkId: 'df393ac7efff68c1' }],
      caseKeys: [],
      everyRun: true,
      retired: false,
      replaces: TEST_REVISION,
    };
    await answered(stub, 'tcms_write_runbook', { action: 'save-test', area: 'Payments', testId: TEST, ...changed });

    const added = {
      title: 'Export the payout list',
      body: 'Open Payouts and export. Expect one row per payout.',
      carries: [{ issueKey: 'ACME-104' }],
    };
    await answered(stub, 'tcms_write_runbook', { action: 'save-test', area: 'Payments', ...added });

    expect(writes(stub)).toHaveLength(3);
    expect(sent(stub, '/runbook/notes')).toEqual({
      method: 'PUT',
      body: { body: 'Refunds settle after one minute.', replaces: NOTES_REVISION },
    });
    expect(queryOf(stub, '/runbook/notes', 'PUT').get('areaId')).toBe(PAYMENTS);
    expect(sent(stub, `/runbook-tests/${TEST}`)).toEqual({ method: 'PUT', body: changed });
    expect(sent(stub, '/runbook/tests')).toEqual({ method: 'POST', body: added });
    expect(queryOf(stub, '/runbook/tests', 'POST').get('areaId')).toBe(PAYMENTS);
  });
});

describe('AC20 TP-077: tcms_write_runbook_run start, result and finish', () => {
  it('sends the three bodies of a run, in order', async () => {
    const stub = routes({
      [`POST /releases/${RELEASE}/runbook-runs`]: {
        status: 201,
        body: runbookRun({ id: RUN, releaseId: RELEASE, areaId: PAYMENTS, part: 2, startedBy: NORA }),
      },
      [`GET /releases/${RELEASE}/runbook-runs/${RUN}`]: {
        status: 200,
        body: runbookRun({ id: RUN, releaseId: RELEASE, areaId: PAYMENTS, part: 2 }),
      },
      [`PUT /releases/${RELEASE}/runbook-runs/${RUN}/results/${TEST}`]: {
        status: 200,
        body: runResult({ testId: TEST, checked: 'API_ONLY', observed: 'The list answers the refund.' }),
      },
      [`POST /releases/${RELEASE}/runbook-runs/${RUN}/finish`]: {
        status: 200,
        body: runbookRun({
          id: RUN,
          releaseId: RELEASE,
          areaId: PAYMENTS,
          part: 2,
          status: 'FINISHED',
          finishedAt: FINISHED_AT,
          issues: [runIssue({ key: 'ACME-103', checked: 'API_ONLY' })],
        }),
      },
    });

    const started = await answered(stub, 'tcms_write_runbook_run', {
      action: 'start',
      release: RELEASE,
      area: 'Payments',
      part: 2,
      build: '2.4.0+318',
      environment: 'staging',
      assistant: 'Claude Code',
    });
    // The next two calls name the run by it.
    expect(valuesOf(started)).toContain(RUN);

    await answered(stub, 'tcms_write_runbook_run', {
      action: 'result',
      release: RELEASE,
      runId: RUN,
      testId: TEST,
      outcome: 'PASSED',
      checked: 'API_ONLY',
      observed: 'The list answers the refund.',
      draftIds: [DRAFT],
    });

    const finish = {
      issues: [{ key: 'ACME-104', result: 'PASS', note: 'CI run 512 on main passed.' }],
      assumptions: [{ issueKey: 'ACME-103', question: 'How many rows a page?', assumed: 'Twenty five rows.' }],
      deviations: [{ what: 'Refunded through the API.', why: 'The refund button was missing.' }],
      leftBehind: 'One refunded order in the sandbox shop.',
    };
    const finished = await answered(stub, 'tcms_write_runbook_run', {
      action: 'finish',
      release: RELEASE,
      runId: RUN,
      ...finish,
    });
    expect(valuesOf(finished)).toContain('ACME-103');

    expect(writes(stub).map((request) => `${request.method} ${request.path}`)).toEqual([
      `POST /api/v1/releases/${RELEASE}/runbook-runs`,
      `PUT /api/v1/releases/${RELEASE}/runbook-runs/${RUN}/results/${TEST}`,
      `POST /api/v1/releases/${RELEASE}/runbook-runs/${RUN}/finish`,
    ]);
    expect(sent(stub, `/releases/${RELEASE}/runbook-runs`).body).toEqual({
      areaId: PAYMENTS,
      part: 2,
      build: '2.4.0+318',
      environment: 'staging',
      assistant: 'Claude Code',
    });
    expect(sent(stub, `/results/${TEST}`).body).toEqual({
      outcome: 'PASSED',
      checked: 'API_ONLY',
      observed: 'The list answers the refund.',
      draftIds: [DRAFT],
    });
    expect(sent(stub, `/runbook-runs/${RUN}/finish`).body).toEqual(finish);
  });
});

describe('AC7 TP-078: tcms_write_runbook_run upload-link over --http', () => {
  it('answers a project upload link and the curl line that sends the file', async () => {
    const stub = routes({
      'POST /upload-links': { status: 201, body: uploadLink({ url: LINK, expiresAt: '2026-12-22T15:45:00Z' }) },
    });

    const answer = await answered(
      stub, 'tcms_write_runbook_run', { action: 'upload-link', filename: 'csv.png' }, false,
    );

    expect(writes(stub).map((request) => `${request.method} ${request.path}`))
      .toEqual([`POST /api/v1/projects/${PROJECT.id}/upload-links`]);
    expect(valuesOf(answer)).toContain(LINK);
    const curl = valuesOf(answer).find((value) => typeof value === 'string' && value.startsWith('curl '));
    expect(curl, JSON.stringify(answer)).toBeDefined();
    for (const part of ['-X PUT', '--data-binary @', 'X-Filename: csv.png', 'Content-Type: image/png', LINK]) {
      expect(curl).toContain(part);
    }
  });
});
