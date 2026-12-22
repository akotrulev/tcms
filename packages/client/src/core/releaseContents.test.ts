import { describe, expect, it } from 'vitest';

import { releaseArea, releaseContents, releaseIssue, userRef } from '../test/fixtures.js';
import { groupContents, releaseAreaAt, releaseAreaBody, releaseOwnerToSet } from './releaseContents.js';

const value = (id: string, name: string) => ({ id, parentId: null, name, path: name, color: null });

const ana = userRef();
const ben = userRef({ id: '00000000-0000-4000-8000-000000000002', displayName: 'Ben Tester', email: 'ben@acme.test' });

const SHOP = releaseContents({
  audiences: [value('u-shoppers', 'Shoppers'), value('u-staff', 'Staff'), value('u-unused', 'Partners')],
  areas: [value('a-checkout', 'Checkout'), value('a-search', 'Search')],
  releaseAreas: [
    releaseArea({ areaId: 'a-checkout', part: 1, name: 'Card flows', owner: ana }),
    releaseArea({ areaId: 'a-checkout', part: 3 }),
  ],
  issues: [
    releaseIssue({ key: 'SHP-1', audienceId: 'u-shoppers', areaId: 'a-checkout', part: 2 }),
    releaseIssue({ key: 'SHP-2', audienceId: 'u-shoppers', areaId: 'a-checkout', part: 1 }),
    releaseIssue({ key: 'SHP-3', audienceId: 'u-shoppers', areaId: null }),
    releaseIssue({ key: 'SHP-4', audienceId: 'u-staff', areaId: 'a-search' }),
    releaseIssue({ key: 'SHP-5', audienceId: null, areaId: 'a-gone' }),
  ],
});

describe('groupContents', () => {
  it('lists audiences in the answer order, "No audience" last and an empty one not at all', () => {
    expect(groupContents(SHOP).map((audience) => [audience.audience, audience.issueCount])).toEqual([
      ['Shoppers', 3],
      ['Staff', 1],
      [null, 1],
    ]);
  });

  it('orders an audience by area then part, with "No area" last', () => {
    expect(groupContents(SHOP)[0]!.groups.map((group) => [group.area, group.part, group.issues[0]!.key])).toEqual([
      ['Checkout', 1, 'SHP-2'],
      ['Checkout', 2, 'SHP-1'],
      [null, 1, 'SHP-3'],
    ]);
  });

  it('counts parts to the highest number, a part left empty included', () => {
    expect(groupContents(SHOP)[0]!.groups[0]!.parts).toBe(3);
  });

  it('gives a part its name and owner, and a part with no row neither', () => {
    expect(groupContents(SHOP)[0]!.groups.slice(0, 2).map((group) => [group.name, group.owner])).toEqual([
      ['Card flows', ana],
      [null, null],
    ]);
  });

  it('puts an issue whose area the answer does not name under "No area"', () => {
    expect(groupContents(SHOP)[2]!.groups.map((group) => group.areaId)).toEqual([null]);
  });

  it('answers nothing for a release with no issues', () => {
    expect(groupContents(releaseContents())).toEqual([]);
  });
});

describe('releaseAreaBody', () => {
  const current = releaseAreaAt(SHOP, 'a-checkout', 1);

  it('keeps the owner and name the caller did not change', () => {
    expect(releaseAreaBody(current, 'a-checkout', 1, {})).toEqual({
      areaId: 'a-checkout',
      part: 1,
      ownerId: ana.id,
      name: 'Card flows',
    });
  });

  it('clears what the caller sets to null', () => {
    expect(releaseAreaBody(current, 'a-checkout', 1, { ownerId: null, name: null })).toEqual({
      areaId: 'a-checkout',
      part: 1,
      ownerId: null,
      name: null,
    });
  });

  it('has nothing to keep for an area with no row', () => {
    expect(releaseAreaBody(undefined, null, 1, {})).toEqual({ areaId: null, part: 1, ownerId: null, name: null });
  });
});

describe('releaseOwnerToSet', () => {
  const members = [ana, ben];

  it.each([
    ['a display name', ' ben tester '],
    ['an email', 'BEN@acme.test'],
    ['a user id', ben.id],
  ])('answers the id of %s', (_what, wanted) => {
    expect(releaseOwnerToSet(members, wanted)).toBe(ben.id);
  });

  it.each([[null], ['none'], ['  ']])('clears the owner for %j', (wanted) => {
    expect(releaseOwnerToSet(members, wanted)).toBeNull();
  });

  it('passes an id outside the list through for the server to judge', () => {
    expect(releaseOwnerToSet(members, '00000000-0000-4000-8000-0000000000ff')).toBe(
      '00000000-0000-4000-8000-0000000000ff',
    );
  });

  it('refuses a name two members share, naming their emails', () => {
    const twin = userRef({ id: 'u-twin', email: 'ana.two@acme.test' });

    expect(() => releaseOwnerToSet([ana, twin], 'Ana Engineer')).toThrow('ana@acme.test, ana.two@acme.test');
  });

  it('refuses a name nobody on the project has, listing who is', () => {
    expect(() => releaseOwnerToSet(members, 'Cleo')).toThrow('It has: Ana Engineer, Ben Tester.');
  });

  it('says so when the project has nobody', () => {
    expect(() => releaseOwnerToSet([], 'Cleo')).toThrow('(nobody)');
  });
});
