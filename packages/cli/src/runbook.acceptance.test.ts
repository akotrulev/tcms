/**
 * Acceptance tests for runbooks and runbook runs on the command line — AC20, AC7's upload paths and
 * AC12's sheet mark, of `docs/specs/2026-12-20-runbooks-and-runs-design.md` (and `## API surface`,
 * "Consumers"), rows TP-067 to TP-073 of `docs/test-plans/045-runbooks-and-runs.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals. No
 * label of a printed list is fixed here, only what it holds.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  carriedCheck,
  dimension,
  packEntry,
  packIssue,
  release,
  releaseArea,
  releaseContents,
  releaseReadiness,
  releaseRef,
  releaseSummary,
  runAssumption,
  runbook,
  runbookNotes,
  runbookRun,
  runbookTest,
  runIssue,
  runResult,
  runSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const RUN = 'd4500000-0000-4000-8000-000000000001';
const EARLIER_RUN = 'd4500000-0000-4000-8000-000000000002';
const TEST = 'd4500000-0000-4000-8000-000000000011';
const DRAFT = 'd4500000-0000-4000-8000-000000000021';
const NOTES_REVISION = 'd4500000-0000-4000-8000-000000000031';
const TEST_REVISION = 'd4500000-0000-4000-8000-000000000032';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const NORA = userRef({ id: 'b1000000-0000-4000-8000-000000000003', displayName: 'Nora Tester', email: 'nora@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';
const FINISHED_AT = '2026-12-22T15:30:00Z';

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
function cutRelease(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-2', version: '2.5' }),
        releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      ],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }) },
    'GET /releases/rl-1/readiness': { status: 200, body: releaseReadiness({ status: 'CUT' }) },
    'GET /releases/rl-1/contents': {
      status: 200,
      body: releaseContents({
        status: 'CUT',
        cutAt: CUT_AT,
        cutBy: MARA,
        areas: [{ id: PAYMENTS, name: 'Payments' }],
        releaseAreas: [releaseArea({ areaId: PAYMENTS, part: 2 })],
      }),
    },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    ...extra,
  });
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

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-runbook-')), name);
  writeFileSync(path, content);
  return path;
}

async function run(stub: Api, argv: readonly string[]) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  expect(code, out.stderr).toBe(EXIT.ok);
  return out;
}

describe('AC20 TP-067: release runbook reads a runbook', () => {
  it('reads the area named by --area and prints its notes and tests, writing nothing', async () => {
    const stub = cutRelease({
      'GET /runbook': {
        status: 200,
        body: runbook({
          areaId: PAYMENTS,
          areaName: 'Payments',
          notes: runbookNotes({ body: 'Pay with the sandbox card 4242.' }),
          tests: [
            runbookTest({
              id: TEST,
              key: 'T1',
              title: 'Refund list shows today',
              body: 'Refund an order, then open Refunds. Expect the refund at the top.',
              carries: [carriedCheck({ issueKey: 'ACME-103' })],
            }),
            runbookTest({
              id: 'd4500000-0000-4000-8000-000000000012',
              key: 'T2',
              title: 'Export the payout list',
              body: 'Open Payouts and export. Expect one row per payout.',
              everyRun: true,
              carries: [],
            }),
          ],
        }),
      },
    });

    const out = await run(stub, ['release', 'runbook', 'Backend', '2.4', '--area', 'Payments']);

    expect(queryOf(stub, `/projects/${PROJECT.id}/runbook`).get('areaId')).toBe(PAYMENTS);
    for (const printed of [
      'Pay with the sandbox card 4242.',
      'T1',
      'Refund list shows today',
      'Refund an order, then open Refunds. Expect the refund at the top.',
      'T2',
      'Export the payout list',
      'Open Payouts and export. Expect one row per payout.',
    ]) {
      expect(out.stdout).toContain(printed);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC20 TP-068: release runbook-save saves notes and a test', () => {
  it('sends the notes with --replaces, and the test of --test-file over the test named by --test', async () => {
    const notes = 'Pay with the sandbox card 4242.\nRefunds settle after one minute.';
    const test = {
      title: 'Refund list shows today',
      body: 'Refund an order, then open Refunds. Expect the refund at the top.',
      carries: [{ issueKey: 'ACME-103', checkId: 'df393ac7efff68c1' }],
      caseKeys: [],
      everyRun: true,
      retired: false,
      replaces: TEST_REVISION,
    };
    const stub = cutRelease({
      'PUT /runbook/notes': { status: 200, body: runbookNotes({ body: notes, byAssistant: true }) },
      [`PUT /runbook-tests/${TEST}`]: {
        status: 200,
        body: runbookTest({ id: TEST, title: test.title, body: test.body, everyRun: true }),
      },
    });

    await run(stub, [
      'release', 'runbook-save', 'Backend', '2.4', '--area', 'Payments',
      '--notes-file', file('notes.md', notes),
      '--replaces', NOTES_REVISION,
    ]);
    await run(stub, [
      'release', 'runbook-save', 'Backend', '2.4', '--area', 'Payments',
      '--test', TEST,
      '--test-file', file('test.json', JSON.stringify(test)),
    ]);

    expect(writes(stub)).toHaveLength(2);
    expect(sent(stub, '/runbook/notes')).toEqual({
      method: 'PUT',
      body: { body: notes, replaces: NOTES_REVISION },
    });
    expect(queryOf(stub, '/runbook/notes', 'PUT').get('areaId')).toBe(PAYMENTS);
    expect(sent(stub, `/runbook-tests/${TEST}`)).toEqual({ method: 'PUT', body: test });
  });
});

describe('AC20 TP-069: release run-start sends the start body', () => {
  it('sends the part, the build, the environment and the assistant, and prints the run\'s id', async () => {
    const stub = cutRelease({
      'POST /releases/rl-1/runbook-runs': {
        status: 201,
        body: runbookRun({
          id: RUN,
          releaseId: 'rl-1',
          areaId: PAYMENTS,
          part: 2,
          build: '2.4.0+318',
          environment: 'staging',
          assistant: 'Claude Code',
          startedBy: NORA,
        }),
      },
    });

    const out = await run(stub, [
      'release', 'run-start', 'Backend', '2.4', '--area', 'Payments', '--part', '2',
      '--build', '2.4.0+318', '--environment', 'staging', '--assistant', 'Claude Code',
    ]);

    expect(writes(stub)).toHaveLength(1);
    expect(sent(stub, '/releases/rl-1/runbook-runs')).toEqual({
      method: 'POST',
      body: {
        areaId: PAYMENTS,
        part: 2,
        build: '2.4.0+318',
        environment: 'staging',
        assistant: 'Claude Code',
      },
    });
    // The next command names the run by it.
    expect(out.stdout).toContain(RUN);
  });
});

describe('AC7 AC20 TP-070: release run-result uploads a file by path', () => {
  it('uploads the --file as a draft and sends the result with that draft', async () => {
    const stub = cutRelease({
      'POST /uploads': {
        status: 201,
        body: attachment({ id: DRAFT, filename: 'csv.png', url: '' }),
      },
      [`GET /releases/rl-1/runbook-runs/${RUN}`]: {
        status: 200,
        body: runbookRun({ id: RUN, releaseId: 'rl-1', areaId: PAYMENTS, part: 2 }),
      },
      [`PUT /releases/rl-1/runbook-runs/${RUN}/results/${TEST}`]: {
        status: 200,
        body: runResult({
          testId: TEST,
          outcome: 'FAILED',
          observed: 'The export is empty.',
          attachments: [attachment({
            id: DRAFT,
            filename: 'csv.png',
            url: `/api/v1/releases/rl-1/runbook-runs/${RUN}/attachments/${DRAFT}/content`,
          })],
        }),
      },
    });

    await run(stub, [
      'release', 'run-result', 'Backend', '2.4', RUN, TEST,
      '--outcome', 'FAILED', '--checked', 'SCREEN', '--observed', 'The export is empty.',
      '--file', file('csv.png', 'picture bytes'),
    ]);

    // The draft exists before the result claims it.
    expect(writes(stub).map((request) => `${request.method} ${request.path}`)).toEqual([
      `POST /api/v1/projects/${PROJECT.id}/uploads`,
      `PUT /api/v1/releases/rl-1/runbook-runs/${RUN}/results/${TEST}`,
    ]);
    const upload = stub.write('/uploads').body;
    expect(upload).toContain('filename="csv.png"');
    expect(upload).toContain('Content-Type: image/png');
    expect(upload).toContain('picture bytes');
    expect(sent(stub, `/results/${TEST}`).body).toEqual({
      outcome: 'FAILED',
      checked: 'SCREEN',
      observed: 'The export is empty.',
      draftIds: [DRAFT],
    });
  });
});

describe('AC20 TP-071: release run-finish sends the finish body', () => {
  it('sends the issues, assumptions, deviations and what was left behind of --file', async () => {
    const finish = {
      issues: [
        { key: 'ACME-104', result: 'PASS', note: 'CI run 512 on main passed.' },
        { key: 'ACME-105', result: 'NOT_TESTED', note: 'No payout data on staging.' },
      ],
      assumptions: [
        {
          issueKey: 'ACME-103',
          question: 'How many rows a page?',
          assumed: 'Twenty five rows.',
          answer: 'Twenty five is right.',
        },
        { question: 'Which shop is the sandbox?', assumed: 'The one named Acme Test.' },
      ],
      deviations: [{ what: 'Refunded through the API.', why: 'The refund button was missing.' }],
      leftBehind: 'Two refunded orders in the sandbox shop.',
    };
    const stub = cutRelease({
      [`GET /releases/rl-1/runbook-runs/${RUN}`]: {
        status: 200,
        body: runbookRun({ id: RUN, releaseId: 'rl-1', areaId: PAYMENTS, part: 2 }),
      },
      [`POST /releases/rl-1/runbook-runs/${RUN}/finish`]: {
        status: 200,
        body: runbookRun({
          id: RUN,
          releaseId: 'rl-1',
          areaId: PAYMENTS,
          part: 2,
          status: 'FINISHED',
          finishedAt: FINISHED_AT,
          issues: [
            runIssue({ key: 'ACME-103', result: 'FAIL', waiting: 'FAILED', recorded: false }),
            runIssue({ key: 'ACME-104', result: 'PASS', checked: 'EVIDENCE', note: 'CI run 512 on main passed.' }),
            runIssue({ key: 'ACME-105', result: 'NOT_TESTED', checked: null, note: 'No payout data on staging.' }),
          ],
          assumptions: [runAssumption()],
          deviations: finish.deviations,
          leftBehind: finish.leftBehind,
        }),
      },
    });

    const out = await run(stub, [
      'release', 'run-finish', 'Backend', '2.4', RUN,
      '--file', file('finish.json', JSON.stringify(finish)),
    ]);

    expect(writes(stub)).toHaveLength(1);
    expect(sent(stub, `/runbook-runs/${RUN}/finish`)).toEqual({ method: 'POST', body: finish });
    // The answer says what was recorded and what waits, issue by issue.
    for (const key of ['ACME-103', 'ACME-104', 'ACME-105']) expect(out.stdout).toContain(key);
  });
});

describe('AC20 TP-072: release runs lists a part\'s runs', () => {
  it('reads the part\'s runs and prints each with its id, status, build, environment and starter', async () => {
    const stub = cutRelease({
      'GET /releases/rl-1/runbook-runs': {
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
            environment: 'staging',
            finishedAt: FINISHED_AT,
          }),
          runSummary({
            id: EARLIER_RUN,
            number: 1,
            areaId: PAYMENTS,
            part: 2,
            status: 'ABANDONED',
            startedBy: MARA,
            build: '2.4.0+297',
            environment: 'uat',
          }),
        ],
      },
    });

    const out = await run(stub, ['release', 'runs', 'Backend', '2.4', '--area', 'Payments', '--part', '2']);

    const query = queryOf(stub, '/releases/rl-1/runbook-runs');
    expect(query.get('areaId')).toBe(PAYMENTS);
    expect(query.get('part')).toBe('2');
    for (const printed of [RUN, '2.4.0+318', 'staging', 'Nora Tester', EARLIER_RUN, '2.4.0+297', 'uat', 'Mara Manager']) {
      expect(out.stdout).toContain(printed);
    }
    expect(out.stdout).toMatch(/finished/i);
    expect(out.stdout).toMatch(/abandoned/i);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC20 AC12 TP-073: release pack-save --no-screen', () => {
  it('sends noScreen with the entry', async () => {
    const body = '**Was**\nRefunds were retried by hand.\n\n**Now**\nThe job retries them.';
    const stub = cutRelease({
      'PUT /releases/rl-1/issues/ACME-104/sheet': {
        status: 200,
        body: packIssue({ key: 'ACME-104', entry: packEntry({ body, noScreen: true }) }),
      },
    });

    await run(stub, [
      'release', 'pack-save', 'Backend', '2.4', 'ACME-104',
      '--body-file', file('entry.md', body),
      '--no-screen',
    ]);

    expect(writes(stub)).toHaveLength(1);
    expect(sent(stub, '/releases/rl-1/issues/ACME-104/sheet')).toEqual({
      method: 'PUT',
      body: { body, questions: [], evidenceOnly: false, noScreen: true },
    });
  });
});
