/**
 * The pure half of plan 037 T1: which column a stack may be named on, when a move ended done and
 * in no release, and the bounds of a block reason. Both adapters' tests go through these; this file
 * pins the rules without a transport.
 */
import { describe, expect, it } from 'vitest';

import {
  boardColumn,
  boardIssueCard,
  cardMoveResult,
  issueStatus,
  stack,
} from '../test/fixtures.js';
import {
  MAX_BLOCK_REASON,
  blockReasonOf,
  blockedSentence,
  isReleaseColumn,
  movedDoneWithoutRelease,
  noReleaseSentence,
  stackForMove,
} from './boardMove.js';

const DONE = issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' });
const IN_RELEASE = boardColumn({ id: 'bc-4', name: 'In release', statuses: [DONE], defaultStatusId: 'is-4' });
const TO_DO = boardColumn({ id: 'bc-1', name: 'To do' });

describe('isReleaseColumn', () => {
  it('is the column whose DEFAULT status holds the DONE role', () => {
    expect(isReleaseColumn(IN_RELEASE)).toBe(true);
    expect(isReleaseColumn(TO_DO)).toBe(false);
  });

  it('is not a column that merely claims a DONE-role status beside a default that is not one', () => {
    const working = issueStatus({ id: 'is-2', name: 'Working', role: 'WORKING' });
    const mixed = boardColumn({ statuses: [working, DONE], defaultStatusId: 'is-2' });
    expect(isReleaseColumn(mixed)).toBe(false);
  });
});

describe('stackForMove', () => {
  const stacks = [stack(), stack({ id: 'st-2', name: 'Legacy', archivedAt: '2026-01-01T00:00:00Z', openRelease: null })];

  it('resolves a name, case-insensitively, to the id and name', () => {
    expect(stackForMove(IN_RELEASE, stacks, 'backend')).toEqual({ id: 'st-1', name: 'Backend' });
  });

  it('refuses a column that is not the release column, before it looks at the name', () => {
    expect(() => stackForMove(TO_DO, stacks, 'nonsense')).toThrow(/'To do' is not that column/);
  });

  it.each([['none'], [' None '], [null]])('refuses %s: a move cannot clear a stack', (wanted) => {
    expect(() => stackForMove(IN_RELEASE, stacks, wanted)).toThrow(/cannot clear a stack/);
  });

  it('refuses an unknown stack with the list, and an archived one with the active ones', () => {
    expect(() => stackForMove(IN_RELEASE, stacks, 'Mobile')).toThrow(/No stack 'Mobile'.*Backend, Legacy/);
    expect(() => stackForMove(IN_RELEASE, stacks, 'Legacy')).toThrow(/archived.*Backend/);
  });
});

describe('movedDoneWithoutRelease', () => {
  const done = (card: Parameters<typeof boardIssueCard>[0]) =>
    cardMoveResult({ card: boardIssueCard({ status: DONE, ...card }) });

  it('is true for a done card with no stack and no release version', () => {
    expect(movedDoneWithoutRelease(done({}))).toBe(true);
  });

  it('is false once the card has a stack, a release, or is not done', () => {
    expect(movedDoneWithoutRelease(done({ stack: { id: 'st-1', name: 'Backend' } }))).toBe(false);
    expect(movedDoneWithoutRelease(done({ releaseVersion: '2.4', releaseState: 'IN' }))).toBe(false);
    expect(movedDoneWithoutRelease(cardMoveResult())).toBe(false);
  });
});

describe('noReleaseSentence', () => {
  it('names the issue, says nothing was guessed, and ends with the surface\'s own remedy', () => {
    const sentence = noReleaseSentence('ACME-124', 'tcms issue edit ACME-124 --stack NAME --release in');
    expect(sentence).toMatch(/^ACME-124 is done but in no release/);
    expect(sentence).toContain('nothing was guessed');
    expect(sentence.endsWith('tcms issue edit ACME-124 --stack NAME --release in')).toBe(true);
  });
});

describe('blockReasonOf', () => {
  it('trims, and takes 1 to 500 characters', () => {
    expect(blockReasonOf('  waiting  ')).toBe('waiting');
    expect(blockReasonOf('x')).toBe('x');
    expect(blockReasonOf('y'.repeat(MAX_BLOCK_REASON))).toHaveLength(MAX_BLOCK_REASON);
  });

  it.each([[undefined], [''], ['   ']])('refuses %j', (value) => {
    expect(() => blockReasonOf(value)).toThrow(/needs a reason/);
  });

  it('refuses 501 characters, saying how many it got', () => {
    expect(() => blockReasonOf('z'.repeat(MAX_BLOCK_REASON + 1))).toThrow(/501 characters/);
  });
});

describe('blockedSentence', () => {
  it('says not blocked for null, and the reason with the date and the person otherwise', () => {
    expect(blockedSentence(null)).toBe('(not blocked)');
    expect(blockedSentence({
      reason: 'Waiting', since: '2026-12-21T09:30:00Z',
      by: { id: 'u-1', displayName: 'Dana Ops', email: 'd@acme.test' },
    })).toBe('Waiting (since 2026-12-21 by Dana Ops)');
    expect(blockedSentence({ reason: 'Waiting', since: '2026-12-21T09:30:00Z', by: null }))
      .toBe('Waiting (since 2026-12-21)');
  });
});
