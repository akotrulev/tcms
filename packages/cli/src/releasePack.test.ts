/**
 * The branches of `release pack` and `release pack-save` — plan 044 T1, rows TP-079 and TP-081 of
 * `docs/test-plans/044-area-packs.md`. What the two print and send in the ordinary case is
 * `releasePack.acceptance.test.ts`'s.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  dimension,
  needLink,
  packEntry,
  packIssue,
  packPrompt,
  packQuestion,
  release,
  releasePack,
  releaseRef,
  releaseSummary,
  stack,
  testVerdictSummary,
  userRef,
} from '../../client/src/test/fixtures.js';
import { COMMANDS } from './commands.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const PACK = '/releases/rl-1/pack';
const SHEET = '/releases/rl-1/issues/ACME-104/sheet';

const AREAS = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Shop.Payments', color: null }],
  }),
];

/** Backend with `2.4` in `status` and `2.5` open. */
function backend(extra: Record<string, Answer> = {}, status: 'CUT' | 'CLOSED' = 'CUT'): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-2', version: '2.5' }), releaseSummary({ id: 'rl-1', version: '2.4', status })],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status }) },
    'GET /classification': { status: 200, body: AREAS },
    ...extra,
  });
}

function bodyFile(text: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-pack-')), 'body.md');
  writeFileSync(path, text);
  return path;
}

async function run(argv: readonly string[], stub: Api) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out };
}

const pack = (...flags: string[]) => ['release', 'pack', 'Backend', '2.4', ...flags];
const save = (...flags: string[]) => ['release', 'pack-save', 'Backend', '2.4', 'ACME-104', ...flags];
const reads = (stub: Api, suffix: string) =>
  stub.sent.filter((request) => request.method === 'GET' && request.path.endsWith(suffix));

describe('release pack: what it sends — TP-079', () => {
  const served: Record<string, Answer> = { [`GET ${PACK}`]: { status: 200, body: releasePack() } };

  it.each([
    ['an id', PAYMENTS, PAYMENTS],
    ['None, in any case', ' None ', null],
  ])('takes %s for --area without reading the classification', async (_, area, areaId) => {
    const stub = backend(served);

    const { code, out } = await run(pack('--area', area), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(reads(stub, '/classification')).toHaveLength(0);
    const query = new URLSearchParams(reads(stub, PACK)[0]?.search);
    expect(query.get('areaId')).toBe(areaId);
    expect(query.get('part')).toBe('1');
  });

  it('takes an area by its path', async () => {
    const stub = backend(served);

    const { code, out } = await run(pack('--area', 'shop.payments'), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(new URLSearchParams(reads(stub, PACK)[0]?.search).get('areaId')).toBe(PAYMENTS);
  });

  it('refuses an unknown area with the areas there are, and reads no pack', async () => {
    const stub = backend(served);

    const { code, out } = await run(pack('--area', 'Billing'), stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain("No area 'Billing' in this project. It has: Payments.");
    expect(reads(stub, PACK)).toHaveLength(0);
  });

  it.each([
    ['no --area', []],
    ['--part 0', ['--area', 'none', '--part', '0']],
    ['--part 1.5', ['--area', 'none', '--part', '1.5']],
    ['a --part that is no number', ['--area', 'none', '--part', 'two']],
  ])('refuses %s before any request', async (_, flags) => {
    const stub = backend();

    const { code } = await run(pack(...flags), stub);

    expect(code).toBe(EXIT.usage);
    expect(stub.sent).toHaveLength(0);
  });

  it('refuses the open release, which is what no version names', async () => {
    const stub = backend();

    const { code, out } = await run(['release', 'pack', 'Backend', '--area', 'none'], stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('Backend 2.5 is open and has no pack. Name a cut or closed version.');
    expect(reads(stub, PACK)).toHaveLength(0);
  });

  it('reads a closed release', async () => {
    const stub = backend(served, 'CLOSED');

    const { code, out } = await run(pack('--area', 'none'), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
  });
});

describe('release pack: what it prints — TP-079', () => {
  const full = releasePack({
    areaId: PAYMENTS,
    areaName: 'Payments',
    owner: userRef({ displayName: 'Tess Tester' }),
    evidenceOnly: true,
    note: 'Use the sandbox shop.\nACME-999  Not an issue',
    issues: [
      packIssue({
        key: 'ACME-103',
        title: 'Staff\u001b[2J refund\nlist',
        testState: 'RETEST',
        mustTest: true,
        needs: [needLink({ key: 'ACME-125', behind: true })],
        failed: testVerdictSummary({
          result: 'FAIL', checked: 'API_ONLY', note: 'The total was wrong.',
        }),
        entry: packEntry({
          body: 'First line\r\n\n  - indented\u001b[31m',
          held: true,
          editedBy: userRef({ displayName: 'Mara Manager' }),
          evidenceOnly: true,
          changedSince: true,
          beforeFix: true,
          redraftRequested: true,
          questions: [packQuestion({ question: 'One?', assume: 'Yes.' })],
        }),
      }),
      packIssue({
        key: 'ACME-104',
        failed: testVerdictSummary({ result: 'FAIL', checked: null, note: null }),
        needs: [needLink({ key: 'ACME-126', behind: false })],
        entry: packEntry({ body: 'Drafted text.', writtenBy: userRef({ displayName: 'Server Agent' }) }),
      }),
    ],
  });

  it('prints the header, the note, each mark, and keeps other people\'s text inside its issue', async () => {
    const stub = backend({ [`GET ${PACK}`]: { status: 200, body: full } });

    const { code, out } = await run(pack('--area', 'Payments'), stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    const lines = out.stdout.split('\n');
    for (const line of [
      'Owner: Tess Tester',
      'Close by evidence: nothing to run in this part.',
      'Tester note:',
      // Indented, so a note cannot pose as the next issue.
      '    ACME-999  Not an issue',
      'ACME-103  Staff [2J refund list',
      '    Test: ready to re-test — must-test',
      '        The total was wrong.',
      '    Marks: evidence only; the issue changed since this was written; written before the fix; redraft asked',
      '        First line',
      '          - indented[31m',
      '    Open questions:',
      '      1. One?',
      '         Assume: Yes.',
    ]) {
      expect(lines).toContain(line);
    }
    expect(out.stdout).not.toContain('\u001b');
    expect(out.stdout).not.toContain('\r');
    expect(out.stdout).toMatch(/Needs ACME-125 — .* — behind/);
    expect(out.stdout).toMatch(/Needs ACME-126 — (?!.*behind)/);
    expect(out.stdout).toContain('Verdict: failed (API only) by ');
    expect(out.stdout).toMatch(/Sheet: edited by Mara Manager — held, \d{4}-\d{2}-\d{2} /);
    expect(out.stdout).toMatch(/Sheet: drafted by Server Agent, \d{4}-\d{2}-\d{2} /);
  });

  it('prints the part number only when the area has more than one', async () => {
    const one = backend({ [`GET ${PACK}`]: { status: 200, body: releasePack({ stackName: 'Backend', version: '2.4' }) } });
    const three = backend({
      [`GET ${PACK}`]: { status: 200, body: releasePack({ stackName: 'Backend', version: '2.4', part: 2, parts: 3 }) },
    });

    const single = await run(pack('--area', 'none'), one);
    const split = await run(pack('--area', 'none', '--part', '2'), three);

    expect(single.out.stdout.split('\n')[0]).toBe('Backend 2.4 — No area');
    expect(single.out.stdout).not.toContain('Tester note:');
    expect(single.out.stdout).not.toContain('Close by evidence');
    expect(split.out.stdout.split('\n')[0]).toBe('Backend 2.4 — No area, part 2 of 3');
  });

  it('prints the pack, or the prompt, as it was served under --json', async () => {
    const stub = backend({
      [`GET ${PACK}`]: { status: 200, body: releasePack() },
      [`GET ${PACK}/prompt`]: { status: 200, body: packPrompt({ text: 'Do this.' }) },
    });

    const sheet = await run(pack('--area', 'none', '--json'), stub);
    const prompt = await run(pack('--area', 'none', '--prompt', '--json'), stub);

    expect(JSON.parse(sheet.out.stdout)).toEqual(releasePack());
    expect(JSON.parse(prompt.out.stdout)).toEqual({ text: 'Do this.' });
  });
});

describe('release pack-save: its branches — TP-079', () => {
  const saved: Record<string, Answer> = {
    [`PUT ${SHEET}`]: { status: 200, body: packIssue({ key: 'ACME-104', entry: packEntry() }) },
  };

  it('sends no question and no mark when none is given, and keeps a :: inside an assumption', async () => {
    const plain = backend(saved);
    const nested = backend(saved);

    const first = await run(save('--body-file', bodyFile('Check it.')), plain);
    const second = await run(
      save('--body-file', bodyFile('Check it.'), '--question', ' Which? :: A::B. '), nested,
    );

    expect(first.code, first.out.stderr).toBe(EXIT.ok);
    expect(JSON.parse(plain.write(SHEET).body ?? 'null'))
      .toEqual({ body: 'Check it.', questions: [], evidenceOnly: false });
    expect(first.out.stdout).toContain('ACME-104 — Backend 2.4');
    expect(second.code, second.out.stderr).toBe(EXIT.ok);
    expect(JSON.parse(nested.write(SHEET).body ?? 'null').questions)
      .toEqual([{ question: 'Which?', assume: 'A::B.' }]);
  });

  it.each([
    ['a --question without ::', ['--body-file', 'BODY', '--question', 'Which run?']],
    ['a --question with no question', ['--body-file', 'BODY', '--question', '::The latest.']],
    ['a --question with no assumption', ['--body-file', 'BODY', '--question', 'Which run?:: ']],
    ['a missing body file', ['--body-file', '/no/such/entry.md']],
    ['no --body-file', []],
    ['a blank body file', ['--body-file', 'BLANK']],
  ])('refuses %s before any request', async (_, flags) => {
    const stub = backend();
    const argv = flags.map((flag) =>
      (flag === 'BODY' ? bodyFile('Check it.') : flag === 'BLANK' ? bodyFile('  \n') : flag));

    const { code } = await run(save(...argv), stub);

    expect(code).toBe(EXIT.usage);
    expect(stub.sent).toHaveLength(0);
  });

  it('needs the version and the key', async () => {
    const stub = backend();

    const { code, out } = await run(['release', 'pack-save', 'Backend', '2.4'], stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('Which issue?');
    expect(stub.sent).toHaveLength(0);
  });

  it.each([
    ['entry-changed', 409, EXIT.conflict, 'Read the part again, then save.'],
    ['release-frozen', 422, EXIT.usage, 'The release is closed.'],
  ])('reports %s and sends the write once', async (type, status, exit, said) => {
    const stub = backend({
      [`PUT ${SHEET}`]: { status, body: { type, title: type, status, detail: 'The release is closed.' } },
    });

    const { code, out } = await run(save('--body-file', bodyFile('Check it.')), stub);

    expect(code).toBe(exit);
    expect(out.stderr).toContain(said);
    expect(stub.sent.filter((request) => request.method === 'PUT')).toHaveLength(1);
  });
});

describe('what no command does — TP-081', () => {
  it('sets no note or procedure and asks for no writing', () => {
    // `release finding-note` (plan 046) writes a note on a finding, not on the pack.
    const names = COMMANDS.map((command) => command.name).filter((name) => /pack|procedure|note/.test(name));

    expect(names.sort()).toEqual(['release finding-note', 'release pack', 'release pack-save']);
  });
});
