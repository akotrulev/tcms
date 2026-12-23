/**
 * Acceptance tests for findings on the command line — AC15, and AC3's upload path, of
 * `docs/specs/2026-12-20-findings-design.md` (`## API surface`, "Consumers"), rows TP-062 to TP-065
 * of `docs/test-plans/046-findings.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals. No
 * label of a printed finding is fixed here, only what it holds.
 *
 * A finding is named by its number in the release, as a person reads it:
 *
 *     release findings     STACK VERSION
 *     release finding      STACK VERSION N
 *     release finding-save STACK VERSION --run RUN_ID --report-file F [--file PATH]...   (records)
 *     release finding-save STACK VERSION N --report-file F [--file PATH]...              (replaces)
 *     release finding-note STACK VERSION N --body TEXT [--run RUN_ID]
 *
 * The report file is the report as the contract names its members; a replacement's also holds the
 * `rowVersion` that was read, as a runbook test file holds `replaces`.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  finding,
  findingNote,
  findingSummary,
  findingSummaryPage,
  release,
  releaseRef,
  releaseSummary,
  similarIssue,
  similarToFinding,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const FINDING = 'f4600000-0000-4000-8000-000000000001';
const SECOND_FINDING = 'f4600000-0000-4000-8000-000000000002';
const RUN = 'd4600000-0000-4000-8000-000000000001';
const LATER_RUN = 'd4600000-0000-4000-8000-000000000002';
const TEST = 'd4600000-0000-4000-8000-000000000011';
const DRAFT = 'd4600000-0000-4000-8000-000000000021';
const FILE = 'd4600000-0000-4000-8000-000000000022';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const CUT_AT = '2026-12-21T10:00:00Z';

const TITLE = 'Refund above the limit asks no second approver';

/** A whole report of a bug, as a report file holds it. */
const REPORT = {
  title: TITLE,
  kind: 'BUG',
  severity: 'HIGH',
  steps: '1. Open Refunds.\n2. Refund 600.00 EUR on PAY-881.',
  expected: 'A second approver is asked.',
  decidedBy: 'ACME-103, criterion 2',
  actual: 'The refund is sent at once.',
  account: 'tester.anna, payment PAY-881',
  foundInKey: 'ACME-103',
  testId: TEST,
};

const OPEN_FINDING = findingSummary({
  id: FINDING,
  releaseId: 'rl-1',
  number: 1,
  title: TITLE,
  severity: 'HIGH',
  foundInKey: 'ACME-103',
  runId: RUN,
});

const LOGGED_FINDING = findingSummary({
  id: SECOND_FINDING,
  releaseId: 'rl-1',
  number: 2,
  title: 'Split payment refund total is wrong',
  status: 'LOGGED',
  outcome: 'EXISTING',
  issueKey: 'ACME-124',
  missing: [],
  runId: RUN,
});

/** Finding 1 as `getFinding` serves it. */
const READ = finding({
  ...OPEN_FINDING,
  missing: [],
  steps: REPORT.steps,
  expected: REPORT.expected,
  decidedBy: REPORT.decidedBy,
  actual: REPORT.actual,
  account: REPORT.account,
  testId: TEST,
  testKey: 'T4',
  attachments: [attachment({
    id: FILE,
    filename: 'api.log',
    contentType: 'text/plain',
    url: `/api/v1/releases/rl-1/findings/${FINDING}/attachments/${FILE}/content`,
  })],
  notes: [findingNote({ body: 'The second shop does the same.' })],
  rowVersion: 37,
});

/** Backend with `2.4` cut and `2.5` open, and finding 1 of `2.4`. */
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
    'GET /findings': { status: 200, body: findingSummaryPage({ items: [OPEN_FINDING, LOGGED_FINDING], total: 2 }) },
    [`GET /releases/rl-1/findings/${FINDING}`]: { status: 200, body: READ },
    ...extra,
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function lines(stub: Api): string[] {
  return writes(stub).map((request) => `${request.method} ${request.path}`);
}

/** The JSON body of the last write to a path ending `suffix`, and the method it was sent with. */
function sent(stub: Api, suffix: string): { method: string; body: unknown } {
  const request = stub.write(suffix);
  return { method: request.method, body: JSON.parse(request.body ?? 'null') as unknown };
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-finding-')), name);
  writeFileSync(path, content);
  return path;
}

async function run(stub: Api, argv: readonly string[]) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  expect(code, out.stderr).toBe(EXIT.ok);
  return out;
}

describe('AC15 TP-062: release findings lists a release\'s findings', () => {
  it('reads the release\'s findings and prints each with its title and where it stands', async () => {
    const stub = cutRelease();

    const out = await run(stub, ['release', 'findings', 'Backend', '2.4']);

    const lists = stub.sent.filter((request) => request.path.endsWith(`/projects/${PROJECT.id}/findings`));
    expect(lists).toHaveLength(1);
    expect(new URLSearchParams(lists[0]?.search).get('releaseId')).toBe('rl-1');
    expect(out.stdout).toContain(TITLE);
    expect(out.stdout).toContain('Split payment refund total is wrong');
    // Finding 1 is still to verify; finding 2 names the issue it became.
    expect(out.stdout).toMatch(/to verify|open/i);
    expect(out.stdout).toContain('ACME-124');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-063: release finding reads one with its similar issues', () => {
  it('prints the report, its files and notes, what looks like it and the version a save names', async () => {
    const stub = cutRelease({
      [`GET /releases/rl-1/findings/${FINDING}/similar`]: {
        status: 200,
        body: similarToFinding({
          issues: [similarIssue({ key: 'ACME-131', title: 'Refund limit is not checked', reason: 'SAME_SOURCE' })],
        }),
      },
    });

    const out = await run(stub, ['release', 'finding', 'Backend', '2.4', '1']);

    for (const printed of [
      TITLE,
      'Refund 600.00 EUR on PAY-881.',
      'A second approver is asked.',
      'ACME-103, criterion 2',
      'The refund is sent at once.',
      'tester.anna, payment PAY-881',
      'api.log',
      'The second shop does the same.',
      'ACME-131',
      'Refund limit is not checked',
    ]) {
      expect(out.stdout).toContain(printed);
    }
    // A replacement names the version that was read.
    expect(out.stdout).toMatch(/\b37\b/);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 AC3 TP-064: release finding-save records and replaces a report with files', () => {
  it('uploads each --file as a draft and sends the report file with those drafts', async () => {
    const stub = cutRelease({
      'POST /uploads': { status: 201, body: attachment({ id: DRAFT, filename: 'api.log', url: '' }) },
      'POST /releases/rl-1/findings': {
        status: 201,
        body: finding({ ...READ, number: 7, rowVersion: 1 }),
      },
      [`PUT /releases/rl-1/findings/${FINDING}`]: {
        status: 200,
        body: finding({ ...READ, actual: 'The refund is sent, and no approver is told.', rowVersion: 38 }),
      },
    });

    const recorded = await run(stub, [
      'release', 'finding-save', 'Backend', '2.4',
      '--run', RUN,
      '--report-file', file('report.json', JSON.stringify(REPORT)),
      '--file', file('api.log', 'POST /refunds 200'),
    ]);

    // The draft exists before the report claims it.
    expect(lines(stub)).toEqual([
      `POST /api/v1/projects/${PROJECT.id}/uploads`,
      'POST /api/v1/releases/rl-1/findings',
    ]);
    const upload = stub.write('/uploads').body;
    expect(upload).toContain('filename="api.log"');
    expect(upload).toContain('POST /refunds 200');
    expect(sent(stub, '/releases/rl-1/findings')).toEqual({
      method: 'POST',
      body: { ...REPORT, runId: RUN, draftIds: [DRAFT] },
    });
    expect(stub.write('/releases/rl-1/findings').headers.get('idempotency-key')).toBeTruthy();
    // The next command names the finding by its number.
    expect(recorded.stdout).toMatch(/\b7\b/);

    const replacement = { ...REPORT, actual: 'The refund is sent, and no approver is told.', rowVersion: 37 };
    await run(stub, [
      'release', 'finding-save', 'Backend', '2.4', '1',
      '--report-file', file('report.json', JSON.stringify(replacement)),
      '--file', file('api.log', 'POST /refunds 200, again'),
    ]);

    expect(lines(stub).slice(2)).toEqual([
      `POST /api/v1/projects/${PROJECT.id}/uploads`,
      `PUT /api/v1/releases/rl-1/findings/${FINDING}`,
    ]);
    expect(sent(stub, `/findings/${FINDING}`)).toEqual({
      method: 'PUT',
      body: { ...replacement, draftIds: [DRAFT] },
    });
  });
});

describe('AC15 TP-065: release finding-note adds a note', () => {
  it('sends the note to the finding of that number, naming a later run when one is given', async () => {
    const stub = cutRelease({
      [`GET /releases/rl-1/findings/${SECOND_FINDING}`]: {
        status: 200,
        body: finding({ ...LOGGED_FINDING }),
      },
      [`POST /releases/rl-1/findings/${SECOND_FINDING}/notes`]: {
        status: 201,
        body: findingNote({ body: 'Seen again.', byAssistant: true }),
      },
    });

    await run(stub, [
      'release', 'finding-note', 'Backend', '2.4', '2', '--body', 'The sandbox shop does the same.',
    ]);
    expect(sent(stub, '/notes')).toEqual({
      method: 'POST',
      body: { body: 'The sandbox shop does the same.' },
    });

    await run(stub, [
      'release', 'finding-note', 'Backend', '2.4', '2', '--body', 'Seen again in the next run.', '--run', LATER_RUN,
    ]);

    expect(lines(stub)).toEqual([
      `POST /api/v1/releases/rl-1/findings/${SECOND_FINDING}/notes`,
      `POST /api/v1/releases/rl-1/findings/${SECOND_FINDING}/notes`,
    ]);
    expect(sent(stub, '/notes').body).toEqual({ body: 'Seen again in the next run.', runId: LATER_RUN });
  });
});
