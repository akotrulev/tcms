/**
 * The branches of `tcms issue refinement` (plan 048 T1) beside the acceptance tests, which hold the
 * paths through: what is left out when a member is empty, other people's text, and refusals.
 */
import { describe, expect, it } from 'vitest';

import {
  refinement,
  refinementItem,
  refinementNeed,
  refinementRound,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PATH = '/issues/ACME-124/refinement';
const ITEM = 'a8000000-0000-4000-8000-000000000011';
const PROPOSAL = 'a8000000-0000-4000-8000-000000000001';

function stubFor(answer: Answer): Api {
  return api({ 'GET /projects': { status: 200, body: [PROJECT] }, [`GET ${PATH}`]: answer });
}

async function show(body: Answer['body']): Promise<string> {
  const out = recorder();
  const stub = stubFor({ status: 200, body });
  expect(await mainWith(['issue', 'refinement', 'ACME-124'], out, stub.fetch), out.stderr).toBe(EXIT.ok);
  return out.stdout;
}

function round(overrides: Parameters<typeof refinementRound>[0] = {}) {
  return refinementRound({ proposalId: PROPOSAL, ...overrides });
}

describe('tcms issue refinement', () => {
  it('leaves out what a round without items, summary, author or decisions does not hold', async () => {
    const printed = await show(refinement({ latest: round({ createdBy: null }) }));

    expect(printed).toContain('Round 1, filed ');
    expect(printed).not.toContain(' by ');
    expect(printed).not.toContain('with an API token');
    expect(printed).toContain('Nothing waits for review.');
    expect(printed).toContain('Decided: 0 accepted, 0 rejected');
    expect(printed).not.toContain('Questions:');
    expect(printed).not.toContain('Rejected:');
  });

  it('names who filed a round and that it came from a token', async () => {
    const printed = await show(refinement({
      latest: round({ createdBy: userRef({ displayName: 'Mara Manager' }), byAssistant: true }),
    }));

    expect(printed).toMatch(/Round 1, filed .+ by Mara Manager, with an API token/);
  });

  it('says why nothing can be proposed for an issue never refined that cannot be', async () => {
    const printed = await show(refinement({ refinable: false, blockedBy: 'DONE' }));

    expect(printed).toContain('Cannot be refined: it is done.');
    expect(printed).toContain('Nothing has been proposed for this issue.');
    expect(printed).not.toContain('can still be rejected');
  });

  it('says what waits can still be rejected only when something waits', async () => {
    const blocked = { refinable: false, blockedBy: 'RELEASE_FROZEN' as const, latest: round() };

    expect(await show(refinement(blocked))).not.toContain('can still be rejected');
    expect(await show(refinement({ ...blocked, waiting: [refinementItem({ id: ITEM })] })))
      .toContain('What waits can still be rejected, in the web app.');
  });

  it('prints a proposed issue with no type, stack or criteria, and a need of another proposal', async () => {
    const printed = await show(refinement({
      latest: round(),
      waiting: [refinementItem({
        id: ITEM,
        kind: 'ISSUE',
        title: 'Show the session list',
        needs: [refinementNeed({
          itemId: 'a8000000-0000-4000-8000-000000000012',
          issueKey: null,
          title: 'Add the endpoint',
        })],
      })],
    }));

    expect(printed).toContain('  1. Issue: Show the session list\n     Needs: Add the endpoint\n');
    expect(printed).not.toContain('Criteria:');
    expect(printed).not.toContain('[');
  });

  it('keeps other people\'s text in its place and free of control characters', async () => {
    const printed = await show(refinement({
      latest: round({ summary: 'First\u001b[2J\nSecond', questions: ['Why\n\u0007now?'] }),
      waiting: [refinementItem({
        id: ITEM,
        kind: 'ISSUE',
        title: 'Title\nDecided: 99 accepted',
        description: 'One.\n\nWaiting for review (9):',
      })],
      rejectedCount: 1,
      rejected: ['Old\u001b]0;x\u0007 idea'],
    }));

    // oxlint-disable-next-line no-control-regex -- their absence is what is asserted
    expect(printed).not.toMatch(/[\u0000-\u0009\u000b-\u001f\u007f-\u009f]/);
    expect(printed).toContain('  First[2J\n  Second');
    expect(printed).toContain('Title Decided: 99 accepted');
    expect(printed).toContain('       One.\n\n       Waiting for review (9):');
    expect(printed).toContain('  1. Why now?');
  });

  it('asks which issue when none is named', async () => {
    const out = recorder();
    const stub = stubFor({ status: 200, body: refinement() });

    expect(await mainWith(['issue', 'refinement'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('Which issue?');
    expect(stub.sent.filter((request) => request.path.endsWith(PATH))).toHaveLength(0);
  });

  it('exits "not found" for an issue it cannot see', async () => {
    const out = recorder();
    const stub = stubFor({
      status: 404,
      body: { type: 'not-found', title: 'Refused', status: 404, detail: 'Not found.' },
    });

    expect(await mainWith(['issue', 'refinement', 'ACME-124'], out, stub.fetch)).toBe(EXIT.notFound);
    expect(out.stdout).toBe('');
  });
});
