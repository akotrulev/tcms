/**
 * Issue needs and the joint cut on the command line — the branches plan 042 T1 wrote, beside the
 * acceptance tests (`issueNeeds.acceptance.test.ts`), which hold the criteria.
 */
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  cutPreview,
  cutResult,
  issue,
  issueNeed,
  issueStatus,
  needLink,
  release,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseRef,
  releaseSummary,
  stack,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { cutNeeds, whereItStands } from './needs.js';
import { PROJECT, api, mainWith, recorder, type Answer } from './test/harness.js';

type Link = ReturnType<typeof needLink>;

const BACKEND = { id: 'a5000000-0000-4000-8000-000000000001', name: 'Backend' };
const FRONTEND = { id: 'a5000000-0000-4000-8000-000000000002', name: 'Web app' };

const WEB = needLink({ key: 'ACME-124', stack: FRONTEND, releaseId: 'rl-1', version: '3.1' });
const API = needLink({ key: 'ACME-125', stack: BACKEND, releaseId: 'rl-3', version: '2.5' });
const UNRELEASED = needLink({ key: 'ACME-125', stack: BACKEND, stage: 'NOT_IN_RELEASE', releaseId: null, version: null });

/** One release of a cut as `cutNeeds` reads it. */
function section(
  releaseId: string,
  keys: readonly string[],
  links: ReturnType<typeof issueNeed>[],
  holdBack: readonly string[] = [],
  tasks: readonly string[] = [],
) {
  return {
    preview: cutPreview({
      contents: releaseContents({
        releaseId,
        issues: keys.map((key) => releaseIssue({
          key,
          tasks: tasks.map((task) => ({ key: task, title: task, type: releaseIssue().type, needs: [] })),
        })),
      }),
      needs: links,
    }),
    holdBack,
  };
}

const pairsOf = (links: readonly ReturnType<typeof issueNeed>[]) =>
  links.map((link) => [link.issue.key, link.needs.key]);

/* plan 042 §2's table: API-7 (Backend, open) needed by WEB-12 (Frontend, open), here ACME-125 and -124. */
describe('cutNeeds — plan 042 §2', () => {
  const link = issueNeed({ issue: WEB, needs: API });
  const web = (holdBack: string[] = []) => section('rl-1', ['ACME-124'], [link], holdBack);
  const server = (holdBack: string[] = []) => section('rl-3', ['ACME-125'], [link], holdBack);

  it.each([
    ['the needing stack alone', [web()], [['ACME-124', 'ACME-125']], []],
    ['both stacks', [web(), server()], [], []],
    ['both, the needed issue held back', [web(), server(['ACME-125'])], [['ACME-124', 'ACME-125']], []],
    ['both, the needing issue held back', [web(['ACME-124']), server()], [], []],
    ['the needed stack alone', [server()], [], [['ACME-124', 'ACME-125']]],
  ])('%s', (_name, sections, unmet, ahead) => {
    const found = cutNeeds(sections);

    expect(pairsOf(found.unmet)).toEqual(unmet);
    expect(pairsOf(found.ahead)).toEqual(ahead);
  });

  it('counts a task under its story as going, and not once its story is held back', () => {
    const link = issueNeed({ issue: WEB, needs: API });
    const story = (holdBack: string[]) => section('rl-3', ['ACME-200'], [link], holdBack, ['ACME-125']);

    expect(cutNeeds([web(), story([])]).unmet).toEqual([]);
    expect(pairsOf(cutNeeds([web(), story(['ACME-200'])]).unmet)).toEqual([['ACME-124', 'ACME-125']]);
  });

  it.each(['CUT', 'CLOSED'] as const)('asks nothing of a needed issue already %s', (stage) => {
    const done = issueNeed({ issue: WEB, needs: needLink({ ...API, stage }) });

    expect(cutNeeds([section('rl-1', ['ACME-124'], [done])]).unmet).toEqual([]);
  });

  it('says nothing of a needing issue that waits in no open release', () => {
    const waiting = issueNeed({ issue: needLink({ ...WEB, stage: 'NOT_IN_RELEASE', releaseId: null, version: null }), needs: API });

    expect(cutNeeds([section('rl-3', ['ACME-125'], [waiting])]).ahead).toEqual([]);
  });
});

describe('whereItStands', () => {
  it.each([
    [{ stage: 'OPEN' }, 'in Backend 2.5'],
    [{ stage: 'CUT' }, 'in testing in Backend 2.5'],
    [{ stage: 'CLOSED' }, 'released in Backend 2.5'],
    [{ stage: 'CLOSED', stack: null }, 'released in release 2.5'],
    [{ stage: 'NOT_IN_RELEASE', releaseId: null, version: null }, 'not in a release'],
    [{ stage: 'NOT_IN_RELEASE', releaseId: null, version: null, mergeWaiting: 'NEEDS_STACK' }, 'not in a release (merged — needs a stack)'],
  ] satisfies [Partial<Link>, string][])('%o', (change, said) => {
    expect(whereItStands(needLink({ ...API, ...change }))).toBe(said);
  });
});

/** A Web app and a Backend open release; the Web app's `ACME-124` needs what `needed` says. */
function routes(needed: Link, extra: Record<string, Answer> = {}) {
  const link = issueNeed({ issue: WEB, needs: needed });
  const preview = (releaseId: string, of: { id: string; name: string }, version: string, key: string) => cutPreview({
    contents: releaseContents({ releaseId, stackId: of.id, stackName: of.name, version, issues: [releaseIssue({ key })] }),
    needs: [link],
  });
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': {
      status: 200,
      body: [
        stack({ ...BACKEND, openRelease: releaseRef({ id: 'rl-3', version: '2.5' }) }),
        stack({ ...FRONTEND, openRelease: releaseRef({ id: 'rl-1', version: '3.1' }) }),
      ],
    },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-1', stackId: FRONTEND.id, stackName: FRONTEND.name, version: '3.1' }),
        releaseSummary({ id: 'rl-3', stackId: BACKEND.id, stackName: BACKEND.name, version: '2.5' }),
      ],
    },
    'GET /releases/rl-1/cut-preview': { status: 200, body: preview('rl-1', FRONTEND, '3.1', 'ACME-124') },
    'GET /releases/rl-3/cut-preview': { status: 200, body: preview('rl-3', BACKEND, '2.5', 'ACME-125') },
    'POST /releases/rl-1/cut': { status: 200, body: cutResult() },
    'POST /releases/rl-3/cut': { status: 200, body: cutResult() },
    ...extra,
  });
}

const writes = (stub: ReturnType<typeof api>) => stub.sent.filter((request) => request.method !== 'GET');

async function run(argv: string[], stub: ReturnType<typeof api>) {
  const out = recorder();
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out };
}

describe('release cut and what it leaves unmet', () => {
  it.each([
    ['in another open release', API, 'in Backend 2.5, not in this cut — --with Backend cuts it too'],
    ['merged and in no release', needLink({ ...UNRELEASED, mergeWaiting: 'NEEDS_STACK' }), 'tcms issue edit ACME-125 --release in adds it'],
    ['done and in no release', needLink({ ...UNRELEASED, status: issueStatus({ kind: 'DONE' }) }), 'not in a release — tcms issue edit ACME-125 --release in adds it'],
  ])('says why when the needed issue is %s', async (_name, needed, why) => {
    const { code, out } = await run(['release', 'cut', 'Web app', '--yes'], routes(needed));

    expect(code).toBe(EXIT.conflict);
    expect(out.stdout).toContain(`ACME-124 (Web app) needs ACME-125 (Backend) — `);
    expect(out.stdout).toContain(why);
    expect(out.stderr).toContain('Nothing was cut');
  });

  it('offers nothing for unfinished work, which is not to be claimed as in the release', async () => {
    const { out } = await run(['release', 'cut', 'Web app', '--yes'], routes(UNRELEASED));

    expect(out.stdout).toMatch(/needs ACME-125 \(Backend\) — not in a release$/m);
    expect(out.stdout).not.toContain('--release in adds it');
  });

  it('says a held-back need is held back, and refuses', async () => {
    const stub = routes(API);

    const { code, out } = await run(
      ['release', 'cut', 'Web app', '--with', 'Backend', '--hold', 'acme-125', '--yes'], stub,
    );

    expect(code).toBe(EXIT.conflict);
    expect(out.stdout).toContain('held back from this cut');
    expect(writes(stub)).toHaveLength(0);
  });

  it('answers a refusal as an envelope under --json, with the needs on stderr', async () => {
    const stub = routes(API);

    const { code, out } = await run(['release', 'cut', 'Web app', '--json', '--yes'], stub);

    expect(code).toBe(EXIT.conflict);
    expect(JSON.parse(out.stdout)).toMatchObject({ ok: false, error: { code: 'conflict', retryable: false } });
    expect(out.stderr).toContain('ACME-124 (Web app) needs ACME-125');
    expect(writes(stub)).toHaveLength(0);
  });

  it('keeps the pairs in the refusal under --quiet', async () => {
    const { out } = await run(['release', 'cut', 'Web app', '--quiet', '--yes'], routes(API));

    expect(out.stdout).toBe('');
    expect(out.stderr).toContain('ACME-124 needs ACME-125');
  });

  it('cuts the needed stack alone with a note and no acknowledgment', async () => {
    const stub = routes(API);

    const { code, out } = await run(['release', 'cut', 'Backend', '--yes'], stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('ACME-124 (Web app) needs ACME-125 (Backend) — it is in Web app 3.1; --with "Web app" cuts it too');
    expect(JSON.parse(stub.write('/releases/rl-3/cut').body ?? 'null')).toEqual({
      seenKeys: ['ACME-125'], holdBack: [], nextVersion: null, nextTargetDate: null,
    });
  });

  it('asks before it cuts without the needs, and sends nothing without an answer', async () => {
    const stub = routes(API);

    const { code } = await run(['release', 'cut', 'Web app', '--accept-unmet'], stub);

    expect(code).toBe(EXIT.cancelled);
    expect(writes(stub)).toHaveLength(0);
  });

  it('gives the further release its own hold-backs and the next version to the first alone', async () => {
    const stub = routes(API, {
      'POST /releases/rl-1/cut': {
        status: 200,
        body: cutResult({ also: [{ contents: releaseContents({ status: 'CUT' }), next: release({ version: '2.6' }) }] }),
      },
    });

    const { code, out } = await run([
      'release', 'cut', 'Web app', '--with', 'Backend', '--hold', 'ACME-125',
      '--next-version', '4.0', '--next-date', '2027-01-15', '--accept-unmet', '--yes',
    ], stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(JSON.parse(stub.write('/releases/rl-1/cut').body ?? 'null')).toMatchObject({
      holdBack: [],
      nextVersion: '4.0',
      nextTargetDate: '2027-01-15',
      also: [{ releaseId: 'rl-3', holdBack: ['ACME-125'], nextVersion: null, nextTargetDate: null }],
      acknowledgedNeeds: [{ key: 'ACME-124', needsKey: 'ACME-125' }],
    });
    expect(out.stdout).toContain('Web app 3.1 — ');
    expect(out.stdout).toContain('Backend 2.5 — ');
  });

  it('refuses a stack named twice before reading a preview', async () => {
    const stub = routes(API);

    const { code, out } = await run(['release', 'cut', 'Backend', '--with', 'backend', '--yes'], stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('named twice');
    expect(stub.urls.some((url) => url.includes('cut-preview'))).toBe(false);
  });
});

describe('issue need, unneed and where needs print', () => {
  it.each([
    ['need', '..'],
    ['unneed', '..'],
    ['unneed', 'ACME'],
  ])('refuses issue %s with %s for a key, sending nothing', async (verb, key) => {
    const stub = api({});

    const { code, out } = await run(['issue', verb, 'ACME-124', key, '--yes'], stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('is not an issue key');
    expect(stub.sent).toHaveLength(0);
  });

  it('asks before removing a need, and removes nothing with nobody to ask', async () => {
    const stub = api({});

    const { code } = await run(['issue', 'unneed', 'ACME-124', 'ACME-125'], stub);

    expect(code).toBe(EXIT.cancelled);
    expect(stub.sent).toHaveLength(0);
  });

  it('says where the needed work stands once added', async () => {
    const stub = api({
      'PUT /issues/ACME-124/needs/ACME-125': { status: 200, body: issue({ needs: [needLink({ ...API, behind: true })] }) },
    });

    const { out } = await run(['issue', 'need', 'ACME-124', 'ACME-125'], stub);

    expect(out.stdout).toContain('needs ACME-125');
    expect(out.stdout).toContain('in Backend 2.5 — behind');
  });

  it('passes the server\'s refusal of a pair through as a usage failure', async () => {
    const stub = api({
      'PUT /issues/ACME-124/needs/ACME-125': {
        status: 422,
        body: { type: 'need-same-stack', title: 'Refused', status: 422, detail: 'Both issues are Backend.' },
      },
    });

    const { code, out } = await run(['issue', 'need', 'ACME-124', 'ACME-125'], stub);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('Both issues are Backend.');
  });

  it('says on Needed by that it is this issue that is behind, and prints neither empty list', async () => {
    const reads = (body: ReturnType<typeof issue>) => api({
      'GET /issues/ACME-124': { status: 200, body },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });

    const behind = await run(['issue', 'show', 'ACME-124'], reads(issue({ neededBy: [needLink({ ...WEB, behind: true })] })));
    const none = await run(['issue', 'show', 'ACME-124'], reads(issue()));

    expect(behind.out.stdout).toContain('this issue is behind');
    expect(behind.out.stdout).not.toMatch(/^Needs$/m);
    expect(none.out.stdout).not.toContain('Needed by');
  });

  it('prints what a task needs in its brief', async () => {
    const stub = api({
      'GET /issues/ACME-124/agent-context': { status: 200, body: agentTaskContext({ needs: [API] }) },
    });

    const { out } = await run(['issue', 'context', 'ACME-124'], stub);

    expect(out.stdout).toContain('Needs\n');
    expect(out.stdout).toContain('ACME-125');
  });

  it('marks a behind need on a cut release\'s issues and tasks', async () => {
    const behind = needLink({ ...API, behind: true });
    const contents = releaseContents({
      releaseId: 'rl-1',
      status: 'CUT',
      issues: [releaseIssue({
        key: 'ACME-124',
        needs: [behind],
        tasks: [{ key: 'ACME-126', title: 'Wire it', type: releaseIssue().type, needs: [API] }],
      })],
    });
    const stub = routes(API, {
      'GET /releases': {
        status: 200,
        body: [releaseSummary({ id: 'rl-1', stackId: FRONTEND.id, stackName: FRONTEND.name, version: '3.1', status: 'CUT' })],
      },
      'GET /releases/rl-1/readiness': { status: 200, body: releaseReadiness() },
      'GET /releases/rl-1/contents': { status: 200, body: contents },
    });

    const { code, out } = await run(['release', 'show', 'Web app', '3.1'], stub);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('        Needs ACME-125 — in Backend 2.5 — behind\n');
    expect(out.stdout).toMatch(/^ {12}Needs ACME-125 — in Backend 2\.5$/m);
  });
});
