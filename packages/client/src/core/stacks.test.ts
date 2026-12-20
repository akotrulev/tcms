import { describe, expect, it } from 'vitest';

import { TcmsClientError } from '../errors.js';
import { releaseSummary, stack } from '../test/fixtures.js';
import {
  RELEASE_WORDS,
  clearsStack,
  releaseOfStack,
  releasePlanFor,
  releaseWordOf,
  stackNamed,
  stackToSet,
} from './stacks.js';

const BACKEND = stack();
const FRONTEND = stack({ id: 'st-2', name: 'Frontend', position: 1 });
const LEGACY = stack({
  id: 'st-3', name: 'Legacy', position: 2, archivedAt: '2026-01-01T00:00:00Z', openRelease: null,
});

describe('stackNamed', () => {
  it('matches a name case-insensitively and an id exactly', () => {
    expect(stackNamed([BACKEND, FRONTEND], ' backend ')).toBe(BACKEND);
    expect(stackNamed([BACKEND, FRONTEND], 'st-2')).toBe(FRONTEND);
  });

  it('refuses an unknown name, listing what the project has', () => {
    expect(() => stackNamed([BACKEND, FRONTEND], 'Mobile'))
      .toThrow("No stack 'Mobile' in this project. It has: Backend, Frontend.");
  });

  it('says how to get a stack when the project has none', () => {
    expect(() => stackNamed([], 'Backend')).toThrow(/tcms stack add/);
  });

  it('refuses with the core error, which both adapters map to invalid_input', () => {
    expect(() => stackNamed([], 'x')).toThrow(TcmsClientError);
  });
});

describe('stackToSet', () => {
  it('is null for null and for `none` in any case, with no lookup', () => {
    expect(stackToSet([], null)).toBe(null);
    expect(stackToSet([], ' NONE ')).toBe(null);
    expect(clearsStack('None')).toBe(true);
    expect(clearsStack(null)).toBe(true);
    expect(clearsStack('Backend')).toBe(false);
  });

  it('returns the id and name of an active stack', () => {
    expect(stackToSet([BACKEND], 'backend')).toEqual({ id: 'st-1', name: 'Backend' });
  });

  it('refuses an archived stack, naming the active ones', () => {
    expect(() => stackToSet([BACKEND, LEGACY], 'Legacy'))
      .toThrow("Stack 'Legacy' is archived and cannot be set on an issue. The active stacks are: Backend.");
  });
});

describe('releaseOfStack', () => {
  const open = releaseSummary({ id: 'rl-1', version: '2.4', status: 'OPEN' });
  const cut = releaseSummary({ id: 'rl-0', version: '2.3.0-RC1', status: 'CUT' });
  const other = releaseSummary({ id: 'rl-9', stackId: 'st-2', version: '2.4' });

  it('defaults to the stack\'s open release, ignoring another stack\'s of the same version', () => {
    expect(releaseOfStack(BACKEND, [other, cut, open], undefined)).toBe(open);
  });

  it('names a release by version case-insensitively, or by id', () => {
    expect(releaseOfStack(BACKEND, [open, cut], '2.3.0-rc1')).toBe(cut);
    expect(releaseOfStack(BACKEND, [open, cut], 'rl-0')).toBe(cut);
  });

  it('does not find a version that only another stack has', () => {
    expect(() => releaseOfStack(FRONTEND, [open, other], '2.3.0-RC1'))
      .toThrow("No release '2.3.0-RC1' in stack 'Frontend'. It has: 2.4.");
  });

  it('refuses an unknown version, listing the stack\'s', () => {
    expect(() => releaseOfStack(BACKEND, [open, cut], '9.9'))
      .toThrow("No release '9.9' in stack 'Backend'. It has: 2.4, 2.3.0-RC1.");
  });

  it('says a stack with no open release is archived, and lists what it has', () => {
    expect(() => releaseOfStack(LEGACY, [releaseSummary({ stackId: 'st-3', version: '1.9', status: 'CLOSED' })], undefined))
      .toThrow(/has no open release \(it is archived\). Name a version: 1\.9\./);
    expect(() => releaseOfStack(LEGACY, [], undefined)).toThrow(/none — it has no releases/);
    expect(() => releaseOfStack(LEGACY, [], '1.0')).toThrow('It has: (none).');
  });
});

describe('the release words', () => {
  it('takes the three words in any case, and null as none', () => {
    expect(RELEASE_WORDS).toEqual(['target', 'in', 'none']);
    expect(releaseWordOf(' Target ')).toBe('target');
    expect(releaseWordOf('IN')).toBe('in');
    expect(releaseWordOf(null)).toBe('none');
  });

  it('refuses a version, naming the three words and saying no version is named', () => {
    expect(() => releaseWordOf('2.4')).toThrow(/target, in, none.*never named|not named/);
  });

  it('spells target as TARGET then exclude, in as include alone, none as NONE', () => {
    expect(releasePlanFor('target')).toEqual({ intent: 'TARGET', include: false, exclude: true });
    expect(releasePlanFor('in')).toEqual({ intent: undefined, include: true, exclude: false });
    expect(releasePlanFor('none')).toEqual({ intent: 'NONE', include: false, exclude: false });
  });
});
