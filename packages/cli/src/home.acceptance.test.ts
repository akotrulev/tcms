/**
 * Acceptance tests for Home on the command line — AC25 of
 * `docs/specs/2026-12-20-what-happened-design.md` (and `## API surface`, "Consumers":
 * `tcms home`), row TP-105 of `docs/test-plans/049-what-happened.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected values are literals.
 * How a line is laid out is left to the command: what is asserted is what is printed, in which
 * order, and what each read is asked.
 */
import { describe, expect, it } from 'vitest';

import {
  doneItem,
  homeActivity,
  needsYou,
  needsYouItem,
  project,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Api } from './test/harness.js';

const OPS = 'a4000000-0000-4000-8000-000000000049';

/**
 * Two projects, so that nothing narrows a read unless `--project` says so. The server lists needs-you
 * oldest first, and the item open to anyone is the oldest, so that printing yours first is the
 * command's own doing.
 */
function routes(): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT, project({ id: OPS, key: 'OPS', name: 'Operations' })] },
    'GET /home/needs-you': {
      status: 200,
      body: needsYou({
        items: [
          needsYouItem({
            kind: 'ISSUE_BLOCKED', owner: 'ANYONE', since: '2026-12-18T09:00:00Z',
            issueKey: 'OLB-3', title: 'Receipt prints twice', releaseId: null,
          }),
          needsYouItem({
            kind: 'VERDICT_FAILED', owner: 'YOU', since: '2026-12-19T09:00:00Z',
            issueKey: 'OLB-4', title: 'Card limit ignores pending payments',
          }),
          needsYouItem({
            kind: 'RETEST', owner: 'YOU', since: '2026-12-20T09:00:00Z',
            issueKey: 'OLB-1', title: 'Refund total drifts by a cent',
          }),
        ],
        total: 3,
      }),
    },
    'GET /home/activity': {
      status: 200,
      body: homeActivity({
        from: '2026-12-17T00:00:00Z',
        to: '2026-12-23T12:00:00Z',
        done: [
          doneItem({ at: '2026-12-22T15:00:00Z', issueKey: 'OLB-5', title: 'Statement export keeps the sign' }),
          doneItem({
            kind: 'RELEASE_CUT', at: '2026-12-21T10:00:00Z', issueKey: null,
            releaseId: 'a4000000-0000-4000-8000-000000000050', title: 'Backend 7.3',
          }),
        ],
        doneTotal: 2,
      }),
    },
  });
}

/** The query of each request made to one of Home's reads. */
function asked(stub: Api, read: 'needs-you' | 'activity'): URLSearchParams[] {
  return stub.urls
    .map((each) => new URL(each, 'https://tcms.example.com'))
    .filter((url) => url.pathname.endsWith(`/home/${read}`))
    .map((url) => url.searchParams);
}

/** Where `held` is printed; a test fails when it is not. */
function at(text: string, held: string): number {
  const found = text.indexOf(held);
  expect(found, `'${held}' is not printed in:\n${text}`).toBeGreaterThanOrEqual(0);
  return found;
}

describe('AC25 TP-105: tcms home', () => {
  it('prints what needs me, yours before open, and then what was done', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['home'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    const yours = [at(out.stdout, 'Card limit ignores pending payments'), at(out.stdout, 'Refund total drifts by a cent')];
    const open = at(out.stdout, 'Receipt prints twice');
    const done = [at(out.stdout, 'Statement export keeps the sign'), at(out.stdout, 'Backend 7.3')];

    expect(Math.max(...yours), out.stdout).toBeLessThan(open);
    expect(Math.min(...done), out.stdout).toBeGreaterThan(open);
    for (const key of ['OLB-4', 'OLB-1', 'OLB-3', 'OLB-5']) at(out.stdout, key);

    expect(asked(stub, 'needs-you')).toHaveLength(1);
    expect(asked(stub, 'activity')).toHaveLength(1);
    expect(asked(stub, 'needs-you')[0]?.get('projectId')).toBeNull();
    expect(asked(stub, 'activity')[0]?.get('projectId')).toBeNull();
    expect(stub.sent.filter((request) => request.method !== 'GET')).toHaveLength(0);
  });

  it('narrows both reads with --project KEY', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['home', '--project', 'OPS'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    expect(asked(stub, 'needs-you').map((query) => query.get('projectId'))).toEqual([OPS]);
    expect(asked(stub, 'activity').map((query) => query.get('projectId'))).toEqual([OPS]);
  });

  it('sends the period with --since', async () => {
    for (const period of ['7d', '30d']) {
      const out = recorder();
      const stub = routes();

      expect(await mainWith(['home', '--since', period], out, stub.fetch), out.stderr).toBe(EXIT.ok);

      expect(asked(stub, 'activity').map((query) => query.get('since'))).toEqual([period]);
      // What waits on the reader has no period.
      expect(asked(stub, 'needs-you').map((query) => query.get('since'))).toEqual([null]);
    }
  });
});
