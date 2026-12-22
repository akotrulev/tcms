import { describe, expect, it } from 'vitest';

import { dimension } from '../test/fixtures.js';
import { sortingValueToSet } from './sorting.js';

const value = (id: string, name: string, path = name) => ({ id, parentId: null, name, path, color: null });

const CLASSIFICATION = [
  dimension({
    key: 'area',
    values: [
      value('a-1', 'Payments'),
      value('a-2', 'Refunds', 'Payments.Refunds'),
      value('a-3', 'Refunds', 'Checkout.Refunds'),
    ],
  }),
  dimension({ key: 'audience', values: [value('u-1', 'None')] }),
];

describe('sortingValueToSet', () => {
  it('answers the id of a name, whatever its case and padding', () => {
    expect(sortingValueToSet(CLASSIFICATION, 'area', ' payments ')).toBe('a-1');
  });

  it('takes a path where a name is shared', () => {
    expect(sortingValueToSet(CLASSIFICATION, 'area', 'checkout.refunds')).toBe('a-3');
  });

  it('refuses a shared name with the paths', () => {
    expect(() => sortingValueToSet(CLASSIFICATION, 'area', 'Refunds'))
      .toThrow('Payments.Refunds, Checkout.Refunds');
  });

  it('clears on null and on `none`', () => {
    expect(sortingValueToSet(CLASSIFICATION, 'area', null)).toBeNull();
    expect(sortingValueToSet(CLASSIFICATION, 'area', 'none')).toBeNull();
  });

  it('prefers a value called None over clearing', () => {
    expect(sortingValueToSet(CLASSIFICATION, 'audience', 'none')).toBe('u-1');
  });

  it('refuses an unknown name with the list, and says so when there is no list', () => {
    expect(() => sortingValueToSet(CLASSIFICATION, 'area', 'Billing')).toThrow('Payments, Refunds, Refunds');
    expect(() => sortingValueToSet([], 'audience', 'Internal')).toThrow('(none)');
  });
});
