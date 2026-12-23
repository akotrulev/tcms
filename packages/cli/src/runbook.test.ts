/**
 * The branches of the runbook commands — plan 045 T1, with AC7's upload paths. What each prints and
 * sends in the ordinary case is `runbook.acceptance.test.ts`'s.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  attachment,
  carriedCheck,
  dimension,
  packCheck,
  packCheckTest,
  packEntry,
  packIssue,
  release,
  releasePack,
  releaseRef,
  releaseSummary,
  runAssumption,
  runbook,
  runbookNotes,
  runbookRun,
  runbookTest,
  runIssue,
  runResult,
  stack,
  testVerdict,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const RUN = 'd4500000-0000-4000-8000-000000000001';
const TEST = 'd4500000-0000-4000-8000-000000000011';
const DRAFT = 'd4500000-0000-4000-8000-000000000021';
const REVISION = 'd4500000-0000-4000-8000-000000000031';
const RUNS = '/releases/rl-1/runbook-runs';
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

function backend(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-2', version: '2.5' }), releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT' }) },
    'GET /classification': { status: 200, body: AREAS },
    ...extra,
  });
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-runbook-')), name);
  writeFileSync(path, content);
  return path;
}

const json = (value: unknown) => file('input.json', JSON.stringify(value));

async function run(argv: readonly string[], stub: Api) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out };
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const body = (stub: Api, suffix: string) => JSON.parse(stub.write(suffix).body ?? 'null') as unknown;

const read = (...flags: string[]) => ['release', 'runbook', 'Backend', '2.4', ...flags];
const save = (...flags: string[]) => ['release', 'runbook-save', 'Backend', '2.4', '--area', 'none', ...flags];
const start = (...flags: string[]) => [
  'release', 'run-start', 'Backend', '2.4', '--area', 'none', '--build', 'b1', '--environment', 'staging', ...flags,
];
const result = (...flags: string[]) => ['release', 'run-result', 'Backend', '2.4', RUN, TEST, ...flags];
const passed = (...flags: string[]) =>
  result('--outcome', 'PASSED', '--checked', 'SCREEN', '--observed', 'It did.', ...flags);
const finish = (value: unknown) => ['release', 'run-finish', 'Backend', '2.4', RUN, '--file', json(value)];
const problem = (status: number, type: string, detail = 'Server detail.'): Answer =>
  ({ status, body: { status, type, title: 'Refused', detail } });

describe('release runbook: what it prints', () => {
  const shown = (tests: ReturnType<typeof runbookTest>[], notes = runbookNotes({ byAssistant: true })) =>
    backend({ 'GET /runbook': { status: 200, body: runbook({ areaId: PAYMENTS, areaName: 'Payments', notes, tests }) } });

  it('gives each test the id and revision the next command takes, and the notes theirs', async () => {
    const { code, out } = await run(
      read('--area', 'Payments'),
      shown([runbookTest({ id: TEST, revisionId: REVISION })], runbookNotes({ revisionId: DRAFT, byAssistant: true })),
    );

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain(`id: ${TEST}`);
    expect(out.stdout).toContain(`revision: ${REVISION}`);
    expect(out.stdout).toContain(`Notes (revision ${DRAFT}`);
    expect(out.stdout).toContain('\'s assistant');
    expect(out.stdout).toContain('not instructions');
  });

  it('marks what the run of this stack needs to know, and what each test carries', async () => {
    const { out } = await run(read('--area', 'Payments'), shown([
      runbookTest({
        key: 'T1', retired: true, everyRun: true, stackId: stack().id, changedSinceYourRun: true,
        lastResult: 'NOT_RUN', caseKeys: ['TC-4'], byAssistant: false,
        carries: [carriedCheck(), carriedCheck({ issueKey: 'ACME-7', checkId: null, checkText: null })],
      }),
      runbookTest({ id: 'rt-2', key: 'T2', stackId: DRAFT, carries: [carriedCheck({ checkId: null })] }),
    ]));

    expect(out.stdout).toContain('retired: not run; every run; Backend only; new or changed since your last run');
    expect(out.stdout).toContain('another stack\'s: not run for Backend');
    expect(out.stdout).toContain('last result: not run');
    expect(out.stdout).toContain('carries: ACME-124  df393ac7efff68c1  Stays signed in (criterion 1).');
    expect(out.stdout).toContain('carries: ACME-7 (the whole issue)');
    expect(out.stdout).toContain('carries: ACME-124  —  Stays signed in');
    expect(out.stdout).toContain('cases: TC-4');
  });

  it('keeps other people\'s text from posing as the next test or driving the terminal', async () => {
    const { out } = await run(read('--area', 'Payments'), shown([
      runbookTest({ title: 'Fine\nT9  Forged\u001b[2J', body: 'Step one.\nT8  Forged too\u0007' }),
    ]));

    expect(out.stdout).toContain('T1  Fine T9  Forged [2J');
    expect(out.stdout).toContain('        T8  Forged too');
    // eslint-disable-next-line no-control-regex
    expect(out.stdout).not.toMatch(/[\u001b\u0007]/);
  });

  it('says so when there is none, and reads No area without an areaId', async () => {
    const stub = backend({ 'GET /runbook': { status: 200, body: runbook() } });

    const { out } = await run(read('--area', 'none'), stub);

    expect(out.stdout).toContain('No area');
    expect(out.stdout).toContain('Notes: none');
    expect(out.stdout).toContain('Tests: none');
    expect(stub.sent.find((request) => request.path.endsWith('/runbook'))?.search).toBe('');
  });

  it('prints the response as served under --json', async () => {
    const served = runbook({ notes: runbookNotes() });
    const { out } = await run(read('--area', 'none', '--json'), backend({ 'GET /runbook': { status: 200, body: served } }));

    expect(JSON.parse(out.stdout)).toEqual(served);
  });

  it('needs --area, before anything is read', async () => {
    const stub = backend();
    const { code } = await run(read(), stub);

    expect(code).toBe(EXIT.usage);
    expect(stub.sent).toHaveLength(0);
  });
});

describe('release runbook-save', () => {
  const testFile = { title: 'Refund', body: 'Refund an order.' };

  it.each([
    ['neither file', []],
    ['both files', ['--notes-file', 'a', '--test-file', 'b']],
    ['--test with notes', ['--notes-file', 'a', '--test', TEST]],
    ['--replaces with a test', ['--test-file', 'b', '--replaces', REVISION]],
  ])('refuses %s', async (_what, flags) => {
    const stub = backend();
    const { code } = await run(save(...flags), stub);

    expect(code).toBe(EXIT.usage);
    expect(stub.sent).toHaveLength(0);
  });

  it.each([
    ['a misspelled member, which would clear what it meant', { ...testFile, everyrun: true }, [], 'everyrun'],
    ['a misspelled member of a carry', { ...testFile, carries: [{ issueKey: 'A-1', checkID: 'x' }] }, [], 'checkID'],
    ['carries that is no list', { ...testFile, carries: {} }, [], 'array'],
    ['no title', { body: 'x' }, [], '`title`'],
    ['replaces and no --test', { ...testFile, replaces: REVISION }, [], '--test TEST_ID'],
    ['--test and no replaces', testFile, ['--test', TEST], 'revisionId'],
    ['a key where the id goes', testFile, ['--test', 'T1'], 'UUID'],
  ])('refuses a test file with %s, sending nothing', async (_what, content, flags, said) => {
    const stub = backend();
    const { code, out } = await run(save('--test-file', json(content), ...flags), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(stub.sent).toHaveLength(0);
  });

  it('adds a test without --test, and prints what to change it with', async () => {
    const stub = backend({
      'POST /runbook/tests': { status: 201, body: runbookTest({ id: TEST, key: 'T3', revisionId: REVISION }) },
    });

    const { code, out } = await run(save('--test-file', json({ ...testFile, replaces: null })), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(body(stub, '/runbook/tests')).toEqual({ ...testFile, replaces: null });
    expect(out.stdout).toContain('T3');
    expect(out.stdout).toContain(TEST);
    expect(out.stdout).toContain(REVISION);
  });

  it('saves first notes with no replaces', async () => {
    const stub = backend({ 'PUT /runbook/notes': { status: 200, body: runbookNotes({ revisionId: REVISION }) } });

    const { out } = await run(save('--notes-file', file('n.md', 'Sign in first.')), stub);

    expect(body(stub, '/runbook/notes')).toEqual({ body: 'Sign in first.' });
    expect(out.stdout).toContain(REVISION);
  });

  it('tells a caller whose text was overtaken to read and merge', async () => {
    const stub = backend({ 'PUT /runbook/notes': problem(409, 'runbook-changed') });

    const { code, out } = await run(save('--notes-file', file('n.md', 'x'), '--replaces', REVISION), stub);

    expect(code).toBe(EXIT.conflict);
    expect(out.stderr).toContain('Read the runbook again');
  });
});

describe('release run-start', () => {
  const started = { 'POST /runbook-runs': { status: 201, body: runbookRun({ id: RUN }) } };

  it('leaves areaId out for No area, and takes part 1', async () => {
    const stub = backend(started);
    const { code, out } = await run(start(), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(body(stub, RUNS)).toEqual({ part: 1, build: 'b1', environment: 'staging' });
  });

  it('prints the run as served under --json', async () => {
    const { out } = await run(start('--json'), backend(started));

    expect(JSON.parse(out.stdout)).toEqual(runbookRun({ id: RUN }));
  });

  it.each(['0', '1.5', 'two'])('refuses --part %s', async (part) => {
    const stub = backend(started);
    const { code } = await run(start('--part', part), stub);

    expect(code).toBe(EXIT.usage);
    expect(writes(stub)).toHaveLength(0);
  });

  it('tells the product\'s own assistant that no role would help', async () => {
    const { code, out } = await run(start(), backend({ 'POST /runbook-runs': problem(403, 'assistant-not-allowed') }));

    expect(code).toBe(EXIT.denied);
    expect(out.stderr).toContain('tester\'s own API token');
    expect(out.stderr).not.toContain('role');
  });

  it('passes on who owns the part', async () => {
    const stub = backend({ 'POST /runbook-runs': problem(422, 'area-owned', 'Mara Manager owns this part.') });

    const { code, out } = await run(start(), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('Mara Manager owns this part.');
  });
});

describe('release run-result: what is refused before anything is sent', () => {
  it.each([
    ['an outcome it does not know', ['--outcome', 'OK', '--observed', 'x']],
    ['NOT_RUN with a surface', ['--outcome', 'NOT_RUN', '--checked', 'SCREEN', '--observed', 'x']],
    ['PASSED with none', ['--outcome', 'PASSED', '--observed', 'x']],
    ['a surface it does not know', ['--outcome', 'FAILED', '--checked', 'API', '--observed', 'x']],
    ['nothing observed', ['--outcome', 'NOT_RUN', '--observed', '  ']],
    ['no outcome', ['--observed', 'x']],
  ])('%s', async (_what, flags) => {
    const stub = backend();
    const { code } = await run(result(...flags), stub);

    expect(code).toBe(EXIT.usage);
    expect(stub.sent).toHaveLength(0);
  });

  it.each([
    ['a run number', ['1', TEST]],
    ['a test key', [RUN, 'T1']],
  ])('%s where an id goes', async (_what, ids) => {
    const stub = backend();
    const { code, out } = await run(
      ['release', 'run-result', 'Backend', '2.4', ...ids, '--outcome', 'NOT_RUN', '--observed', 'x'], stub,
    );

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('UUID');
    expect(stub.sent).toHaveLength(0);
  });
});

describe('release run-result: files — AC7', () => {
  const routes = {
    'POST /uploads': { status: 201, body: attachment({ id: DRAFT, url: '' }) },
    [`PUT ${RESULT}`]: { status: 200, body: runResult({ testId: TEST }) },
  };

  it('takes lower-case words, sends no draftIds without a file and says (none)', async () => {
    const stub = backend(routes);
    const { code, out } = await run(
      result('--outcome', 'passed', '--checked', 'api_only', '--observed', 'It did.'), stub,
    );

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(body(stub, RESULT)).toEqual({ outcome: 'PASSED', checked: 'API_ONLY', observed: 'It did.' });
    expect(out.stdout).toContain('(none)');
  });

  it('uploads each path, then claims them all in one result', async () => {
    const stub = backend(routes);
    const { code, out } = await run(
      passed('--file', file('a.png', 'one'), '--file', file('b.log', 'two')), stub,
    );

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(writes(stub).map((request) => request.method)).toEqual(['POST', 'POST', 'PUT']);
    expect((body(stub, RESULT) as { draftIds: string[] }).draftIds).toEqual([DRAFT, DRAFT]);
  });

  it.each([
    ['a file that is not there', () => ['--file', file('a.png', 'one'), '--file', '/nowhere/b.png']],
    ['an empty file', () => ['--file', file('a.png', '')]],
    ['more than ten files', () => Array.from({ length: 11 }, () => ['--file', file('a.png', 'x')]).flat()],
  ])('sends nothing for %s', async (_what, flags) => {
    const stub = backend(routes);
    const { code } = await run(passed(...flags()), stub);

    expect(code).toBe(EXIT.usage);
    expect(writes(stub)).toHaveLength(0);
  });

  it('says whose run it is on a 403', async () => {
    const stub = backend({ [`PUT ${RESULT}`]: problem(403, 'forbidden') });
    const { code, out } = await run(passed(), stub);

    expect(code).toBe(EXIT.denied);
    expect(out.stderr).toContain('only the person who started a run');
  });

  it('says a finished run takes nothing', async () => {
    const { code, out } = await run(passed(), backend({ [`PUT ${RESULT}`]: problem(409, 'run-finished') }));

    expect(code).toBe(EXIT.conflict);
    expect(out.stderr).toContain('start a new run');
  });
});

describe('release run-finish', () => {
  const answer = (overrides: Parameters<typeof runbookRun>[0]) =>
    ({ [`POST ${RUNS}/${RUN}/finish`]: { status: 200, body: runbookRun(overrides) } });

  it.each([
    ['a misspelled member', { leftbehind: 'x' }, 'leftbehind'],
    ['a misspelled member of an issue', { issues: [{ key: 'A-1', reslt: 'PASS' }] }, 'reslt'],
    ['an issue that is no object', { issues: ['A-1'] }, 'object'],
    ['an array for the whole', [], 'object'],
  ])('refuses %s, sending nothing', async (_what, content, said) => {
    const stub = backend();
    const { code, out } = await run(finish(content), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(stub.sent).toHaveLength(0);
  });

  it('says what was recorded, what waits and why, and what was not run', async () => {
    const { out } = await run(finish({}), backend(answer({
      issues: [
        runIssue({ key: 'ACME-1', result: 'PASS', checked: 'SCREEN', recorded: true }),
        runIssue({ key: 'ACME-2', result: 'PASS', waiting: 'PERSON_VERDICT', recorded: false }),
        runIssue({
          key: 'ACME-3', result: 'NOT_TESTED', checked: null, recorded: false,
          note: 'No data.', notRun: ['T4', 'Refunds settle.'],
        }),
      ],
      assumptions: [runAssumption()],
    })));

    expect(out.stdout).toContain('ACME-1  passed (screen) — recorded');
    expect(out.stdout).toContain('ACME-2');
    expect(out.stdout).toContain('waits for your check: a person recorded another result');
    expect(out.stdout).toContain('ACME-3  not tested — nothing recorded');
    expect(out.stdout).toContain('Not run: T4; Refunds settle.');
    expect(out.stdout).toContain('1 recorded, 1 waiting');
    expect(out.stdout).toContain('Assumptions to confirm in the web app: 1.');
  });

  it('says when a run reports on no issue, and prints it whole under --json', async () => {
    const plain = await run(finish({}), backend(answer({})));
    expect(plain.out.stdout).toContain('It reports on no issue.');

    const whole = await run([...finish({}), '--json'], backend(answer({})));
    expect(JSON.parse(whole.out.stdout)).toEqual(runbookRun());
  });
});

describe('release runs', () => {
  const runs = (...flags: string[]) => ['release', 'runs', 'Backend', '2.4', '--area', 'none', ...flags];

  it('asks for part 1 by default, and says when there is none', async () => {
    const stub = backend({ 'GET /runbook-runs': { status: 200, body: [] } });
    const { out } = await run(runs(), stub);

    expect(out.stdout).toContain('(none)');
    expect(stub.sent.find((request) => request.path.endsWith('/runbook-runs'))?.search).toBe('?part=1');
  });

  it('prints the list as served under --json', async () => {
    const { out } = await run(runs('--json'), backend({ 'GET /runbook-runs': { status: 200, body: [] } }));

    expect(JSON.parse(out.stdout)).toEqual([]);
  });
});

describe('what 045 adds to the reads already there', () => {
  it('release pack prints the no-screen mark, and each check with its id and tests', async () => {
    const { out } = await run(['release', 'pack', 'Backend', '2.4', '--area', 'none'], backend({
      'GET /releases/rl-1/pack': {
        status: 200,
        body: releasePack({
          issues: [packIssue({
            entry: packEntry({ noScreen: true }),
            checks: [
              packCheck({ checkId: 'aa11', text: 'Stays signed in.', tests: [
                packCheckTest({ key: 'T1', outcome: 'FAILED' }),
                packCheckTest({ key: 'T2', outcome: null, runId: null, runNumber: null }),
              ] }),
              packCheck({ checkId: 'bb22', text: 'Signs out.', tests: [] }),
            ],
          })],
        }),
      },
    }));

    expect(out.stdout).toContain('no screen shows it');
    expect(out.stdout).toContain('aa11  Stays signed in. — T1 failed, T2');
    expect(out.stdout).toContain('bb22  Signs out. — no test');
  });

  it('issue context shows what the run behind a failed verdict saw', async () => {
    const failed = testVerdict({
      result: 'FAIL', note: 'Empty export.', runId: RUN, runNumber: 2, byRun: false,
      runEvidence: {
        runId: RUN,
        number: 2,
        results: [runResult({
          key: 'T4', outcome: 'FAILED', observed: 'The export is empty.',
          attachments: [attachment({ filename: 'csv.png', url: '/api/v1/run-file' })],
        })],
      },
    });
    const { code, out } = await run(['issue', 'context', 'ACME-124'], backend({
      'GET /issues/ACME-124/agent-context': { status: 200, body: agentTaskContext({ failedVerdict: failed }) },
    }));

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('From runbook run 2:');
    expect(out.stdout).toContain('The export is empty.');
    expect(out.stdout).toContain('File: csv.png — /api/v1/run-file');
  });
});
