/**
 * Acceptance tests for story refinement proposals on the command line — AC22's command-line half of
 * `docs/specs/2026-12-20-story-refinement-design.md` (and `## API surface`, "Consumers"), rows TP-062
 * and TP-066 of `docs/test-plans/048-story-refinement-proposals.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies and texts are
 * literals. No label of the printed answer is fixed here beyond the spec's own words: what it holds,
 * and that a count stands beside "accepted" or "rejected".
 */
import { describe, expect, it } from 'vitest';

import {
  issueType,
  refinement,
  refinementItem,
  refinementNeed,
  refinementRound,
  stackRef,
  userRef,
} from '../../client/src/test/fixtures.js';
import { COMMANDS } from './commands.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PATH = '/issues/ACME-124/refinement';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });

/** A second round: a criterion and a sub-task wait, two questions are open, both kinds were decided. */
const WAITING = refinement({
  latest: refinementRound({
    proposalId: 'a8000000-0000-4000-8000-000000000001',
    round: 2,
    summary: 'Sessions end on every device.',
    questions: ['How long does a session last?', 'Does a password change sign everyone out?'],
    createdBy: MARA,
    byAssistant: true,
  }),
  waiting: [
    refinementItem({ id: 'a8000000-0000-4000-8000-000000000011', title: 'The session list shows every device' }),
    refinementItem({
      id: 'a8000000-0000-4000-8000-000000000012',
      kind: 'ISSUE',
      title: 'Revoke one session from the API',
      description: 'One endpoint per session.',
      type: issueType({ id: 'a8000000-0000-4000-8000-0000000000a1', name: 'Sub-task', level: 'TASK' }),
      stack: stackRef({ name: 'Backend' }),
      criteria: ['A revoked session answers 401'],
      needs: [refinementNeed({ itemId: null, issueKey: 'ACME-125', title: 'Add the sign-out button' })],
    }),
  ],
  acceptedCount: 41,
  rejectedCount: 37,
  rejected: ['Sign in with a fingerprint', 'Remember the browser for a year'],
});

function stubFor(body: Answer['body']): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    [`GET ${PATH}`]: { status: 200, body },
  });
}

/** Runs `tcms issue refinement ACME-124` over `body` and checks that it read once and wrote nothing. */
async function show(body: Answer['body'], ...flags: string[]): Promise<string> {
  const stub = stubFor(body);
  const out = recorder();
  expect(await mainWith(['issue', 'refinement', 'ACME-124', ...flags], out, stub.fetch), out.stderr).toBe(EXIT.ok);
  expect(stub.sent.filter((request) => request.path.endsWith(PATH))).toHaveLength(1);
  expect(stub.sent.filter((request) => request.method !== 'GET')).toHaveLength(0);
  return out.stdout;
}

/** `count` beside `word` on one line, in either order. */
function counted(word: string, count: number): RegExp {
  return new RegExp(`\\b${String(count)}\\b[^\\n\\d]{0,20}${word}|${word}[^\\n\\d,;]{0,20}\\b${String(count)}\\b`, 'i');
}

/* Narrow on purpose: "nothing is added until a person accepts the proposal" says something else. */
const NOTHING_PROPOSED =
  /nothing (has |was |is )?(been |yet )?propos|\bno (refinement )?proposals?\b|never (been )?propos|\bnot (yet )?been propos/i;

describe('tcms issue refinement (story refinement design)', () => {
  it('AC22 TP-062: prints the waiting items, the questions and what was decided', async () => {
    const printed = await show(WAITING);

    for (const text of [
      'Sessions end on every device.',
      'The session list shows every device',
      'Revoke one session from the API',
      'Sub-task',
      'Backend',
      'A revoked session answers 401',
      'ACME-125',
      'How long does a session last?',
      'Does a password change sign everyone out?',
      'Sign in with a fingerprint',
      'Remember the browser for a year',
    ]) {
      expect(printed).toContain(text);
    }
    expect(printed).toMatch(counted('accepted', 41));
    expect(printed).toMatch(counted('rejected', 37));
    expect(printed).not.toMatch(NOTHING_PROPOSED);
    expect(printed).not.toMatch(/frozen|cannot be refined|not refinable/i);
  });

  it('AC22 TP-062: says why an issue cannot be refined, and still lists what waits', async () => {
    const title = 'The session list shows every device';
    const reasons = [
      ['NOT_REFINABLE', /\b(not|cannot|can't|never)\b[^\n]*refin|refin[^\n]*\b(not|never)\b|NOT_REFINABLE/i],
      ['DONE', /\bdone\b/i],
      ['RELEASE_FROZEN', /frozen|\bcut\b|\bclosed\b/i],
    ] as const;
    const answers: string[] = [];

    for (const [blockedBy, says] of reasons) {
      const printed = await show(
        refinement({
          refinable: false,
          blockedBy,
          latest: refinementRound({ proposalId: 'a8000000-0000-4000-8000-000000000001' }),
          waiting: [refinementItem({ id: 'a8000000-0000-4000-8000-000000000011', title })],
        }),
      );

      expect(printed, blockedBy).toContain(title);
      expect(printed, blockedBy).toMatch(says);
      answers.push(printed);
    }

    expect(new Set(answers).size, 'each reason reads differently').toBe(3);
  });

  it('AC22 TP-062: says that nothing was proposed for an issue never refined', async () => {
    const printed = await show(refinement());

    expect(printed).toMatch(NOTHING_PROPOSED);
  });

  it('AC22 TP-062: --json prints the response as served', async () => {
    const printed = await show(WAITING, '--json');

    expect(JSON.parse(printed)).toEqual(WAITING);
  });

  it('AC5 AC6 TP-066: the one refinement command reads, and none accepts, rejects or asks', async () => {
    const commands = COMMANDS.filter((command) => /refine/i.test(command.name));

    expect(commands.map((command) => command.name)).toEqual(['issue refinement']);
    expect(commands[0]?.write).toBeUndefined();

    for (const verb of ['accept', 'reject', 'request', 'ask']) {
      const stub = stubFor(WAITING);

      await mainWith(['issue', 'refinement', verb, 'ACME-124'], recorder(), stub.fetch);

      expect(stub.sent.filter((request) => request.method !== 'GET'), verb).toHaveLength(0);
    }
  });
});
