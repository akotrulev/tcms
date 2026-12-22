/**
 * The branches of the release cut commands (plan 041 T1) beside the acceptance tests, which hold the
 * paths through: refusals, consent, what is kept when a flag is left out, and how a list groups.
 */
import { describe, expect, it } from 'vitest';

import {
  cutPreview,
  cutResult,
  dimension,
  release,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT, main } from './main.js';
import { PROJECT, api, env, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';
const SHOPPERS = 'a4000000-0000-4000-8000-000000000003';
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });
const CUT_AT = '2026-12-21T10:00:00Z';

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null }],
  }),
];

const CONTENTS = releaseContents({
  status: 'CUT',
  cutAt: CUT_AT,
  cutBy: MILO,
  areaLimit: 1,
  audiences: [{ id: SHOPPERS, name: 'Shoppers' }],
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO })],
  issues: [
    releaseIssue({
      key: 'ACME-1', areaId: CHECKOUT, audienceId: SHOPPERS, assignee: MILO,
      suggested: ['AREA', 'SUMMARY'], proposedArea: 'Refunds', sortingPending: true,
    }),
    releaseIssue({ key: 'ACME-2', areaId: CHECKOUT, audienceId: SHOPPERS }),
    // An audience and an area the answer does not name: the issue is still listed.
    releaseIssue({ key: 'ACME-3', areaId: 'gone', audienceId: 'gone' }),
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
    'GET /releases/rl-1/cut-preview': {
      status: 200,
      body: cutPreview({
        contents: releaseContents({ ...CONTENTS, releaseId: 'rl-1', status: 'OPEN', cutAt: null, cutBy: null, releaseAreas: [] }),
        targetingCount: 4,
        inTesting: [{ releaseId: 'rl-0', version: '2.3' }],
        waiting: [{ key: 'ACME-9', title: 'Merged elsewhere', reason: 'NEEDS_STACK', stackId: null }],
      }),
    },
    'POST /releases/rl-1/cut': { status: 200, body: cutResult({ next: release({ id: 'rl-2', version: '2.5' }) }) },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /members': { status: 200, body: [MILO] },
    'PUT /releases/rl-0/areas': { status: 200, body: releaseArea({ areaId: CHECKOUT }) },
    ...extra,
  });
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const bodyOf = (stub: Api) => JSON.parse(writes(stub)[0]?.body ?? 'null') as unknown;

/** `main` with a person answering the question. */
async function asked(argv: string[], stub: Api, answer: boolean) {
  const out = recorder();
  const questions: string[] = [];
  const original = globalThis.fetch;
  globalThis.fetch = stub.fetch;
  try {
    const code = await main(argv, out, env, async (question) => {
      questions.push(question);
      return answer;
    });
    return { out, code, questions };
  } finally {
    globalThis.fetch = original;
  }
}

describe('release cut', () => {
  it('shows what needs a look, what waits and what is held back before asking', async () => {
    const stub = routes();
    const { out, code, questions } = await asked(['release', 'cut', 'Backend', '--hold', 'acme-2', '--hold', 'ACME-2'], stub, true);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(questions).toEqual(['Cut Backend 2.4? A cut is not undone.']);
    for (const said of [
      'next release 2.5', 'Still in testing: 2.3', 'ACME-9', 'merged — needs a stack',
      'No area: 1 — ACME-3', 'No audience: 1 — ACME-3', 'Unconfirmed values: 1 — ACME-1',
      'Proposed area: 1 — ACME-1', 'Waiting to be sorted: 1 — ACME-1',
      '2 go to testing, 1 held back (ACME-2), 4 move to the next release',
    ]) expect(out.stdout).toContain(said);
    // One Checkout issue is left after the hold, which is not over a limit of one.
    expect(out.stdout).not.toContain('will be split');
    // The key is sent as the server spells it, once.
    expect(bodyOf(stub)).toMatchObject({ holdBack: ['ACME-2'] });
  });

  it('says an area over the limit will be split', async () => {
    const stub = routes();
    const { out } = await asked(['release', 'cut', 'Backend'], stub, false);

    expect(out.stdout).toContain('Checkout has 2 issues, over the limit of 1');
  });

  it('sends nothing when the answer is no', async () => {
    const stub = routes();
    const { out, code } = await asked(['release', 'cut', 'Backend'], stub, false);

    expect(code).toBe(EXIT.cancelled);
    expect(out.stderr).toContain('Nothing was cut');
    expect(writes(stub)).toHaveLength(0);
  });

  it('refuses a held-back key the preview did not show, and sends nothing', async () => {
    const stub = routes();
    const out = recorder();

    expect(await mainWith(['release', 'cut', 'Backend', '--hold', 'ACME-77', '--yes'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('ACME-77 is not one of the issues going to testing: ACME-1, ACME-2, ACME-3');
    expect(writes(stub)).toHaveLength(0);
  });

  it('keeps stdout to the answer under --json, putting what is being agreed to on stderr', async () => {
    const agreed = await asked(['release', 'cut', 'Backend', '--json'], routes(), true);
    expect(JSON.parse(agreed.out.stdout)).toHaveProperty('next.version', '2.5');
    expect(agreed.out.stderr).toContain('ACME-1');

    const scripted = await asked(['release', 'cut', 'Backend', '--json', '--yes'], routes(), false);
    expect(scripted.code, scripted.out.stderr).toBe(EXIT.ok);
    expect(scripted.questions).toEqual([]);
    expect(scripted.out.stderr).toBe('');
  });

  it('reports a changed list as a conflict', async () => {
    const stub = routes({
      'POST /releases/rl-1/cut': {
        status: 409,
        body: { type: 'release-changed', title: 'Conflict', status: 409, detail: 'The issues changed.' },
      },
    });
    const out = recorder();

    expect(await mainWith(['release', 'cut', 'Backend', '--yes'], out, stub.fetch)).toBe(EXIT.conflict);
  });
});

describe('release show', () => {
  it('leaves an open release as readiness alone and reads no contents', async () => {
    const stub = routes();
    const out = recorder();

    expect(await mainWith(['release', 'show', 'Backend'], out, stub.fetch), out.stderr).toBe(EXIT.ok);
    expect(stub.urls.some((url) => url.includes('/contents'))).toBe(false);
  });

  it('lists a cut release with its marks, and every issue even under an unnamed area', async () => {
    const out = recorder();

    expect(await mainWith(['release', 'show', 'Backend', '2.3'], out, routes().fetch), out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('2026-12-21 10:00 by Milo Tester');
    expect(out.stdout).toContain('Checkout · Card flows · owner Milo Tester — 2 issues');
    expect(out.stdout).toContain(
      '(assignee Milo Tester; suggested: area, summary; proposed area: Refunds; waiting to be sorted)',
    );
    expect(out.stdout).toMatch(/No audience — 1 issue\n {2}No area · no owner — 1 issue\n {4}ACME-3/);
  });

  it('prints the contents as served under --json for a cut release', async () => {
    const out = recorder();

    await mainWith(['release', 'show', 'Backend', '2.3', '--json'], out, routes().fetch);

    expect(JSON.parse(out.stdout)).toHaveProperty('releaseAreas');
  });
});

describe('release area', () => {
  const base = ['release', 'area', 'Backend', '2.3', '--area', 'Checkout', '--part', '1'];

  it.each([
    ['keeps the name when only the owner is given', ['--owner', 'milo@acme.test'], { ownerId: MILO.id, name: 'Card flows' }],
    ['keeps the owner when only the name is given', ['--name', 'Vouchers'], { ownerId: MILO.id, name: 'Vouchers' }],
    ['clears with `none` and an empty name', ['--owner', 'none', '--name', ''], { ownerId: null, name: null }],
  ])('%s', async (_what, flags, expected) => {
    const stub = routes();
    const out = recorder();

    expect(await mainWith([...base, ...flags], out, stub.fetch), out.stderr).toBe(EXIT.ok);
    expect(bodyOf(stub)).toEqual({ areaId: CHECKOUT, part: 1, ...expected });
  });

  it('sends a null area for `none`', async () => {
    const stub = routes();
    const out = recorder();

    await mainWith(
      ['release', 'area', 'Backend', '2.3', '--area', 'none', '--part', '1', '--owner', MILO.id],
      out,
      stub.fetch,
    );

    expect(bodyOf(stub)).toEqual({ areaId: null, part: 1, ownerId: MILO.id, name: null });
  });

  it.each([
    ['nothing to set', base, '--owner'],
    ['no part', ['release', 'area', 'Backend', '2.3', '--area', 'Checkout', '--owner', 'none'], '--part'],
    ['a part below one', [...base.slice(0, -1), '0', '--owner', 'none'], '--part'],
    ['an unknown area', ['release', 'area', 'Backend', '2.3', '--area', 'Nope', '--part', '1', '--owner', 'none'], 'Checkout'],
    ['an unknown owner', [...base, '--owner', 'Nobody Here'], 'Milo Tester'],
    ['no version', ['release', 'area', 'Backend', '--area', 'Checkout', '--part', '1'], 'version'],
  ])('refuses %s and writes nothing', async (_what, argv, said) => {
    const stub = routes();
    const out = recorder();

    expect(await mainWith(argv, out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('refuses a name two members share, naming their emails', async () => {
    const twin = userRef({ id: 'b1000000-0000-4000-8000-000000000009', displayName: 'Milo Tester', email: 'milo2@acme.test' });
    const stub = routes({ 'GET /members': { status: 200, body: [MILO, twin] } });
    const out = recorder();

    expect(await mainWith([...base, '--owner', 'Milo Tester'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('milo@acme.test, milo2@acme.test');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('release move-part', () => {
  it('says where the issue landed, from the answer', async () => {
    const stub = routes({
      'PUT /releases/rl-0/issues/acme-1/part': {
        status: 200,
        body: releaseContents({
          status: 'CUT',
          areas: [{ id: CHECKOUT, name: 'Checkout' }],
          issues: [releaseIssue({ key: 'ACME-1', areaId: CHECKOUT, part: 2 })],
        }),
      },
    });
    const out = recorder();

    expect(await mainWith(['release', 'move-part', 'Backend', '2.3', 'acme-1', '--part', '2'], out, stub.fetch), out.stderr)
      .toBe(EXIT.ok);
    expect(out.stdout).toContain('ACME-1 — Checkout, part 2');
  });
});
