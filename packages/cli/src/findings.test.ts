/**
 * The branches of the finding commands and of what both adapters refuse for them
 * (`client/src/core/finding.ts`) — plan 046 T1. What each command prints and sends in the ordinary
 * case is `findings.acceptance.test.ts`'s.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  finding,
  findingMark,
  findingNote,
  findingSummary,
  findingSummaryPage,
  release,
  releaseRef,
  releaseSummary,
  similarToFinding,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const FINDING = 'f4600000-0000-4000-8000-000000000001';
const RUN = 'd4600000-0000-4000-8000-000000000001';
const DRAFT = 'd4600000-0000-4000-8000-000000000021';
const RECORDS = '/releases/rl-1/findings';
const ONE = `${RECORDS}/${FINDING}`;

const REPORT = { title: 'Total is wrong', kind: 'BUG' };

function backend(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-2', version: '2.5' }), releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT' }) },
    'GET /findings': {
      status: 200,
      body: findingSummaryPage({ items: [findingSummary({ id: FINDING, number: 1 })], total: 1 }),
    },
    ...extra,
  });
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-finding-')), name);
  writeFileSync(path, content);
  return path;
}

const report = (value: unknown) => file('report.json', JSON.stringify(value));

async function run(argv: readonly string[], stub: Api) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out };
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const body = (stub: Api, suffix: string) => JSON.parse(stub.write(suffix).body ?? 'null') as unknown;
const problem = (status: number, type: string, detail = 'Server detail.'): Answer =>
  ({ status, body: { status, type, title: 'Refused', detail } });

const list = (...flags: string[]) => ['release', 'findings', 'Backend', '2.4', ...flags];
const read = (number: string, ...flags: string[]) => ['release', 'finding', 'Backend', '2.4', number, ...flags];
const record = (value: unknown, ...flags: string[]) =>
  ['release', 'finding-save', 'Backend', '2.4', '--run', RUN, '--report-file', report(value), ...flags];
const replace = (value: unknown, ...flags: string[]) =>
  ['release', 'finding-save', 'Backend', '2.4', '1', '--report-file', report(value), ...flags];
const note = (...flags: string[]) => ['release', 'finding-note', 'Backend', '2.4', '1', ...flags];

describe('release findings', () => {
  it('filters by state, in any case, and pages', async () => {
    const stub = backend();

    const { code, out } = await run(list('--status', 'closed', '--page', '2', '--size', '10'), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    const query = new URLSearchParams(stub.sent.find((request) => request.path.endsWith('/findings'))?.search);
    expect(Object.fromEntries(query)).toEqual({ releaseId: 'rl-1', status: 'CLOSED', page: '2', size: '10' });
  });

  it('refuses a state there is none of, before reading anything', async () => {
    const stub = backend();

    const { code, out } = await run(list('--status', 'done'), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('open, logged or closed');
    expect(stub.sent).toHaveLength(0);
  });

  it('says how each one stands and what it still lacks', async () => {
    const { out } = await run(list(), backend({
      'GET /findings': {
        status: 200,
        body: findingSummaryPage({
          items: [
            findingSummary({ number: 1, kind: 'QUESTION', missing: ['EVIDENCE', 'DECIDED_BY'] }),
            findingSummary({ number: 2, status: 'CLOSED', closeReason: 'CANNOT_REPRODUCE', missing: [] }),
          ],
          total: 2,
        }),
      },
    }));

    expect(out.stdout).toContain('question');
    expect(out.stdout).toContain('a file or noFileReason, decidedBy');
    expect(out.stdout).toContain('closed (cannot reproduce)');
    expect(out.stdout).toContain('2 of 2 — page 1');
  });

  it('prints the page as served under --json', async () => {
    const served = findingSummaryPage();

    const { out } = await run(list('--json'), backend({ 'GET /findings': { status: 200, body: served } }));

    expect(JSON.parse(out.stdout)).toEqual(served);
  });
});

describe('release finding', () => {
  const reads = (value: ReturnType<typeof finding>, similar = similarToFinding()) => backend({
    [`GET ${ONE}`]: { status: 200, body: value },
    [`GET ${ONE}/similar`]: { status: 200, body: similar },
  });

  it('refuses what is not a finding\'s number', async () => {
    for (const given of ['0', '1.5', FINDING]) {
      const stub = backend();
      const { code, out } = await run(read(given), stub);
      expect(code, given).toBe(EXIT.usage);
      expect(out.stderr).toContain('number in the release');
      expect(stub.sent).toHaveLength(0);
    }
  });

  it('says so when the release has no such number', async () => {
    const { code, out } = await run(read('9'), backend());

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('no finding 9');
  });

  it('reads further pages for a number that is not on the first', async () => {
    const page = (number: number) => findingSummaryPage({
      items: [findingSummary({ id: FINDING, number })], page: 0, size: 1, total: 2,
    });
    const stub = backend({ [`GET ${ONE}`]: { status: 200, body: finding() } });
    const original = stub.fetch;
    let lists = 0;
    const paged: typeof globalThis.fetch = async (input, init) => {
      const url = String(input instanceof Request ? input.url : input);
      if (!url.includes('/findings?')) return original(input, init);
      lists += 1;
      return new Response(JSON.stringify(page(lists)), { headers: { 'content-type': 'application/json' } });
    };

    await mainWith(read('2'), recorder(), paged);

    expect(lists).toBe(2);
  });

  it('prints every part and decision a finding holds, without control characters', async () => {
    const who = userRef({ displayName: 'Mara Manager' });
    const { code, out } = await run(read('1'), reads(finding({
      status: 'CLOSED',
      closeReason: 'DUPLICATE',
      duplicateOf: findingMark({ number: 4 }),
      title: 'Total\u001b[2J is wrong',
      steps: '1. Open.\n2. Pay.\u0007',
      noFileReason: 'Nothing to show.',
      closeNote: 'Same as 4.',
      foundInKey: 'ACME-103',
      testKey: 'T4',
      testId: null,
      stillFails: true,
      sameAsKey: 'ACME-9',
      areaName: 'Payments',
      stackId: DRAFT,
      owner: who,
      ruledBy: who,
      ruledAt: '2026-12-22T10:00:00Z',
      closedBy: who,
      closedAt: '2026-12-22T11:00:00Z',
      byAssistant: true,
      notes: [findingNote({ body: 'Again.', runNumber: 3, byAssistant: true })],
    })));

    expect(code, out.stderr).toBe(EXIT.ok);
    for (const printed of [
      'closed (duplicate)', 'finding 4', '2. Pay.', 'Nothing to show.', 'Same as 4.', 'ACME-103', 'T4 (—)',
      'Still fails', 'ACME-9', 'Payments', 'Ruled a bug', 'Mara Manager, 2026-12-22 11:00', '(assistant)',
      'run 3', 'Files: none', 'Similar: nothing looks like it.',
    ]) {
      expect(out.stdout).toContain(printed);
    }
    expect(out.stdout).not.toContain('\u001b');
    expect(out.stdout).not.toContain('\u0007');
  });

  it('names what a logged one became, and the other findings like it', async () => {
    const { out } = await run(read('1'), reads(
      finding({
        status: 'LOGGED', issueKey: 'ACME-124', outcome: 'RETURNED', verifiedBy: userRef(),
        verifiedAt: null, testKey: 'T4', testId: DRAFT, missing: [], notes: [],
      }),
      similarToFinding({ findings: [findingSummary({ number: 6, title: 'Also the total' })] }),
    ));

    expect(out.stdout).toContain('logged as ACME-124');
    expect(out.stdout).toContain('the bug it was found in still fails');
    expect(out.stdout).toContain('Notes: none');
    expect(out.stdout).toContain('finding 6  Also the total  [to verify]');
  });

  it('prints both as served under --json', async () => {
    const served = finding();
    const similar = similarToFinding();

    const { out } = await run(read('1', '--json'), reads(served, similar));

    expect(JSON.parse(out.stdout)).toEqual({ finding: served, similar });
  });
});

describe('release finding-save: what is refused before anything is sent', () => {
  it.each([
    ['neither --run nor a number', ['release', 'finding-save', 'Backend', '2.4', '--report-file', report(REPORT)],
      'One of the two'],
    ['both --run and a number', replace({ ...REPORT, rowVersion: 1 }, '--run', RUN), 'One of the two'],
    ['a key with a replacement', replace({ ...REPORT, rowVersion: 1 }, '--idempotency-key', 'k'), 'goes with --run'],
    ['a run number for --run',
      ['release', 'finding-save', 'Backend', '2.4', '--run', '2', '--report-file', report(REPORT)], '--run is an id'],
    ['no report file', ['release', 'finding-save', 'Backend', '2.4', '--run', RUN], '--report-file is required'],
    ['a report that is a list', record([REPORT]), 'a finding report'],
    ['a member a report does not have', record({ ...REPORT, repro: 'x' }), 'no member \'repro\''],
    ['the run inside the file', record({ ...REPORT, runId: RUN }), 'no member \'runId\''],
    ['no title', record({ kind: 'BUG' }), '`title`'],
    ['a blank kind', record({ title: 'x', kind: ' ' }), '`kind`'],
    ['a rowVersion on a new one', record({ ...REPORT, rowVersion: 1 }), 'no member \'rowVersion\''],
    ['a replacement with no rowVersion', replace(REPORT), '`rowVersion`'],
    ['rowVersion 0', replace({ ...REPORT, rowVersion: 0 }), '`rowVersion`'],
    ['draftIds that is no list', record({ ...REPORT, draftIds: DRAFT }), 'array of draft ids'],
    ['a draft id that is no id', record({ ...REPORT, draftIds: ['one'] }), 'A draft id is an id'],
  ])('refuses %s', async (_what, argv, said) => {
    const stub = backend();

    const { code, out } = await run(argv, stub);

    expect(code, out.stderr).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('refuses a twenty-first file, counting the drafts already named', async () => {
    const stub = backend();
    const drafts = Array.from({ length: 20 }, () => DRAFT);

    const { code, out } = await run(record({ ...REPORT, draftIds: drafts }, '--file', file('a.log', 'x')), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('at most 20 files');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('release finding-save: what it sends and says', () => {
  const created = (status = 201) => backend({ [`POST ${RECORDS}`]: { status, body: finding({ number: 3 }) } });

  it('sends no draftIds for a report with no file', async () => {
    const stub = created();

    const { code, out } = await run(record({ ...REPORT, draftIds: [] }, '--idempotency-key', 'ci-7'), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(body(stub, RECORDS)).toEqual({ ...REPORT, draftIds: [], runId: RUN });
    expect(stub.write(RECORDS).headers.get('idempotency-key')).toBe('ci-7');
    expect(out.stdout).toContain('Recorded:');
    expect(out.stdout).toContain('finding 3');
  });

  it('adds the new drafts after the ones the file names', async () => {
    const stub = backend({
      'POST /uploads': { status: 201, body: attachment({ id: FINDING, url: '' }) },
      [`POST ${RECORDS}`]: { status: 201, body: finding({ attachments: [attachment()], missing: [] }) },
    });

    const { out } = await run(record({ ...REPORT, draftIds: [DRAFT] }, '--file', file('a.log', 'x')), stub);

    expect(body(stub, RECORDS)).toEqual({ ...REPORT, draftIds: [DRAFT, FINDING], runId: RUN });
    expect(out.stdout).toContain('nothing');
  });

  it('says a replay made nothing', async () => {
    const { out } = await run(record(REPORT, '--idempotency-key', 'ci-7'), created(200));

    expect(out.stdout).toContain('Replayed:');
  });

  it.each([
    ['a new one', () => record(REPORT, '--json'), `POST ${RECORDS}`],
    ['a replacement', () => replace({ ...REPORT, rowVersion: 1 }, '--json'), `PUT ${ONE}`],
  ])('prints %s as served under --json', async (_what, argv, route) => {
    const served = finding();

    const { out } = await run(argv(), backend({ [route]: { status: 200, body: served } }));

    expect(JSON.parse(out.stdout)).toEqual(served);
  });

  it.each([
    [409, 'finding-changed', EXIT.conflict, 'new `rowVersion`'],
    [403, 'person-required', EXIT.denied, 'signed-in person'],
    [403, 'assistant-not-allowed', EXIT.denied, 'tester\'s own API token'],
    [403, 'forbidden', EXIT.denied, 'on a run its own person started'],
    [422, 'finding-not-open', EXIT.usage, 'Server detail.'],
  ])('says what a %s %s refusal means', async (status, type, exit, said) => {
    const stub = backend({ [`PUT ${ONE}`]: problem(status, type) });

    const { code, out } = await run(replace({ ...REPORT, rowVersion: 1 }), stub);

    expect(code, out.stderr).toBe(exit);
    expect(out.stderr).toContain(said);
  });
});

describe('release finding-note', () => {
  it.each([
    ['an empty note', note('--body', '  '), '--body is the note'],
    ['no note', note(), '--body is required'],
    ['a run number for --run', note('--body', 'Seen.', '--run', '3'), '--run is an id'],
  ])('refuses %s before anything is read', async (_what, argv, said) => {
    const stub = backend();

    const { code, out } = await run(argv, stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(stub.sent).toHaveLength(0);
  });

  it('names the finding it noted, or prints the note under --json', async () => {
    const served = findingNote();
    const stub = () => backend({ [`POST ${ONE}/notes`]: { status: 201, body: served } });

    expect((await run(note('--body', 'Seen.'), stub())).out.stdout).toContain('finding 1');
    expect(JSON.parse((await run(note('--body', 'Seen.', '--json'), stub())).out.stdout)).toEqual(served);
  });
});
