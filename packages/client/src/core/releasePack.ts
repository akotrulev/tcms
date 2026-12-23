/**
 * Which part of a cut release a caller means — plan 044 T1.
 *
 * A part is addressed by `areaId` (absent for No area) and a number. Both adapters take the area as
 * one word, so they read it here: a person types its name, and the server's writing job holds only
 * the id or `none` (plan 044 D17).
 */
import { isUuid } from './identifiers.js';
import { sortingValueToSet } from './sorting.js';
import type { components } from '../schema.js';

/**
 * The `areaId` to send for `wanted`: undefined for No area.
 *
 * `none` and an id are settled without reading anything. So `none` is always No area here, even in a
 * project with an area of that name, which its id still reaches. A name or a path is looked up in the
 * classification, and an unknown one is refused with the list.
 */
export async function packAreaId(
  wanted: string,
  classification: () => Promise<readonly components['schemas']['ClassificationDimension'][]>,
): Promise<string | undefined> {
  const word = wanted.trim();
  if (word.toLowerCase() === 'none') return undefined;
  if (isUuid(word)) return word;
  return sortingValueToSet(await classification(), 'area', word) ?? undefined;
}
