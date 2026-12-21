import { describe, expect, it } from 'vitest';

import { mergeWaitingCell, mergeWaitingSentence, pullRequestKind } from './pullRequests.js';

describe('pull request words (038)', () => {
  it('says each reason as something a person can act on, and null as not waiting', () => {
    expect(mergeWaitingSentence('NEEDS_STACK')).toMatch(/no usable stack/);
    expect(mergeWaitingSentence('NEEDS_SECOND_PERSON')).toMatch(/someone else has to approve/);
    expect(mergeWaitingSentence('MOVE_NOT_ALLOWED')).toMatch(/no move to Done/);
    expect(mergeWaitingSentence(null)).toBe('(not waiting)');
  });

  it('makes a short cell of each reason, and a dash of none', () => {
    expect(mergeWaitingCell('NEEDS_STACK')).toBe('merged — needs a stack');
    expect(mergeWaitingCell('NEEDS_SECOND_PERSON')).toBe('merged — needs a second person');
    expect(mergeWaitingCell('MOVE_NOT_ALLOWED')).toBe('merged — move not allowed');
    expect(mergeWaitingCell(null)).toBe('—');
  });

  it('names a link as delivering or mentioning', () => {
    expect(pullRequestKind({ delivers: true })).toBe('delivers');
    expect(pullRequestKind({ delivers: false })).toBe('mentions');
  });
});
