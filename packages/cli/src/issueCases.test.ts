/**
 * The branches of `tcms issue cases` — plan 047 T1, row TP-069 of
 * `docs/test-plans/047-test-cases-by-area.md`. The ordinary read, with and without a release, is
 * `issueCases.acceptance.test.ts`'s.
 */
import { describe, expect, it } from 'vitest';

import {
  caseSuggestion,
  issue,
  issueTestCase,
  page,
  project,
  proposalSummary,
  releaseCase,
  releaseIssueCases,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer } from './test/harness.js';

const OTHER_PROJECT = project({ id: 'a1000000-0000-4000-8000-0000000000ff', key: 'OTH', name: 'Other' });
const PROPOSAL = 'e1000000-0000-4000-8000-000000000001';
const RESULTS = 'GET /releases/rl-1/issues/ACME-124/cases';
const WITH_RELEASE = ['issue', 'cases', 'ACME-124', '--stack', 'Backend', '--release', '2.4'] as const;

function routes(extra: Record<string, Answer> = {}) {
  return api({
    'GET /projects': { status: 200, body: [PROJECT, OTHER_PROJECT] },
    'GET /issues/ACME-124': { status: 200, body: issue() },
    'GET /issues/ACME-124/test-cases': { status: 200, body: [] },
    'GET /issues/ACME-124/case-suggestions': { status: 200, body: [] },
    'GET /ai-proposals': { status: 200, body: page([]) },
    'GET /stacks': { status: 200, body: [stack()] },
    'GET /releases': { status: 200, body: [releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })] },
    [RESULTS]: { status: 200, body: releaseIssueCases() },
    ...extra,
  });
}

async function run(argv: readonly string[], extra: Record<string, Answer> = {}) {
  const out = recorder();
  const stub = routes(extra);
  const code = await mainWith(argv, out, stub.fetch);
  return { code, out, stub };
}

describe('tcms issue cases: what it refuses before asking anything', () => {
  it.each([
    [['--stack', 'Backend'], '--stack and --release go together'],
    [['--release', '2.4'], '--stack and --release go together'],
  ])('refuses %j alone', async (flags, message) => {
    const { code, out, stub } = await run(['issue', 'cases', 'ACME-124', ...flags]);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain(message);
    expect(stub.sent).toHaveLength(0);
  });

  it('refuses a key that is not an issue key, which would name another path', async () => {
    const { code, out, stub } = await run(['issue', 'cases', '..']);

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('is not an issue key');
    expect(stub.sent).toHaveLength(0);
  });
});

describe('tcms issue cases: what waits', () => {
  it('reads the proposals of the issue, in the issue\'s project, without --project', async () => {
    const { code, out, stub } = await run(['issue', 'cases', 'ACME-124'], {
      'GET /ai-proposals': {
        status: 200,
        body: page([proposalSummary({
          id: PROPOSAL,
          title: 'Support cannot edit a refund',
          issueKey: 'ACME-124',
          reason: 'No case covers support.',
        })]),
      },
    });

    expect(code, out.stderr).toBe(EXIT.ok);
    const sent = stub.sent.find((request) => request.path.endsWith('/ai-proposals'));
    expect(sent?.path).toContain(`/projects/${issue().projectId}/`);
    expect(new URLSearchParams(sent?.search).get('issueKey')).toBe('ACME-124');
    expect(out.stdout).toContain('New cases waiting for review');
    expect(out.stdout).toContain(`${PROPOSAL}  Support cannot edit a refund`);
    expect(out.stdout).toContain('    Why: No case covers support.');
    expect(out.stdout).toContain('in the web app');
    expect(out.stdout).not.toMatch(/^Waiting for review$/m);
  });

  it('prints no reason line for a proposal that carries none', async () => {
    const { out } = await run(['issue', 'cases', 'ACME-124'], {
      'GET /ai-proposals': { status: 200, body: page([proposalSummary({ id: PROPOSAL, reason: null })]) },
    });

    expect(out.stdout).toContain(PROPOSAL);
    expect(out.stdout).not.toContain('Why:');
  });

  it('keeps a reason on one line under its case, without its control characters', async () => {
    const { out } = await run(['issue', 'cases', 'ACME-124'], {
      'GET /issues/ACME-124/case-suggestions': {
        status: 200,
        body: [caseSuggestion({ reason: 'First.\nTC-99  Forged\u001b[31m' })],
      },
    });

    expect(out.stdout).toContain('    Why: First. TC-99  Forged [31m');
    expect(out.stdout).not.toContain('\u001b');
  });

  it('says nothing about review when nothing waits, and how to link when nothing is linked', async () => {
    const { out } = await run(['issue', 'cases', 'ACME-124']);

    expect(out.stdout).not.toMatch(/waiting|web app/i);
    expect(out.stdout).toContain('tcms issue cases set ACME-124');
  });
});

describe('tcms issue cases: results for a release', () => {
  it('says what each outcome was, keeping what a stale or unfinished result held', async () => {
    const at = '2026-12-22T09:00:00Z';
    const ran = { runId: 'run-12', runKey: 'TR-12', executedBy: userRef(), executedAt: at };
    const { code, out } = await run(WITH_RELEASE, {
      [RESULTS]: {
        status: 200,
        body: releaseIssueCases({
          suggestedResult: 'PASS',
          openRun: { runId: 'run-13', runKey: 'TR-13' },
          cases: [
            releaseCase({ caseKey: 'TC-1', outcome: 'BLOCKED_OR_SKIPPED', statusKind: 'BLOCKED', ...ran }),
            releaseCase({ caseKey: 'TC-2', outcome: 'NOT_RUN', statusKind: 'UNTESTED', ...ran }),
            releaseCase({ caseKey: 'TC-3', outcome: 'STALE', statusKind: 'FAILED', ...ran }),
          ],
        }),
      },
    });

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('Linked — results for Backend 2.4');
    expect(out.stdout).toContain('    blocked or skipped — TR-12, Ana Engineer, ');
    expect(out.stdout).toContain('    not run — TR-12, ');
    expect(out.stdout).toContain('    stale: from before the last change, not counted (was failed) — TR-12');
    expect(out.stdout).toContain('These results say: passed. Record the verdict in the web app.');
    expect(out.stdout).toContain('Unfinished run holding these cases: TR-13');
  });

  it('says an issue of the release has no linked case, and suggests no verdict', async () => {
    const { code, out } = await run(WITH_RELEASE);

    expect(code, out.stderr).toBe(EXIT.ok);
    expect(out.stdout).toContain('ACME-124 has no linked test cases.');
    expect(out.stdout).not.toMatch(/These results say|Unfinished run/);
  });

  it('passes on the server\'s refusal of a release that is not cut', async () => {
    const { code, out } = await run(WITH_RELEASE, {
      [RESULTS]: {
        status: 422,
        body: {
          type: 'https://tcms.dev/problems/release-not-cut',
          title: 'Release is not cut',
          status: 422,
          detail: 'Results are read for a cut or closed release.',
        },
      },
    });

    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('cut or closed');
    expect(out.stdout).not.toContain('Linked');
  });
});

describe('tcms issue cases --json', () => {
  it('prints the linked, the waiting and the proposed as served', async () => {
    const linked = [issueTestCase()];
    const waiting = [caseSuggestion()];
    const proposed = [proposalSummary({ id: PROPOSAL, issueKey: 'ACME-124' })];
    const { out } = await run(['issue', 'cases', 'ACME-124', '--json'], {
      'GET /issues/ACME-124/test-cases': { status: 200, body: linked },
      'GET /issues/ACME-124/case-suggestions': { status: 200, body: waiting },
      'GET /ai-proposals': { status: 200, body: page(proposed) },
    });

    expect(JSON.parse(out.stdout)).toEqual({ linked, waiting, proposed });
  });

  it('adds the release\'s answer when one is named', async () => {
    const results = releaseIssueCases({ cases: [releaseCase()], suggestedResult: null });
    const { out } = await run([...WITH_RELEASE, '--json'], { [RESULTS]: { status: 200, body: results } });

    expect(JSON.parse(out.stdout)).toEqual({ linked: [], waiting: [], proposed: [], release: results });
  });
});
