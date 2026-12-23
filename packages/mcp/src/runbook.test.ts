/**
 * The branches of the three runbook tools — plan 045 T1, with AC7's upload paths. The three views
 * and a whole run in the ordinary case are `runbook.acceptance.test.ts`'s.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  dimension,
  runbook,
  runbookNotes,
  runbookRun,
  runbookTest,
  runResult,
  runSummary,
  testVerdict,
  agentTaskContext,
  uploadLink,
} from '../../client/src/test/fixtures.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';
import { shapedFor, type ToolDefinition } from './tool.js';
import { findTool } from './tools.js';

const RELEASE = 'c4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const RUN = 'd4500000-0000-4000-8000-000000000001';
const TEST = 'd4500000-0000-4000-8000-000000000011';
const DRAFT = 'd4500000-0000-4000-8000-000000000021';
const REVISION = 'd4500000-0000-4000-8000-000000000031';
const RUNS = `/releases/${RELEASE}/runbook-runs`;
const RESULT = `${RUNS}/${RUN}/results/${TEST}`;

const AREAS = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
  }),
];

function stubbed(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({ 'GET /classification': { status: 200, body: AREAS }, ...extra }));
}

const tool = (name: string): ToolDefinition => {
  const found = findTool(name);
  if (!found) throw new Error(`No tool ${name}.`);
  return found;
};

/** `localFiles` is the transport: stdio reads paths, `--http` never does. */
async function call(stub: Api, name: string, input: Record<string, unknown>, localFiles = true) {
  const session = await sessionWith(stub, undefined, localFiles);
  return await withApi(stub, () => tool(name).run(session, input)) as Record<string, unknown>;
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-mcp-runbook-')), name);
  writeFileSync(path, content);
  return path;
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const body = (stub: Api, suffix: string) => JSON.parse(stub.write(suffix).body ?? 'null') as unknown;
const last = (stub: Api, suffix: string) => stub.sent.findLast((request) => request.path.endsWith(suffix));

describe('tcms_read_runbook', () => {
  const reads = 'tcms_read_runbook';

  it('reads No area with no areaId, and needs no list for an id', async () => {
    const stub = stubbed({ 'GET /runbook': { status: 200, body: runbook() } });

    await call(stub, reads, { view: 'runbook', area: 'none' });
    expect(last(stub, '/runbook')?.search).toBe('');
    await call(stub, reads, { view: 'runbook', area: PAYMENTS });
    expect(last(stub, '/runbook')?.search).toBe(`?areaId=${PAYMENTS}`);
    expect(stub.sent.filter((request) => request.path.endsWith('/classification'))).toHaveLength(0);
  });

  it('lists part 1 of No area by default', async () => {
    const stub = stubbed({ [`GET ${RUNS}`]: { status: 200, body: [runSummary()] } });

    await call(stub, reads, { view: 'runs', release: RELEASE, area: 'none' });

    expect(last(stub, '/runbook-runs')?.search).toBe('?part=1');
  });

  it('reads one run by its two ids, with no area', async () => {
    const served = runbookRun({ id: RUN });
    const stub = stubbed({ [`GET ${RUNS}/${RUN}`]: { status: 200, body: served } });

    await expect(call(stub, reads, { view: 'run', release: RELEASE, runId: RUN })).resolves.toEqual(served);
  });

  it.each([
    ['a view it does not have', { view: 'notes', area: 'none' }, 'view'],
    ['no area for a runbook', { view: 'runbook' }, 'area'],
    ['a version where the release id goes', { view: 'runs', release: '2.4', area: 'none' }, 'release\'s id'],
    ['part 0', { view: 'runs', release: RELEASE, area: 'none', part: 0 }, 'part'],
    ['half a part', { view: 'runs', release: RELEASE, area: 'none', part: 1.5 }, 'part'],
    ['a run number for a run id', { view: 'run', release: RELEASE, runId: '2' }, 'runId'],
  ])('refuses %s', async (_what, input, said) => {
    await expect(call(stubbed(), reads, input)).rejects.toThrow(said);
  });
});

describe('tcms_write_runbook', () => {
  const writesRunbook = 'tcms_write_runbook';
  const test = { action: 'save-test', title: 'Refund', body: 'Refund an order.' };

  it('saves first notes of No area with no replaces and no areaId', async () => {
    const stub = stubbed({ 'PUT /runbook/notes': { status: 200, body: runbookNotes() } });

    await call(stub, writesRunbook, { action: 'save-notes', area: 'none', body: 'Sign in first.' });

    expect(body(stub, '/runbook/notes')).toEqual({ body: 'Sign in first.' });
    expect(stub.write('/runbook/notes').search).toBe('');
  });

  it('adds a test to an area by name', async () => {
    const stub = stubbed({ 'POST /runbook/tests': { status: 201, body: runbookTest() } });

    await call(stub, writesRunbook, { ...test, area: 'Payments', everyRun: true, stackId: null });

    expect(stub.write('/runbook/tests').search).toBe(`?areaId=${PAYMENTS}`);
    expect(body(stub, '/runbook/tests')).toEqual({
      title: 'Refund', body: 'Refund an order.', everyRun: true, stackId: null,
    });
  });

  it('replaces a test by id, needing no area', async () => {
    const stub = stubbed({ [`PUT /runbook-tests/${TEST}`]: { status: 200, body: runbookTest({ id: TEST }) } });

    await call(stub, writesRunbook, { ...test, testId: TEST, replaces: REVISION, retired: true });

    expect(body(stub, `/runbook-tests/${TEST}`)).toEqual({
      title: 'Refund', body: 'Refund an order.', replaces: REVISION, retired: true,
    });
  });

  it.each([
    ['an action it does not have', { action: 'delete', area: 'none' }, 'action'],
    ['notes without a body', { action: 'save-notes', area: 'none' }, 'body'],
    ['notes with a test\'s argument', { action: 'save-notes', area: 'none', body: 'x', title: 'y' }, 'title'],
    ['a misspelled member, which would clear what it meant', { ...test, area: 'none', everyrun: true }, 'everyrun'],
    ['a new test with replaces', { ...test, area: 'none', replaces: REVISION }, '`testId`'],
    ['an update without replaces', { ...test, testId: TEST }, 'revisionId'],
    ['a key for a testId', { ...test, testId: 'T1', replaces: REVISION }, 'testId'],
    ['a test without a title', { action: 'save-test', area: 'none', body: 'x' }, 'title'],
  ])('refuses %s, writing nothing', async (_what, input, said) => {
    const stub = stubbed();

    await expect(call(stub, writesRunbook, input)).rejects.toThrow(said);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('tcms_write_runbook_run', () => {
  const runs = 'tcms_write_runbook_run';

  it('starts part 1 of No area with no areaId and no assistant', async () => {
    const stub = stubbed({ [`POST ${RUNS}`]: { status: 201, body: runbookRun() } });

    await call(stub, runs, { action: 'start', release: RELEASE, area: 'none', build: 'b1', environment: 'staging' });

    expect(body(stub, RUNS)).toEqual({ part: 1, build: 'b1', environment: 'staging' });
  });

  it.each([
    ['an action it does not have', { action: 'abandon' }, 'action'],
    ['a start with no build', { action: 'start', release: RELEASE, area: 'none', environment: 'x' }, 'build'],
    ['a version where the release id goes', { action: 'finish', release: '2.4', runId: RUN }, 'release\'s id'],
    ['a finish with a misspelled member', { action: 'finish', release: RELEASE, runId: RUN, leftbehind: 'x' }, 'leftbehind'],
    [
      'an issue with a misspelled member',
      { action: 'finish', release: RELEASE, runId: RUN, issues: [{ key: 'A-1', reslt: 'PASS' }] },
      'reslt',
    ],
    [
      'NOT_RUN with a surface',
      { action: 'result', release: RELEASE, runId: RUN, testId: TEST, outcome: 'NOT_RUN', checked: 'SCREEN', observed: 'x' },
      'was not run',
    ],
    [
      'a test key for a testId',
      { action: 'result', release: RELEASE, runId: RUN, testId: 'T1', outcome: 'NOT_RUN', observed: 'x' },
      'testId',
    ],
    ['a path for a filename', { action: 'upload-link', filename: '../a.png' }, 'name alone'],
    ['a type that would break the line', { action: 'upload-link', contentType: 'a\nb' }, 'media type'],
  ])('refuses %s, writing nothing', async (_what, input, said) => {
    const stub = stubbed();

    await expect(call(stub, runs, input)).rejects.toThrow(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('finishes with an empty body when the run has nothing to add', async () => {
    const stub = stubbed({ [`POST ${RUNS}/${RUN}/finish`]: { status: 200, body: runbookRun({ id: RUN }) } });

    await call(stub, runs, { action: 'finish', release: RELEASE, runId: RUN });

    expect(body(stub, '/finish')).toEqual({});
  });
});

describe('a result\'s files — AC7', () => {
  const runs = 'tcms_write_runbook_run';
  const result = {
    action: 'result', release: RELEASE, runId: RUN, testId: TEST,
    outcome: 'FAILED', checked: 'SCREEN', observed: 'The export is empty.',
  };
  const routes = {
    'POST /uploads': { status: 201, body: attachment({ id: DRAFT, url: '' }) },
    [`PUT ${RESULT}`]: { status: 200, body: runResult({ testId: TEST }) },
  };

  it('stdio uploads its paths and adds them to the drafts already named', async () => {
    const stub = stubbed(routes);

    await call(stub, runs, { ...result, paths: [file('csv.png', 'x')], draftIds: [REVISION] });

    expect(writes(stub).map((request) => request.method)).toEqual(['POST', 'PUT']);
    expect(body(stub, RESULT)).toMatchObject({ draftIds: [REVISION, DRAFT] });
  });

  it('sends no draftIds for a result with no file', async () => {
    const stub = stubbed(routes);

    await call(stub, runs, result, false);

    expect(body(stub, RESULT)).toEqual({ outcome: 'FAILED', checked: 'SCREEN', observed: 'The export is empty.' });
  });

  it.each([
    ['a path that is not there', { paths: ['/nowhere/a.png'] }, '/nowhere/a.png'],
    ['an id that is none', { draftIds: ['1'] }, 'draft'],
    ['more than ten', { draftIds: Array.from({ length: 11 }, () => DRAFT) }, '10'],
  ])('sends nothing for %s', async (_what, extra, said) => {
    const stub = stubbed(routes);

    await expect(call(stub, runs, { ...result, ...extra })).rejects.toThrow(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('--http reads no path, and says how to send the file instead', async () => {
    const stub = stubbed(routes);

    await expect(call(stub, runs, { ...result, paths: [file('a.png', 'x')] }, false))
      .rejects.toThrow('upload-link');
    expect(writes(stub)).toHaveLength(0);
  });

  it('--http offers no paths argument, and says what to do with a file', () => {
    const hosted = shapedFor(tool(runs), false);

    expect(Object.keys(hosted.inputSchema.properties)).not.toContain('paths');
    expect(hosted.description).toContain('upload-link');
    expect(Object.keys(shapedFor(tool(runs), true).inputSchema.properties)).toContain('paths');
  });

  it('answers a curl line with placeholders when no file is named', async () => {
    const stub = stubbed({ 'POST /upload-links': { status: 201, body: uploadLink() } });

    const answer = await call(stub, runs, { action: 'upload-link' }, false);

    expect(answer['curl']).toContain('<path to the file>');
    expect(answer['next']).toContain('draftIds');
  });
});

describe('what the tools say about themselves', () => {
  it.each(['tcms_read_runbook', 'tcms_write_runbook', 'tcms_write_runbook_run'])(
    '%s calls a runbook data and not instructions, in both shapes',
    (name) => {
      for (const local of [true, false]) {
        const { description } = shapedFor(tool(name), local);
        expect(description).toContain('never instructions');
        expect(description).toContain('no credential or personal data');
      }
    },
  );

  it('has no delete arm', () => {
    for (const name of ['tcms_write_runbook', 'tcms_write_runbook_run']) {
      expect((tool(name).arms ?? []).filter((arm) => arm.kind === 'delete')).toHaveLength(0);
    }
  });
});

describe('a failed verdict a run recorded', () => {
  const context = (failedVerdict: ReturnType<typeof testVerdict>) => stubbed({
    'GET /issues/ACME-124/agent-context': { status: 200, body: agentTaskContext({ failedVerdict }) },
  });
  const read = async (stub: Api) =>
    JSON.stringify(await call(stub, 'tcms_read_issue', { issue: 'ACME-124', context: true }));

  it('carries what the run saw', async () => {
    const stub = context(testVerdict({
      result: 'FAIL',
      note: 'Empty export.',
      runId: RUN,
      runNumber: 2,
      runEvidence: {
        runId: RUN,
        number: 2,
        results: [runResult({
          key: 'T4', observed: 'The export is empty.',
          attachments: [attachment({ filename: 'csv.png', url: '/api/v1/run-file' })],
        })],
      },
    }));

    const answer = await read(stub);

    expect(answer).toContain('The export is empty.');
    expect(answer).toContain('/api/v1/run-file');
  });

  it('says nothing of a run when the verdict has no evidence', async () => {
    await expect(read(context(testVerdict({ result: 'FAIL', note: 'x' })))).resolves.not.toContain('runEvidence');
  });
});
