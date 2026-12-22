/**
 * The branches of testing a cut release on the command line (plan 043 T1) beside the acceptance
 * tests, which hold the paths through: refusals, what a flag leaves alone, and what a list leaves out.
 */
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  attachment,
  cutPreview,
  dimension,
  issue,
  issueType,
  needLink,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseSummary,
  releaseTesting,
  stack,
  testVerdict,
  testVerdictSummary,
  userRef,
  projectWorkflow,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });
const CUT_AT = '2026-12-21T10:00:00Z';
const TASK_TYPE = issueType({ id: 'it-3', name: 'Task', level: 'TASK' });

const CONTENTS = releaseContents({
  status: 'CUT',
  cutAt: CUT_AT,
  cutBy: MILO,
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, owner: MILO, testState: 'IN_TEST' })],
  testing: releaseTesting({ toTest: 1, passed: 1, failed: 1, mustTestBlocking: ['ACME-2'] }),
  issues: [
    releaseIssue({
      key: 'ACME-1',
      areaId: CHECKOUT,
      testState: 'PASSED',
      verdict: testVerdictSummary({ checked: 'API_ONLY', fileCount: 1, recordedBy: MILO }),
    }),
    releaseIssue({
      key: 'ACME-2',
      areaId: CHECKOUT,
      testState: 'FAILED',
      mergeWaiting: 'NEEDS_SECOND_PERSON',
      verdict: testVerdictSummary({
        result: 'FAIL', fileCount: 2, note: `Line one\n\u001b[31mline two ${'x'.repeat(300)}`,
      }),
      tasks: [{ key: 'ACME-3', title: 'Store the token', type: TASK_TYPE, mustTest: true }],
    }),
    releaseIssue({ key: 'ACME-4', areaId: CHECKOUT, mustTest: true }),
  ],
});

function routes(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': { status: 200, body: [stack()] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-0', version: '2.3', status: 'CUT', cutAt: CUT_AT }), releaseSummary()],
    },
    'GET /releases/rl-0/readiness': { status: 200, body: releaseReadiness({ status: 'CUT' }) },
    'GET /releases/rl-0/contents': { status: 200, body: CONTENTS },
    'GET /releases/rl-1/readiness': { status: 200, body: releaseReadiness() },
    'GET /classification': {
      status: 200,
      body: [dimension({
        id: 'a4000000-0000-4000-8000-0000000000a1',
        key: 'area',
        name: 'Area',
        appliesTo: 'BOTH',
        values: [{ id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null }],
      })],
    },
    'GET /members': { status: 200, body: [MILO] },
    'PUT /releases/rl-0/areas': { status: 200, body: releaseArea({ areaId: CHECKOUT }) },
    ...extra,
  });
}

async function run(argv: readonly string[], stub: Api = routes()) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out: out.stdout, err: out.stderr, stub };
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const bodyOf = (stub: Api) => JSON.parse(writes(stub)[0]?.body ?? 'null') as unknown;

describe('release show of a cut release', () => {
  it('counts the release, says the area\'s state and marks what must be tested', async () => {
    const { out } = await run(['release', 'show', 'Backend', '2.3']);

    expect(out).toContain('1 to test, 1 passed, 1 failed, 0 ready to re-test, 0 not tested');
    expect(out).toMatch(/Must-test not passed: +ACME-2/);
    expect(out).toContain('owner Milo Tester — 3 issues · in test');
    // By a task's mark as much as by the story's own.
    expect(out).toMatch(/ACME-2 .*\(must-test\)/);
    expect(out).toMatch(/ACME-4 .*\(must-test\)/);
    expect(out).not.toMatch(/ACME-1 .*must-test/);
    expect(out).toContain('verdict: passed (API only) by Milo Tester, 2026-');
    expect(out).toContain('1 file\n');
    expect(out).toContain('2 files — ');
  });

  it('puts a note on one line, strips what a terminal would obey and cuts a long one', async () => {
    const { out } = await run(['release', 'show', 'Backend', '2.3']);

    const note = out.split('\n').find((line) => line.includes('Note:'))!;
    expect(note).toContain('Line one [31mline two');
    expect(note).not.toContain('\u001b');
    expect(note.trim()).toHaveLength('Note: '.length + 200 + 1);
    expect(note.endsWith('…')).toBe(true);
  });

  it('says nothing about testing of an open release, or in a cut\'s preview', async () => {
    const open = await run(['release', 'show', 'Backend']);
    expect(open.out).not.toMatch(/For testing|Test:|Must-test/);

    const preview = await run(['release', 'cut', 'Backend'], routes({
      'GET /releases/rl-1/cut-preview': { status: 200, body: cutPreview({ contents: CONTENTS }) },
    }));
    expect(preview.out).toContain('ACME-1');
    expect(preview.out).not.toMatch(/Test:|must-test/);
  });
});

describe('release show key lists', () => {
  it.each([
    ['both lists at once', ['--passed-keys', '--failed-keys'], /one per call/],
    ['a list beside --json', ['--passed-keys', '--json'], /Drop --json/],
  ])('refuses %s before asking anything', async (_what, flags, said) => {
    const { code, err, stub } = await run(['release', 'show', 'Backend', '2.3', ...flags]);

    expect(code).toBe(EXIT.usage);
    expect(err).toMatch(said);
    expect(stub.sent).toHaveLength(0);
  });

  it('refuses an open release rather than printing that nothing passed', async () => {
    const { code, out, err, stub } = await run(['release', 'show', 'Backend', '--failed-keys']);

    expect(code).toBe(EXIT.usage);
    expect(err).toMatch(/is open and has not been tested/);
    expect(out).toBe('');
    expect(stub.sent.some((request) => request.path.endsWith('/contents'))).toBe(false);
  });

  it('prints an empty line when the list is empty', async () => {
    const { code, out } = await run(['release', 'show', 'Backend', '2.3', '--failed-keys'], routes({
      'GET /releases/rl-0/contents': {
        status: 200, body: releaseContents({ status: 'CUT', issues: [releaseIssue({ key: 'ACME-4' })] }),
      },
    }));

    expect(code).toBe(EXIT.ok);
    expect(out).toBe('');
  });
});

describe('release area --start', () => {
  const area = ['release', 'area', 'Backend', '2.3', '--area', 'Checkout', '--part', '1'];

  it('goes with a new name, keeping the owner', async () => {
    const { code, out, stub } = await run([...area, '--name', 'Card flows', '--start']);

    expect(code).toBe(EXIT.ok);
    expect(bodyOf(stub)).toEqual({ areaId: CHECKOUT, part: 1, ownerId: MILO.id, name: 'Card flows', started: true });
    expect(out).toMatch(/Testing: +to do/);
  });

  it('asks for something to do', async () => {
    const { code, err, stub } = await run(area);

    expect(code).toBe(EXIT.usage);
    expect(err).toMatch(/--start/);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('issue edit and create --must-test', () => {
  it('refuses both flags at once', async () => {
    const { code, err, stub } = await run(['issue', 'edit', 'ACME-124', '--must-test', '--no-must-test']);

    expect(code).toBe(EXIT.usage);
    expect(err).toMatch(/not both/);
    expect(stub.sent).toHaveLength(0);
  });

  it('reads the mark back', async () => {
    const { out } = await run(['issue', 'edit', 'ACME-124', '--must-test'], routes({
      'PATCH /issues/ACME-124': { status: 200, body: issue({ mustTest: true }) },
    }));

    expect(out).toMatch(/Must-test: +yes/);
  });

  it('says that only a person clears it on a cut release, not that a role is missing', async () => {
    const { code, err } = await run(['issue', 'edit', 'ACME-124', '--no-must-test'], routes({
      'PATCH /issues/ACME-124': {
        status: 403,
        body: { type: 'person-required', title: 'A person is required', status: 403, detail: 'Signed-in people only.' },
      },
    }));

    expect(code).toBe(EXIT.denied);
    expect(err).toMatch(/only a signed-in person can do this.*web app/);
    expect(err).not.toMatch(/issue:write/);
  });

  it.each([
    ['with the flag', ['--must-test'], true],
    ['without it', [], undefined],
  ])('raises an issue %s', async (_what, flags, expected) => {
    const { code, stub } = await run(['issue', 'create', '--type', 'Story', '--title', 'Pay', ...flags], routes({
      'GET /workflow': { status: 200, body: projectWorkflow() },
      'POST /issues': { status: 201, body: issue() },
    }));

    expect(code).toBe(EXIT.ok);
    expect((bodyOf(stub) as { mustTest?: boolean }).mustTest).toBe(expected);
  });
});

describe('issue show and context', () => {
  const shown = (mustTest: boolean) => run(['issue', 'show', 'ACME-124'], routes({
    'GET /issues/ACME-124': { status: 200, body: issue({ mustTest, needs: [needLink({ failed: true, behind: true })] }) },
    'GET /issues/ACME-124/comments': { status: 200, body: [] },
    'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
  }));

  it('says must-test only when it is, and that a needed issue failed testing', async () => {
    const marked = await shown(true);
    expect(marked.out).toMatch(/Must-test: +yes/);
    expect(marked.out).toContain('(failed testing)');

    expect((await shown(false)).out).not.toContain('Must-test');
  });

  it('says why a tester failed it, and how to fetch the files', async () => {
    const { out } = await run(['issue', 'context', 'ACME-124'], routes({
      'GET /issues/ACME-124/agent-context': {
        status: 200,
        body: agentTaskContext({
          failedVerdict: testVerdict({
            result: 'FAIL', note: 'Signed out.\nAfter a reload.', attachments: [attachment()], recordedBy: MILO,
          }),
        }),
      },
    }));

    expect(out).toContain('Failed testing in Backend 2.4 — Milo Tester');
    expect(out).toContain('  Signed out.\n  After a reload.');
    expect(out).toContain('File: screenshot.png — tcms issue file-get ACME-124 at-1');
  });
});

describe('the help', () => {
  it('says where verdicts, production, the smoke test and closing happen', async () => {
    const { out } = await run(['help']);
    expect(out).toMatch(/smoke test and closing it are\ndone in the web app/);

    for (const command of ['show', 'area']) {
      const help = await run(['release', command, '--help']);
      expect(help.out).toMatch(/done in the web app/);
    }
  });
});
