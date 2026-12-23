/**
 * The branches of `tcms home` (plan 049 T1, test plan TP-107) beside the acceptance tests: the two
 * flags, the server's refusals, `--json`, and how the less common rows print.
 */
import { describe, expect, it } from 'vitest';

import {
  doneItem,
  homeActivity,
  homeActor,
  needsYou,
  needsYouItem,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Api, type Route } from './test/harness.js';

function routes(extra: Record<string, Route> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /home/needs-you': { status: 200, body: needsYou() },
    'GET /home/activity': { status: 200, body: homeActivity() },
    ...extra,
  });
}

async function home(stub: Api, ...args: string[]) {
  const out = recorder();
  const code = await mainWith(['home', ...args], out, stub.fetch);
  return { code, stdout: out.stdout, stderr: out.stderr };
}

const reads = (stub: Api) => stub.urls.filter((url) => url.includes('/home/'));

/** The printed line that holds `held`. */
const lineWith = (text: string, held: string) => text.split('\n').find((line) => line.includes(held)) ?? '';

describe('tcms home', () => {
  it('asks for no period and no project when neither is given', async () => {
    const stub = routes();

    expect((await home(stub)).code).toBe(EXIT.ok);

    expect(reads(stub).sort()).toEqual(['/api/v1/home/activity', '/api/v1/home/needs-you']);
  });

  it('takes --since 1d', async () => {
    const stub = routes();

    expect((await home(stub, '--since', '1d')).code).toBe(EXIT.ok);

    expect(reads(stub)).toContain('/api/v1/home/activity?since=1d');
  });

  it('refuses a period the server does not have, and reads nothing', async () => {
    const stub = routes();

    const result = await home(stub, '--since', '2w');

    expect(result.code).toBe(EXIT.usage);
    expect(result.stderr).toContain("--since takes 1d, 7d, 30d, not '2w'");
    expect(reads(stub)).toHaveLength(0);
  });

  it('refuses a --project this token cannot see, and reads nothing', async () => {
    const stub = routes();

    const result = await home(stub, '--project', 'NOPE');

    expect(result.code).not.toBe(EXIT.ok);
    expect(result.stderr).toContain("No project 'NOPE' is visible");
    expect(reads(stub)).toHaveLength(0);
  });

  it.each([
    [401, EXIT.unauthenticated],
    [404, EXIT.notFound],
    [503, EXIT.unavailable],
  ])('exits on a %i from one read with its own code, and prints no list', async (status, code) => {
    const stub = routes({
      'GET /home/activity': { status, body: { type: 'about:blank', title: 'Refused', status, detail: 'No.' } },
    });

    const result = await home(stub);

    expect(result.code).toBe(code);
    expect(result.stdout).toBe('');
    expect(result.stderr).not.toBe('');
  });

  it('prints both answers verbatim with --json', async () => {
    const waiting = needsYou({ items: [needsYouItem()], total: 1 });
    const activity = homeActivity({ done: [doneItem()], doneTotal: 1, aiRunning: 2 });
    const stub = routes({
      'GET /home/needs-you': { status: 200, body: waiting },
      'GET /home/activity': { status: 200, body: activity },
    });

    const result = await home(stub, '--json');

    expect(JSON.parse(result.stdout)).toEqual({ needsYou: waiting, activity });
  });

  it('says so when nothing waits and nothing was done', async () => {
    const result = await home(routes());

    expect(result.stdout).toContain('Waiting on you (0):\n(none)');
    expect(result.stdout).toContain('Open to anyone (0):\n(none)');
    expect(result.stdout).toContain('Done since 2026-08-02 00:00 UTC (0):\n(none)');
    expect(result.stdout).not.toContain('Only the');
  });

  it('says how much the server held back', async () => {
    const stub = routes({
      'GET /home/needs-you': { status: 200, body: needsYou({ items: [needsYouItem()], total: 201 }) },
      'GET /home/activity': { status: 200, body: homeActivity({ done: [doneItem()], doneTotal: 240 }) },
    });

    const result = await home(stub);

    expect(result.stdout).toContain('Only the 1 oldest of 201 waiting items are listed.');
    expect(result.stdout).toContain('Only the 1 newest of 240 are listed.');
  });

  it('prints why AI waits and how many wait, and a dash where there is no issue', async () => {
    const stub = routes({
      'GET /home/needs-you': {
        status: 200,
        body: needsYou({
          items: [needsYouItem({
            kind: 'AI_WAITING', owner: 'ANYONE', count: 3, waitingReason: 'BUDGET_SPENT',
            issueKey: null, releaseId: null, title: 'Jobs waiting',
          })],
          total: 1,
        }),
      },
    });

    const result = await home(stub);

    expect(lineWith(result.stdout, 'Jobs waiting')).toMatch(/AI waiting: budget spent \(3\)\s+—\s+Jobs waiting$/);
  });

  it.each([
    ['a person', homeActor({ kind: 'PERSON', user: userRef({ displayName: 'Nora' }) }), / Nora /],
    ['a person no longer known', homeActor({ kind: 'PERSON', user: null }), / — /],
    ['an assistant', homeActor({ kind: 'ASSISTANT', user: userRef({ displayName: 'Nora' }) }), /Nora \(assistant\)/],
    ['the server agent', homeActor({ kind: 'SERVER_AGENT', user: null }), /server agent/],
    ['a pull request', homeActor({ kind: 'PULL_REQUEST', user: null }), /pull request/],
  ])('names who did it: %s', async (_, by, printed) => {
    const stub = routes({
      'GET /home/activity': {
        status: 200,
        body: homeActivity({ done: [doneItem({ by, title: 'The line' })], doneTotal: 1 }),
      },
    });

    const result = await home(stub);

    expect(lineWith(result.stdout, 'The line')).toMatch(printed);
  });

  it('marks what was done with AI', async () => {
    const stub = routes({
      'GET /home/activity': {
        status: 200,
        body: homeActivity({
          done: [doneItem({ title: 'With help', withAi: true }), doneItem({ title: 'By hand' })],
          doneTotal: 2,
        }),
      },
    });

    const result = await home(stub);

    expect(lineWith(result.stdout, 'With help')).toContain('issue done, with AI');
    expect(lineWith(result.stdout, 'By hand')).not.toContain('with AI');
  });

  it('keeps a title\'s escape sequences and line breaks off the terminal', async () => {
    const title = 'Card\u001b[2J limit\nWaiting on you (0):';
    const stub = routes({
      'GET /home/needs-you': { status: 200, body: needsYou({ items: [needsYouItem({ title })], total: 1 }) },
    });

    const result = await home(stub);

    expect(result.stdout).not.toContain('\u001b');
    expect(lineWith(result.stdout, 'Card')).toContain('limit Waiting on you (0):');
  });
});
