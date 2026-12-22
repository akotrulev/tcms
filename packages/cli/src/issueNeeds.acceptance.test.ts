/**
 * Acceptance tests for issue needs and the joint cut on the command line — AC2 and AC15 of
 * `docs/specs/2026-12-20-issues-that-ship-together-design.md`, rows TP-042 to TP-045 of
 * `docs/test-plans/042-issues-that-ship-together.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals.
 */
import { describe, expect, it } from 'vitest';

import {
  cutPreview,
  cutResult,
  issue,
  issueNeed,
  issueStatus,
  needLink,
  release,
  releaseContents,
  releaseIssue,
  releaseRef,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT, main } from './main.js';
import { PROJECT, api, env, mainWith, recorder, type Api, type Recorder } from './test/harness.js';

const BACKEND = { id: 'a5000000-0000-4000-8000-000000000001', name: 'Backend' };
const FRONTEND = { id: 'a5000000-0000-4000-8000-000000000002', name: 'Frontend' };
const MOBILE = { id: 'a5000000-0000-4000-8000-000000000003', name: 'Mobile' };

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });

const CUT_AT = '2026-12-22T10:00:00Z';

/** The three ends a need can point at: `ACME-124` (Frontend), `ACME-125` (Backend), `ACME-150` (Mobile). */
const WEB_END = needLink({ key: 'ACME-124', title: 'Keep me signed in', stack: FRONTEND, releaseId: 'rl-1', version: '3.1' });
const API_END = needLink({ key: 'ACME-125', title: 'Remember the session', stack: BACKEND, releaseId: 'rl-3', version: '2.5' });
const PUSH_END = needLink({ key: 'ACME-150', title: 'Push the new session', stack: MOBILE, releaseId: 'rl-5', version: '1.4' });

/**
 * Frontend `3.1`, Backend `2.5` and Mobile `1.4` open. `ACME-124` needs `ACME-125` and `ACME-150`,
 * and `ACME-125` needs `ACME-150`: cutting Frontend and Backend together leaves the two needs of the
 * Mobile issue unmet, and the need of `ACME-125` met.
 */
function beforeTheJointCut(): Api {
  const frontendPreview = cutPreview({
    nextVersion: '3.2',
    contents: releaseContents({
      releaseId: 'rl-1',
      stackId: FRONTEND.id,
      stackName: 'Frontend',
      version: '3.1',
      issues: [releaseIssue({ key: 'ACME-124', title: 'Keep me signed in', needs: [API_END, PUSH_END] })],
    }),
    needs: [
      issueNeed({ issue: WEB_END, needs: API_END }),
      issueNeed({ issue: WEB_END, needs: PUSH_END }),
    ],
  });
  const backendPreview = cutPreview({
    nextVersion: '2.6',
    contents: releaseContents({
      releaseId: 'rl-3',
      stackId: BACKEND.id,
      stackName: 'Backend',
      version: '2.5',
      issues: [releaseIssue({ key: 'ACME-125', title: 'Remember the session', needs: [PUSH_END] })],
    }),
    needs: [
      issueNeed({ issue: WEB_END, needs: API_END }),
      issueNeed({ issue: API_END, needs: PUSH_END }),
    ],
  });
  const nextFrontend = release({ id: 'rl-2', stackId: FRONTEND.id, stackName: 'Frontend', version: '3.2' });
  const nextBackend = release({ id: 'rl-4', stackId: BACKEND.id, stackName: 'Backend', version: '2.6' });

  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /stacks': {
      status: 200,
      body: [
        stack({ ...BACKEND, position: 0, openRelease: releaseRef({ id: 'rl-3', version: '2.5' }) }),
        stack({ ...FRONTEND, position: 1, openRelease: releaseRef({ id: 'rl-1', version: '3.1' }) }),
        stack({ ...MOBILE, position: 2, openRelease: releaseRef({ id: 'rl-5', version: '1.4' }) }),
      ],
    },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-1', stackId: FRONTEND.id, stackName: 'Frontend', version: '3.1' }),
        releaseSummary({ id: 'rl-3', stackId: BACKEND.id, stackName: 'Backend', version: '2.5' }),
        releaseSummary({ id: 'rl-5', stackId: MOBILE.id, stackName: 'Mobile', version: '1.4' }),
      ],
    },
    'GET /releases/rl-1': {
      status: 200,
      body: release({ id: 'rl-1', stackId: FRONTEND.id, stackName: 'Frontend', version: '3.1' }),
    },
    'GET /releases/rl-3': {
      status: 200,
      body: release({ id: 'rl-3', stackId: BACKEND.id, stackName: 'Backend', version: '2.5' }),
    },
    'GET /releases/rl-1/cut-preview': { status: 200, body: frontendPreview },
    'GET /releases/rl-3/cut-preview': { status: 200, body: backendPreview },
    'POST /releases/rl-1/cut': {
      status: 200,
      body: cutResult({
        contents: releaseContents({
          releaseId: 'rl-1',
          stackId: FRONTEND.id,
          stackName: 'Frontend',
          version: '3.1',
          status: 'CUT',
          cutAt: CUT_AT,
          cutBy: MARA,
        }),
        next: nextFrontend,
        also: [{
          contents: releaseContents({
            releaseId: 'rl-3',
            stackId: BACKEND.id,
            stackName: 'Backend',
            version: '2.5',
            status: 'CUT',
            cutAt: CUT_AT,
            cutBy: MARA,
          }),
          next: nextBackend,
        }],
      }),
    },
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

/** The unmet pairs are said: the two keys of each on one line, in either order. */
function expectPairsSaid(out: Recorder): void {
  const lines = `${out.stdout}\n${out.stderr}`.split('\n');
  for (const [needing, needed] of [['ACME-124', 'ACME-150'], ['ACME-125', 'ACME-150']] as const) {
    expect(
      lines.some((line) => line.includes(needing) && line.includes(needed)),
      `no line names both ${needing} and ${needed}:\n${lines.join('\n')}`,
    ).toBe(true);
  }
}

/** `main()` with a person who answers yes to whatever is asked. */
async function answeringYes(argv: readonly string[], out: Recorder, stub: Api): Promise<number> {
  const original = globalThis.fetch;
  globalThis.fetch = stub.fetch;
  try {
    return await main(argv, out, env, async () => true);
  } finally {
    globalThis.fetch = original;
  }
}

describe('AC2 TP-042: issue need and issue unneed', () => {
  it('sends PUT and DELETE on the two keys, with no body', async () => {
    const stub = api({
      'GET /issues/ACME-124': { status: 200, body: issue({ needs: [API_END] }) },
      'PUT /issues/ACME-124/needs/ACME-125': { status: 200, body: issue({ needs: [API_END] }) },
      'DELETE /issues/ACME-124/needs/ACME-125': { status: 200, body: issue() },
    });

    const added = recorder();
    expect(await mainWith(['issue', 'need', 'ACME-124', 'ACME-125'], added, stub.fetch), added.stderr)
      .toBe(EXIT.ok);

    const removed = recorder();
    expect(await mainWith(['issue', 'unneed', 'ACME-124', 'ACME-125', '--yes'], removed, stub.fetch), removed.stderr)
      .toBe(EXIT.ok);

    expect(writes(stub).map((request) => [request.method, request.path])).toEqual([
      ['PUT', '/api/v1/issues/ACME-124/needs/ACME-125'],
      ['DELETE', '/api/v1/issues/ACME-124/needs/ACME-125'],
    ]);
    expect(writes(stub).map((request) => request.body ?? '')).toEqual(['', '']);
  });
});

describe('AC2 TP-043: issue show prints both lists', () => {
  it('prints what the issue needs and what needs it, each with its key, title, stack and status', async () => {
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': {
        status: 200,
        body: issue({
          needs: [needLink({
            key: 'ACME-125',
            title: 'Remember the session',
            stack: BACKEND,
            status: issueStatus({ name: 'Code review' }),
          })],
          neededBy: [needLink({
            key: 'ACME-130',
            title: 'Show the signed-in name',
            stack: MOBILE,
            status: issueStatus({ name: 'In QA' }),
            behind: true,
          })],
        }),
      },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    // "Needs" is not a substring of "Needed by", so each heading is found on its own.
    const needs = out.stdout.indexOf('Needs');
    const neededBy = out.stdout.indexOf('Needed by');
    expect(needs, out.stdout).toBeGreaterThanOrEqual(0);
    expect(neededBy, out.stdout).toBeGreaterThan(needs);
    const needsPart = out.stdout.slice(needs, neededBy);
    for (const said of ['ACME-125', 'Remember the session', 'Backend', 'Code review']) {
      expect(needsPart).toContain(said);
    }
    const neededByPart = out.stdout.slice(neededBy);
    for (const said of ['ACME-130', 'Show the signed-in name', 'Mobile', 'In QA']) {
      expect(neededByPart).toContain(said);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC15 TP-044: release cut --with with unmet needs and no --accept-unmet', () => {
  it('prints them and cuts nothing, with --yes and when a person answers yes', async () => {
    const flagged = recorder();
    const first = beforeTheJointCut();

    const flaggedCode = await mainWith(
      ['release', 'cut', 'Frontend', '--with', 'Backend', '--yes'], flagged, first.fetch,
    );

    expect(flaggedCode, flagged.stderr).not.toBe(EXIT.ok);
    expectPairsSaid(flagged);
    expect(writes(first)).toHaveLength(0);

    const asked = recorder();
    const second = beforeTheJointCut();

    const askedCode = await answeringYes(['release', 'cut', 'Frontend', '--with', 'Backend'], asked, second);

    expect(askedCode, asked.stderr).not.toBe(EXIT.ok);
    expectPairsSaid(asked);
    expect(writes(second)).toHaveLength(0);
  });
});

describe('AC15 TP-045: release cut --with --accept-unmet', () => {
  it('sends one cut with the further release and the unmet pairs it printed', async () => {
    const out = recorder();
    const stub = beforeTheJointCut();

    expect(await mainWith(
      ['release', 'cut', 'Frontend', '--with', 'Backend', '--accept-unmet', '--yes'], out, stub.fetch,
    ), out.stderr).toBe(EXIT.ok);

    expectPairsSaid(out);
    expect(writes(stub).map((request) => [request.method, request.path]))
      .toEqual([['POST', '/api/v1/releases/rl-1/cut']]);
    const body = JSON.parse(stub.write('/releases/rl-1/cut').body ?? 'null') as {
      acknowledgedNeeds: unknown[];
    };
    expect(body).toEqual({
      seenKeys: ['ACME-124'],
      holdBack: [],
      nextVersion: null,
      nextTargetDate: null,
      also: [{
        releaseId: 'rl-3',
        seenKeys: ['ACME-125'],
        holdBack: [],
        nextVersion: null,
        nextTargetDate: null,
      }],
      acknowledgedNeeds: expect.arrayContaining([
        { key: 'ACME-124', needsKey: 'ACME-150' },
        { key: 'ACME-125', needsKey: 'ACME-150' },
      ]),
    });
    // The met need, of `ACME-125`, is not acknowledged: the two unmet pairs and nothing else.
    expect(body.acknowledgedNeeds).toHaveLength(2);
  });
});
